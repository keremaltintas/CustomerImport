// Müşteri Veri Aktarımı - web arayüzü
// Harici kütüphane kullanılmaz. Tüm istekler JWT (Bearer) ile REST API'ye gider.
(() => {
  "use strict";

  const TOKEN_KEY = "customerImport.auth";
  const POLL_MS = 3000;
  const JOBS_PAGE_SIZE = 20;
  const ERRORS_PAGE_SIZE = 50;
  const CUSTOMERS_PAGE_SIZE = 50;

  const STATUS_TEXT = {
    Pending: "Bekliyor",
    Processing: "İşleniyor",
    Completed: "Tamamlandı",
    PartiallyCompleted: "Kısmen tamamlandı",
    Failed: "Başarısız"
  };
  const ERROR_TYPE_TEXT = { Format: "Format", Validation: "Validasyon", Duplicate: "Mükerrer" };
  const ACTIVE = ["Pending", "Processing"];

  const state = {
    auth: null,
    jobsPage: 1,
    selectedJobId: null,
    errorsPage: 1,
    customersPage: 1,
    pollTimer: null
  };

  const $ = (id) => document.getElementById(id);
  const nf = new Intl.NumberFormat("tr-TR");

  // ------------------------------------------------------------------ yardımcılar
  const esc = (v) => String(v ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const num = (v) => (v === null || v === undefined ? "–" : nf.format(v));
  const dateTime = (v) => (v ? new Date(v).toLocaleString("tr-TR") : "–");
  const dateOnly = (v) => (v ? new Date(v + "T00:00:00").toLocaleDateString("tr-TR") : "–");
  const pct = (part, total) => (total > 0 ? Math.min(100, Math.round((part / total) * 100)) : 0);

  function duration(seconds) {
    if (seconds === null || seconds === undefined) return "–";
    if (seconds < 60) return `${seconds.toFixed(1)} sn`;
    const m = Math.floor(seconds / 60);
    const s = Math.round(seconds % 60);
    return `${m} dk ${s} sn`;
  }

  function badge(status, textMap = STATUS_TEXT) {
    return `<span class="badge ${esc(status)}">${esc(textMap[status] ?? status)}</span>`;
  }

  function progressBarClass(status) {
    if (status === "Completed") return "ok";
    if (status === "PartiallyCompleted") return "warn";
    if (status === "Failed") return "bad";
    if (status === "Processing") return "animated";
    return "";
  }

  let toastTimer;
  function toast(message, isError = false) {
    const el = $("toast");
    el.textContent = message;
    el.className = "toast" + (isError ? " bad" : "");
    el.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => (el.hidden = true), 4500);
  }

  function problemMessage(body, fallback) {
    if (!body) return fallback;
    if (Array.isArray(body.errors)) return body.errors.join(" ");
    if (body.errors && typeof body.errors === "object") return Object.values(body.errors).flat().join(" ");
    return body.detail || body.title || fallback;
  }

  // ------------------------------------------------------------------ API
  async function api(path, options = {}) {
    const headers = new Headers(options.headers || {});
    if (state.auth) headers.set("Authorization", `Bearer ${state.auth.accessToken}`);
    if (options.json !== undefined) {
      headers.set("Content-Type", "application/json");
      options.body = JSON.stringify(options.json);
    }

    const response = await fetch(path, { ...options, headers });
    if (response.status === 401 && state.auth) {
      logout("Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.");
      throw new Error("Yetkisiz");
    }

    const contentType = response.headers.get("Content-Type") || "";
    const body = contentType.includes("json") ? await response.json() : null;
    if (!response.ok) throw new Error(problemMessage(body, `İstek başarısız (${response.status})`));
    return body;
  }

  // ------------------------------------------------------------------ oturum
  function loadAuth() {
    try {
      const saved = JSON.parse(sessionStorage.getItem(TOKEN_KEY) || "null");
      if (saved && new Date(saved.expiresAt) > new Date()) return saved;
    } catch { /* bozuk kayıt */ }
    return null;
  }

  function saveAuth(auth) {
    try { sessionStorage.setItem(TOKEN_KEY, JSON.stringify(auth)); } catch { /* depolama kapalı olabilir */ }
  }

  function showLogin(message) {
    $("app-view").hidden = true;
    $("login-view").hidden = false;
    $("login-error").hidden = !message;
    $("login-error").textContent = message || "";
    $("login-username").focus();
  }

  function showApp() {
    const isAdmin = state.auth.role === "Admin";
    $("login-view").hidden = true;
    $("app-view").hidden = false;
    $("user-name").textContent = state.auth.displayName || state.auth.userName;
    $("user-role").textContent = state.auth.role;
    document.querySelectorAll("[data-admin-only]").forEach((el) => (el.hidden = !isAdmin));
    switchTab("imports");
    loadJobs();
  }

  function logout(message) {
    state.auth = null;
    state.selectedJobId = null;
    try { sessionStorage.removeItem(TOKEN_KEY); } catch { /* yok say */ }
    stopPolling();
    showLogin(message);
  }

  $("login-form").addEventListener("submit", async (e) => {
    e.preventDefault();
    const button = e.submitter || e.target.querySelector("button[type=submit]");
    button.disabled = true;
    try {
      const result = await api("api/auth/login", {
        method: "POST",
        json: { userName: $("login-username").value, password: $("login-password").value }
      });
      state.auth = result;
      saveAuth(result);
      $("login-password").value = "";
      showApp();
    } catch (err) {
      $("login-error").textContent = err.message;
      $("login-error").hidden = false;
    } finally {
      button.disabled = false;
    }
  });

  $("logout").addEventListener("click", () => logout());

  // ------------------------------------------------------------------ sekmeler
  function switchTab(name) {
    document.querySelectorAll(".tab").forEach((t) => t.classList.toggle("active", t.dataset.tab === name));
    $("tab-imports").hidden = name !== "imports";
    $("tab-customers").hidden = name !== "customers";
    if (name === "customers") loadCustomers();
  }
  document.querySelectorAll(".tab").forEach((t) => t.addEventListener("click", () => switchTab(t.dataset.tab)));

  // ------------------------------------------------------------------ dosya yükleme
  const dropZone = $("drop-zone");
  ["dragenter", "dragover"].forEach((ev) => dropZone.addEventListener(ev, (e) => { e.preventDefault(); dropZone.classList.add("dragover"); }));
  ["dragleave", "drop"].forEach((ev) => dropZone.addEventListener(ev, (e) => { e.preventDefault(); dropZone.classList.remove("dragover"); }));
  dropZone.addEventListener("drop", (e) => { if (e.dataTransfer.files.length) upload(e.dataTransfer.files[0]); });
  $("file-input").addEventListener("change", (e) => { if (e.target.files.length) upload(e.target.files[0]); e.target.value = ""; });

  function setUploadMessage(text, ok) {
    const el = $("upload-message");
    el.textContent = text;
    el.className = "message " + (ok ? "ok" : "bad");
    el.hidden = false;
  }

  function upload(file) {
    if (!file.name.toLowerCase().endsWith(".csv")) {
      setUploadMessage("Lütfen .csv uzantılı bir dosya seçin.", false);
      return;
    }

    // Yükleme yüzdesini gösterebilmek için XMLHttpRequest kullanılır.
    const form = new FormData();
    form.append("file", file);
    const xhr = new XMLHttpRequest();
    xhr.open("POST", "api/imports");
    xhr.setRequestHeader("Authorization", `Bearer ${state.auth.accessToken}`);

    $("upload-status").hidden = false;
    $("upload-message").hidden = true;
    $("upload-file-name").textContent = `${file.name} (${(file.size / 1024 / 1024).toFixed(2)} MB)`;
    $("upload-percent").textContent = "%0";
    $("upload-bar").style.width = "0%";
    $("upload-bar").className = "progress-bar animated";

    xhr.upload.onprogress = (e) => {
      if (!e.lengthComputable) return;
      const p = pct(e.loaded, e.total);
      $("upload-bar").style.width = p + "%";
      $("upload-percent").textContent = "%" + p;
    };

    xhr.onload = () => {
      let body = null;
      try { body = JSON.parse(xhr.responseText); } catch { /* boş yanıt */ }

      if (xhr.status === 401) { logout("Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın."); return; }

      if (xhr.status === 202 && body) {
        $("upload-bar").className = "progress-bar ok";
        setUploadMessage(`${body.message} İşlem no: ${body.transactionNumber}`, true);
        state.jobsPage = 1;
        loadJobs().then(() => selectJob(body.importJobId));
      } else {
        $("upload-bar").className = "progress-bar bad";
        setUploadMessage(problemMessage(body, `Yükleme başarısız (${xhr.status}).`), false);
      }
    };

    xhr.onerror = () => {
      $("upload-bar").className = "progress-bar bad";
      setUploadMessage("Sunucuya ulaşılamadı.", false);
    };

    xhr.send(form);
  }

  // ------------------------------------------------------------------ yükleme geçmişi
  async function loadJobs() {
    const status = $("status-filter").value;
    const query = new URLSearchParams({ page: state.jobsPage, pageSize: JOBS_PAGE_SIZE });
    if (status) query.set("status", status);

    try {
      const [page, overall] = await Promise.all([
        api(`api/imports?${query}`),
        api("api/imports?page=1&pageSize=1000")
      ]);
      renderJobs(page);
      renderOverall(overall);
      schedulePolling(page.items.some((j) => ACTIVE.includes(j.status)) || overall.items.some((j) => ACTIVE.includes(j.status)));
    } catch (err) {
      if (state.auth) toast(err.message, true);
    }
  }

  function renderOverall(overall) {
    const items = overall.items;
    $("stat-total").textContent = num(overall.totalCount);
    $("stat-active").textContent = num(items.filter((j) => ACTIVE.includes(j.status)).length);
    $("stat-done").textContent = num(items.filter((j) => j.status === "Completed" || j.status === "PartiallyCompleted").length);
    $("stat-failed").textContent = num(items.filter((j) => j.status === "Failed").length);
  }

  function renderJobs(page) {
    const body = $("jobs-body");
    if (!page.items.length) {
      body.innerHTML = `<tr><td colspan="10" class="empty">Henüz yüklenmiş dosya yok.</td></tr>`;
    } else {
      body.innerHTML = page.items.map((j) => {
        const p = j.status === "Processing" || j.status === "Pending"
          ? pct(j.processedRecords, Math.max(j.totalRecords, 1))
          : (j.totalRecords > 0 ? 100 : 0);
        return `<tr data-id="${esc(j.id)}" class="${j.id === state.selectedJobId ? "selected" : ""}">
          <td>${esc(j.fileName)}</td>
          <td class="mono">${esc(j.transactionNumber)}</td>
          <td>${dateTime(j.uploadedAt)}</td>
          <td>${badge(j.status)}</td>
          <td><div class="cell-progress"><div class="progress"><div class="progress-bar ${progressBarClass(j.status)}" style="width:${j.status === "Processing" ? Math.max(p, 5) : p}%"></div></div><span>%${p}</span></div></td>
          <td class="num">${num(j.totalRecords)}</td>
          <td class="num">${num(j.successfulRecords)}</td>
          <td class="num">${num(j.failedRecords)}</td>
          <td class="num">${num(j.duplicateRecords)}</td>
          <td class="num">${duration(j.durationSeconds)}</td>
        </tr>`;
      }).join("");
    }
    renderPager($("jobs-pager"), page, (p) => { state.jobsPage = p; loadJobs(); });
  }

  $("jobs-body").addEventListener("click", (e) => {
    const row = e.target.closest("tr[data-id]");
    if (row) selectJob(row.dataset.id);
  });
  $("status-filter").addEventListener("change", () => { state.jobsPage = 1; loadJobs(); });
  $("refresh-jobs").addEventListener("click", () => loadJobs());

  // ------------------------------------------------------------------ işlem detayı
  async function selectJob(id) {
    state.selectedJobId = id;
    state.errorsPage = 1;
    document.querySelectorAll("#jobs-body tr").forEach((r) => r.classList.toggle("selected", r.dataset.id === id));
    await Promise.all([loadSummary(), loadErrors()]);
    $("job-detail").hidden = false;
    $("job-detail").scrollIntoView({ behavior: "smooth", block: "start" });
  }

  async function loadSummary() {
    if (!state.selectedJobId) return;
    try {
      const s = await api(`api/imports/${state.selectedJobId}/summary`);
      $("detail-title").textContent = s.fileName;
      $("detail-subtitle").innerHTML = `${esc(s.transactionNumber)} · ${badge(s.status)} · Yüklenme: ${dateTime(s.uploadedAt)}`;
      $("d-total").textContent = num(s.totalRecords);
      $("d-success").textContent = num(s.successfulRecords);
      $("d-failed").textContent = num(s.failedRecords);
      $("d-duplicate").textContent = num(s.duplicateRecords);
      $("d-success-rate").textContent = `%${s.successRate}`;
      $("d-failed-rate").textContent = `%${s.failureRate}`;
      $("d-duplicate-rate").textContent = `%${s.duplicateRate}`;
      $("d-duration").textContent = duration(s.durationSeconds);
      $("d-speed").textContent = s.recordsPerSecond ? `${num(s.recordsPerSecond)} kayıt/sn` : "";
      $("d-started").textContent = dateTime(s.startedAt);
      $("d-completed").textContent = dateTime(s.completedAt);
      $("d-type-format").textContent = num(s.errorsByType.Format ?? 0);
      $("d-type-validation").textContent = num(s.errorsByType.Validation ?? 0);
      $("d-type-duplicate").textContent = num(s.errorsByType.Duplicate ?? 0);
      $("d-summary").textContent = s.summary;

      const p = ACTIVE.includes(s.status) ? pct(s.processedRecords, Math.max(s.totalRecords, 1)) : 100;
      $("d-progress").style.width = (s.status === "Processing" ? Math.max(p, 5) : p) + "%";
      $("d-progress").className = "progress-bar " + progressBarClass(s.status);
      $("export-errors").disabled = (s.failedRecords + s.duplicateRecords) === 0;
      return s;
    } catch (err) {
      toast(err.message, true);
    }
  }

  async function loadErrors() {
    if (!state.selectedJobId) return;
    const type = $("error-filter").value;
    const query = new URLSearchParams({ page: state.errorsPage, pageSize: ERRORS_PAGE_SIZE });
    if (type) query.set("errorType", type);

    try {
      const page = await api(`api/imports/${state.selectedJobId}/errors?${query}`);
      const body = $("errors-body");
      body.innerHTML = page.items.length
        ? page.items.map((e) => `<tr>
            <td class="num">${num(e.rowNumber)}</td>
            <td>${badge(e.errorType, ERROR_TYPE_TEXT)}</td>
            <td>${esc(e.errorMessage).replaceAll(" | ", "<br>")}</td>
            <td class="mono">${esc(e.customerNumber)}</td>
            <td class="mono">${esc(e.nationalId)}</td>
            <td class="raw mono" title="${esc(e.rawData)}">${esc(e.rawData)}</td>
          </tr>`).join("")
        : `<tr><td colspan="6" class="empty">Hatalı kayıt yok.</td></tr>`;
      renderPager($("errors-pager"), page, (p) => { state.errorsPage = p; loadErrors(); });
    } catch (err) {
      toast(err.message, true);
    }
  }

  $("error-filter").addEventListener("change", () => { state.errorsPage = 1; loadErrors(); });
  $("close-detail").addEventListener("click", () => {
    state.selectedJobId = null;
    $("job-detail").hidden = true;
    document.querySelectorAll("#jobs-body tr.selected").forEach((r) => r.classList.remove("selected"));
  });

  // Hata raporu: token gerektirdiği için doğrudan link yerine fetch + blob ile indirilir.
  $("export-errors").addEventListener("click", async () => {
    const button = $("export-errors");
    button.disabled = true;
    try {
      const response = await fetch(`api/imports/${state.selectedJobId}/errors/export`, {
        headers: { Authorization: `Bearer ${state.auth.accessToken}` }
      });
      if (!response.ok) throw new Error(`Rapor indirilemedi (${response.status}).`);

      const disposition = response.headers.get("Content-Disposition") || "";
      const match = /filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i.exec(disposition);
      const fileName = match ? decodeURIComponent(match[1] || match[2]) : "hata-raporu.csv";

      const url = URL.createObjectURL(await response.blob());
      const a = Object.assign(document.createElement("a"), { href: url, download: fileName });
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast(err.message, true);
    } finally {
      button.disabled = false;
    }
  });

  // ------------------------------------------------------------------ canlı takip
  function schedulePolling(active) {
    stopPolling();
    if (!active || !state.auth) return;
    state.pollTimer = setTimeout(async () => {
      await loadJobs();
      if (state.selectedJobId) {
        const s = await loadSummary();
        // İşlem bittiğinde hata listesini de son haliyle yenile
        if (s && !ACTIVE.includes(s.status)) loadErrors();
      }
    }, POLL_MS);
  }

  function stopPolling() {
    clearTimeout(state.pollTimer);
    state.pollTimer = null;
  }

  // ------------------------------------------------------------------ müşteriler
  async function loadCustomers() {
    const query = new URLSearchParams({ page: state.customersPage, pageSize: CUSTOMERS_PAGE_SIZE });
    const search = $("customer-query").value.trim();
    if (search) query.set("search", search);

    try {
      const page = await api(`api/customers?${query}`);
      $("customers-body").innerHTML = page.items.length
        ? page.items.map((c) => `<tr>
            <td class="mono">${esc(c.customerNumber)}</td>
            <td>${esc(c.firstName)} ${esc(c.lastName)}</td>
            <td class="mono">${esc(c.nationalId)}</td>
            <td>${esc(c.email)}</td>
            <td class="mono">${esc(c.phone)}</td>
            <td>${dateOnly(c.birthDate)}</td>
            <td>${dateTime(c.registeredAt)}</td>
            <td>${dateTime(c.importedAt)}</td>
          </tr>`).join("")
        : `<tr><td colspan="8" class="empty">Kayıt bulunamadı.</td></tr>`;
      renderPager($("customers-pager"), page, (p) => { state.customersPage = p; loadCustomers(); });
    } catch (err) {
      toast(err.message, true);
    }
  }

  $("customer-search").addEventListener("submit", (e) => { e.preventDefault(); state.customersPage = 1; loadCustomers(); });

  // ------------------------------------------------------------------ sayfalama
  function renderPager(container, page, onChange) {
    if (page.totalPages <= 1) { container.innerHTML = page.totalCount ? `<span>${num(page.totalCount)} kayıt</span>` : ""; return; }
    container.innerHTML = `
      <span>${num(page.totalCount)} kayıt · Sayfa ${page.page} / ${page.totalPages}</span>
      <button class="btn btn-ghost" data-page="${page.page - 1}" ${page.hasPreviousPage ? "" : "disabled"}>‹ Önceki</button>
      <button class="btn btn-ghost" data-page="${page.page + 1}" ${page.hasNextPage ? "" : "disabled"}>Sonraki ›</button>`;
    container.querySelectorAll("button[data-page]").forEach((b) => b.addEventListener("click", () => onChange(Number(b.dataset.page))));
  }

  // ------------------------------------------------------------------ başlangıç
  state.auth = loadAuth();
  if (state.auth) showApp(); else showLogin();
})();

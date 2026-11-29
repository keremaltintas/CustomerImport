# Müşteri Veri Aktarım Sistemi (CustomerImport)

Farklı kaynaklardan gelen müşteri verilerini **CSV dosyaları** üzerinden alıp iş kurallarına göre doğrulayan,
hatalı ve mükerrer kayıtları ayrıştıran, geçerli kayıtları merkezi müşteri veritabanına aktaran **.NET 9 Web API** projesi.

- Tek dosyada **1.000.000 satıra** kadar veri işleyecek şekilde tasarlanmıştır.
- Dosyalar **arka planda kuyruk** üzerinden işlenir; yükleme anında `202 Accepted` döner.
- **Mükerrer kayıtlar** (dosya içinde veya veritabanında) **eklenmez**, raporlanır.
- Her hatalı kayıt **satır numarası** ve **hata açıklaması** ile saklanır, API'den listelenir ve **CSV olarak** indirilebilir.

---

## İçindekiler
1. [Mimari](#mimari)
2. [Kurulum ve çalıştırma (Visual Studio)](#kurulum-ve-çalıştırma-visual-studio)
3. [API uç noktaları](#api-uç-noktaları)
4. [CSV formatı ve validasyon kuralları](#csv-formatı-ve-validasyon-kuralları)
5. [Mükerrer kayıt kontrolü](#mükerrer-kayıt-kontrolü)
6. [İşlem durumları](#i̇şlem-durumları)
7. [Yüksek hacim için alınan önlemler](#yüksek-hacim-için-alınan-önlemler)
8. [Testler ve örnek veri](#testler-ve-örnek-veri)
9. [Branch stratejisi](#branch-stratejisi)

---

## Mimari

Proje **Clean Architecture** prensiplerine göre katmanlara ayrılmıştır. Bağımlılıklar her zaman içe doğrudur:

```
            ┌────────────────────────────┐
            │      CustomerImport.Api     │  Controller'lar, hata yönetimi, OpenAPI
            └──────────────┬─────────────┘
                           │
┌──────────────────────────▼───────────┐   ┌─────────────────────────────────────┐
│     CustomerImport.Application        │◄──│    CustomerImport.Infrastructure     │
│ Use case'ler, arayüzler (port), DTO,  │   │ EF Core + SQL Server, SqlBulkCopy,   │
│ validasyon kuralları, işleme motoru   │   │ CSV okuyucu, kuyruk, BackgroundService│
└──────────────────────────┬───────────┘   └─────────────────────────────────────┘
                           │
            ┌──────────────▼─────────────┐
            │     CustomerImport.Domain   │  Varlıklar, enum'lar, iş kuralları (bağımsız)
            └────────────────────────────┘
```

| Proje | Sorumluluk |
|---|---|
| `src/CustomerImport.Domain` | `Customer`, `ImportJob`, `ImportError` varlıkları; durum geçişleri; T.C. kimlik algoritması; işlem numarası üretimi. Hiçbir pakete bağımlı değildir. |
| `src/CustomerImport.Application` | `IImportJobService`, `IImportProcessor` gibi kullanım senaryoları; repository/kuyruk/depolama arayüzleri; kural tabanlı validasyon (`RecordValidationRule` türevleri). |
| `src/CustomerImport.Infrastructure` | Arayüzlerin somut uygulamaları: `AppDbContext`, repository'ler, `SqlBulkWriter`, `StreamingCsvReader`, `ChannelImportQueue`, `ImportWorker`, `LocalFileStorage`, `CsvErrorReportWriter`. |
| `src/CustomerImport.Api` | REST uç noktaları (XML yorumlarıyla açıklamalı), `GlobalExceptionHandler`, Swagger (OpenAPI) arayüzü. |
| `tests/CustomerImport.Tests` | xUnit birim ve uçtan uca (in-memory) testler. |
| `tools/CustomerImport.SampleGenerator` | 1 milyon satırlık test CSV'si üreten konsol uygulaması. |

**Kullanılan OOP / tasarım prensipleri**
- **Kapsülleme:** Varlıkların özellikleri `private set`; durum yalnızca `Start()`, `UpdateProgress()`, `Complete()`, `Fail()` metotlarıyla değişir, geçersiz geçişlerde `DomainException` fırlatılır.
- **Soyutlama / Bağımlılıkların tersine çevrilmesi:** Application katmanı veritabanını, dosya sistemini veya kuyruğu bilmez; yalnızca arayüzlerle çalışır (`IImportQueue` yarın RabbitMQ ile değiştirilebilir).
- **Kalıtım + Çok biçimlilik (Open/Closed):** Her validasyon kuralı `RecordValidationRule` soyut sınıfından türeyen ayrı bir sınıftır. Yeni kural için yeni bir sınıf yazıp DI'a eklemek yeterlidir; mevcut kod değişmez.
- **Tek sorumluluk:** Okuma (`StreamingCsvReader`), eşleme (`CustomerCsvSchema`), doğrulama (`CustomerRecordValidator`), işleme (`ImportProcessor`), yazma (`SqlBulkWriter`) ayrı sınıflardır.

### İşleme akışı

```
POST /api/imports
   │  1. Uzantı, boyut, içerik türü kontrolü
   │  2. Dosya diske kaydedilir, başlık satırı (kolonlar) kontrol edilir
   │  3. ImportJob (Pending) + benzersiz işlem numarası oluşturulur
   │  4. İş kimliği kuyruğa eklenir → 202 Accepted
   ▼
ImportWorker (BackgroundService) ── kuyruktan sırayla alır
   ▼
ImportProcessor
   CSV satırı ─► Kolon eşleme ──(hata)──► Format hatası
             ─► Validasyon  ──(hata)──► Validation hatası
             ─► Dosya içi mükerrer? ──► Duplicate
             ─► Parti (5.000)
   Parti dolunca:
             ─► Veritabanında mükerrer? ──► Duplicate (eklenmez)
             ─► SqlBulkCopy ile toplu ekleme
             ─► Hatalar toplu kaydedilir, sayaçlar güncellenir
   ▼
Completed / PartiallyCompleted / Failed
```

---

## Kurulum ve çalıştırma (Visual Studio)

**Gereksinimler**
- **Visual Studio 2022 17.14+** — *ASP.NET and web development* iş yükü
- **.NET 9 SDK** (9.0.300 veya üzeri; `global.json` bilgisayardaki en güncel 9.0.x SDK'sını seçer)
- **SQL Server LocalDB** (Visual Studio ile birlikte gelir) veya herhangi bir SQL Server

**Adımlar**
1. `CustomerImport.slnx` dosyasını Visual Studio ile açın.
2. `CustomerImport.Api` projesini başlangıç projesi yapın (*Set as Startup Project*).
3. Gerekirse `src/CustomerImport.Api/appsettings.json` içindeki bağlantı cümlesini düzenleyin:
   ```json
   "ConnectionStrings": {
     "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=CustomerImportDb;Trusted_Connection=True;TrustServerCertificate=True"
   }
   ```
4. **F5** ile çalıştırın. Veritabanı ilk açılışta otomatik oluşturulur (`Database:AutoMigrate`).
5. Tarayıcıda **Swagger UI** açılır: `https://localhost:7150/swagger`
   OpenAPI dokümanı: `https://localhost:7150/swagger/v1/swagger.json`
   (İlk çalıştırmada HTTPS geliştirme sertifikasına güvenmeniz istenirse *Evet* deyin.)
6. `src/CustomerImport.Api/CustomerImport.Api.http` dosyasındaki hazır isteklerle API'yi doğrudan Visual Studio'dan deneyebilirsiniz.

**Migration ile çalışmak (opsiyonel)**
Uygulama, projede migration yoksa şemayı modelden oluşturur. Migration kullanmak isterseniz
*Package Manager Console*'da (Default project: `CustomerImport.Infrastructure`):
```powershell
Add-Migration InitialCreate -StartupProject CustomerImport.Api
Update-Database -StartupProject CustomerImport.Api
```
Migration eklendikten sonra uygulama açılışta `Migrate()` kullanır. (Daha önce `EnsureCreated` ile oluşmuş veritabanını silip yeniden oluşturun.)

**Ayarlar** (`appsettings.json`)

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `Import:MaxFileSizeBytes` | 314572800 (300 MB) | İzin verilen en büyük dosya |
| `Import:MaxRowCount` | 1000000 | Dosya başına en fazla veri satırı |
| `Import:BatchSize` | 5000 | Veritabanına toplu yazım parti büyüklüğü |
| `Import:AllowedExtensions` | `[".csv"]` | İzin verilen uzantılar |
| `FileStorage:RootPath` | `App_Data/uploads` | Yüklenen dosyaların saklandığı klasör |
| `Database:AutoMigrate` | `true` | Açılışta veritabanını otomatik hazırla |

---

## API uç noktaları

Tüm uç noktalar XML yorumlarıyla açıklanmıştır ve Swagger arayüzünde ayrıntılı olarak görüntülenir.

| Metot | Uç nokta | Açıklama |
|---|---|---|
| `POST` | `/api/imports` | CSV dosyası yükler, doğrular ve arka planda işlenmek üzere kuyruğa alır. `202 Accepted` + işlem numarası döner. |
| `GET` | `/api/imports` | Yüklenen dosyaların geçmişi (sayfalı). Filtreler: `status`, `fileName`, `uploadedFrom`, `uploadedTo`. |
| `GET` | `/api/imports/{id}` | İşlemin anlık durumu: dosya adı, yüklenme tarihi, toplam/işlenen/başarılı/hatalı/mükerrer sayıları, durum, başlangıç-bitiş zamanı. |
| `GET` | `/api/imports/by-transaction/{transactionNumber}` | İşlemi benzersiz işlem numarasıyla getirir. |
| `GET` | `/api/imports/{id}/summary` | Sonuç özeti: oranlar (%), süre, saniyedeki kayıt hızı, hata türü dağılımı, özet metni. |
| `GET` | `/api/imports/{id}/errors` | Hatalı/mükerrer kayıtlar (satır no, hata türü, açıklama, ham veri). Filtre: `errorType`. |
| `GET` | `/api/imports/{id}/errors/export` | Hata raporunu CSV olarak indirir (Excel uyumlu, UTF-8 BOM, `;` ayraç). |
| `GET` | `/api/customers` | Aktarılan müşteriler (sayfalı, `search`, `importJobId`). |
| `GET` | `/api/customers/{customerNumber}` | Müşteriyi müşteri numarasıyla getirir. |

Hatalar **ProblemDetails (RFC 7807)** formatında Türkçe açıklamayla döner (`400`, `404`, `409`, `413`, `500`).

**Örnek yükleme yanıtı**
```json
{
  "importJobId": "0193a0b2-...",
  "transactionNumber": "IMP-20261129-124501-3F9A1C2B",
  "fileName": "musteriler.csv",
  "status": "Pending",
  "message": "Dosya başarıyla yüklendi ve işlenmek üzere kuyruğa alındı. ..."
}
```

---

## CSV formatı ve validasyon kuralları

**Kolonlar** (sıra serbest; `Customer ID`, `customer_id`, `CustomerId` aynı kabul edilir; ayraç `,` `;` veya sekme otomatik algılanır):

```
Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date
```

| Alan | Zorunlu | Kural |
|---|---|---|
| Customer ID | ✔ | En fazla 50 karakter; harf, rakam, `-`, `_` |
| First Name / Last Name | ✔ | 2–100 karakter; harf (Türkçe dahil), boşluk, `'`, `.`, `-` |
| National ID | ✔ | 11 hane, yalnızca rakam, 0 ile başlamaz, 10. ve 11. hane algoritma kontrolü |
| Email | ✔ | Geçerli e-posta formatı, en fazla 254 karakter (küçük harfe normalize edilir) |
| Phone | – | Türkiye formatı (`05XX...`, `+90...`, `0212...`); `+90XXXXXXXXXX` olarak normalize edilir |
| Birth Date | ✔ | `yyyy-MM-dd`, `dd.MM.yyyy`, `dd/MM/yyyy`; gelecekte olamaz, 120 yıldan eski olamaz |
| Created Date | ✔ | Aynı formatlar + opsiyonel saat; gelecekte olamaz, doğum tarihinden önce olamaz |

Bir satırdaki **tüm hatalar tek seferde** raporlanır (` | ` ile ayrılır).
Telefonu zorunlu yapmak için `RequiredFieldsRule` sınıfına bir satır eklemek yeterlidir.

**Hata türleri:** `Format` (kolon sayısı/tırnak hatası), `Validation` (kural ihlali), `Duplicate` (mükerrer).

---

## Mükerrer kayıt kontrolü

Bir kayıt, **Müşteri No** veya **T.C. Kimlik No** aynı olan başka bir kayıt varsa mükerrer sayılır ve **veritabanına eklenmez**:

1. **Dosya içi:** Dosyada daha önce görülen anahtarlar bellekte tutulur. Hata mesajı ilk görüldüğü satırı belirtir
   (ör. *"Müşteri No 'CUST-0001' dosyanın 2. satırında zaten mevcut"*).
2. **Veritabanı:** Her parti eklenmeden önce veritabanında toplu sorguyla kontrol edilir.
3. **Son savunma hattı:** `Customers` tablosunda `CustomerNumber` ve `NationalId` üzerinde **benzersiz indeks** vardır.
4. Worker işleri **sırayla** işler; böylece iki dosyanın aynı müşteriyi aynı anda eklemesi (yarış durumu) oluşmaz.

---

## İşlem durumları

| Durum | Anlamı |
|---|---|
| `Pending` | Dosya yüklendi, kuyrukta bekliyor |
| `Processing` | Arka planda işleniyor (sayaçlar her partide güncellenir) |
| `Completed` | Tüm kayıtlar hatasız aktarıldı |
| `PartiallyCompleted` | Bir kısmı aktarıldı; hatalı ve/veya mükerrer kayıtlar var |
| `Failed` | Dosya geçersiz (ör. eksik kolon, satır sınırı aşıldı), beklenmeyen hata oluştu veya hiçbir kayıt aktarılamadı |

Uygulama işlem sırasında kapanırsa, açılışta yarım kalan işler `Failed` olarak işaretlenir ve `Pending` işler tekrar kuyruğa alınır.

---

## Yüksek hacim için alınan önlemler

- **Akış (streaming) okuma:** Dosya belleğe alınmaz; `StreamingCsvReader` satır satır okur (64 KB tampon).
- **Toplu yazım:** Müşteriler ve hatalar `SqlBulkCopy` ile 5.000'lik partiler halinde yazılır (EF Core'un satır satır INSERT'ine göre çok daha hızlıdır).
- **Parti bazlı mükerrer sorgusu:** Her kayıt için ayrı sorgu yerine parti başına `IN (...)` sorguları (SQL Server parametre sınırı için 1.000'lik parçalar).
- **Bellek dostu anahtar takibi:** T.C. kimlik numaraları dosya içi kontrolde `string` yerine `long` olarak tutulur.
- **Arka plan işleme:** Yükleme isteği işlemeyi beklemez; `Channel<T>` tabanlı kuyruk + `BackgroundService`.
- **Akışlı hata raporu:** CSV raporu veritabanından akış halinde üretilir; milyonlarca hatalı satırda bile bellek sabittir.
- **Zaman sıralı GUID (UUID v7):** Kimlikler sıralı üretildiği için indeks parçalanması azalır.
- **İndeksler:** `ImportErrors(ImportJobId, RowNumber)`, `ImportErrors(ImportJobId, ErrorType)`, `ImportJobs(UploadedAt)` vb.

**Ölçeklendirme notu:** Birden fazla API sunucusu çalıştırılacaksa `ChannelImportQueue` yerine `IImportQueue`
arayüzünü uygulayan bir RabbitMQ / Azure Service Bus sınıfı, `LocalFileStorage` yerine de blob storage kullanılmalıdır.

---

## Testler ve örnek veri

**Testleri çalıştırma:** Visual Studio → *Test Explorer* → *Run All* (veya `dotnet test`).

**Örnek dosya:** `samples/ornek-musteriler.csv` — 14 satır; 5 geçerli, 7 hatalı, 2 mükerrer kayıt içerir.
Beklenen sonuç: `PartiallyCompleted`, Başarılı = 5, Hatalı = 7, Mükerrer = 2.

**1 milyon satırlık test dosyası üretme:**
```powershell
dotnet run --project tools/CustomerImport.SampleGenerator -c Release -- 1000000 musteriler-1m.generated.csv 5
```
Parametreler: satır sayısı, çıktı dosyası, hata oranı (%). Üretilen dosya ≈120 MB'dır ve `.gitignore` tarafından hariç tutulur.

---

## Branch stratejisi

| Branch | Amaç |
|---|---|
| `master` | Kararlı, yayına hazır sürüm |
| `development` | Aktif geliştirme. Tüm geliştirmeler burada yapılır; kararlı hale gelince `master`'a birleştirilir |

# Mimari Tasarım ve Teknik Tercihler

Bu doküman, **Müşteri Veri Aktarım Sistemi (CustomerImport)** projesinin mimarisini ve alınan teknik kararların
gerekçelerini kısaca açıklar. Kurulum için [KURULUM.md](KURULUM.md), API için [API.md](API.md), iş kuralları için [CSV-VE-KURALLAR.md](CSV-VE-KURALLAR.md).

---

## 1. Problem ve hedefler

Farklı kaynaklardan gelen müşteri verileri CSV dosyalarıyla alınır. Sistemden beklenenler:

| Hedef | Mimarideki karşılığı |
|---|---|
| Büyük dosyalar (≈1 milyon satır) zaman aşımı olmadan işlenmeli | Yükleme ile işleme ayrıldı: `202 Accepted` + arka plan kuyruğu |
| Bellek kullanımı dosya boyutundan bağımsız olmalı | Akış (streaming) CSV okuma + 5.000'lik partiler |
| Veritabanına yazım hızlı olmalı | `SqlBulkCopy` ile toplu yazım |
| Hatalı ve mükerrer kayıtlar eklenmemeli, satır numarasıyla raporlanmalı | Kural tabanlı validasyon + dosya içi ve veritabanı mükerrer kontrolü + `ImportErrors` tablosu |
| Kullanıcı ilerlemeyi takip edebilmeli | Her partide güncellenen sayaçlar, benzersiz işlem numarası |
| Kod test edilebilir ve genişletilebilir olmalı | Clean Architecture, arayüzler, Dependency Injection |

---

## 2. Katmanlı yapı (Clean Architecture)

```
          ┌──────────────────────────────┐
          │      CustomerImport.Api      │  Controller'lar, ProblemDetails, Swagger, JWT, Program.cs
          └──────┬─────────────────┬─────┘
                 │                 │
                 ▼                 ▼
┌────────────────────────┐   ┌──────────────────────────────┐
│ CustomerImport.        │◄──│ CustomerImport.Infrastructure│  EF Core, SqlBulkCopy, CSV okuyucu,
│ Application            │   │                              │  Channel kuyruğu, BackgroundService,
│ Use case'ler, arayüzler│   └──────────────────────────────┘  dosya depolama, JWT/PBKDF2
│ validasyon, işleme     │
└───────────┬────────────┘
            ▼
┌────────────────────────┐
│ CustomerImport.Domain  │  Varlıklar (ImportJob, Customer, ImportError), durum makinesi,
│                        │  T.C. kimlik algoritması — hiçbir dış pakete bağımlı değil
└────────────────────────┘
```

**Bağımlılık kuralı:** bağımlılıklar yalnızca içe doğrudur. Application katmanı `ICsvReader`, `IFileStorage`,
`IImportQueue`, `ICustomerRepository` gibi **arayüzleri (port)** tanımlar; Infrastructure bunları uygular (adapter).

**Neden bu yapı?**
- İş kuralları (validasyon, mükerrer mantığı, durum geçişleri) veritabanı ve HTTP'den bağımsız olarak
  **birim testlerle** doğrulanabilir (`ImportProcessorTests` bellek içi sahte repository'lerle çalışır).
- Teknoloji değişimi (ör. yerel disk → Azure Blob, bellek içi kuyruk → RabbitMQ) yalnızca Infrastructure'da
  yeni bir sınıf yazmayı gerektirir; iş kuralları değişmez.

> **Alternatif:** Tek projeli (katmansız) bir yapı daha az dosya demekti; ancak işleme motorunun test edilebilirliği
> ve kuyruk/depolama gibi parçaların değiştirilebilirliği bu projenin ana gereksinimleri olduğu için katmanlı yapı seçildi.

---

## 3. İşleme akışı

```
POST /api/imports
  1. Uzantı / boyut / içerik türü kontrolü            (UploadedFileValidator)
  2. Dosya diske kaydedilir (GUID adıyla)              (IFileStorage)
  3. Başlık satırı okunur, zorunlu kolonlar kontrol    (CustomerCsvSchema)   → hata: 400
  4. ImportJob = Pending + işlem numarası kaydedilir   (IImportJobRepository)
  5. İş kimliği kuyruğa eklenir                        (IImportQueue)        → 202 Accepted

ImportWorker (BackgroundService) — işleri sırayla alır
  ImportProcessor:
    her satır → kolon eşleme (Format) → validasyon kuralları (Validation)
              → dosya içi mükerrer (Duplicate) → partiye ekle
    parti 5.000'e ulaşınca → veritabanında mükerrer sorgusu (Duplicate)
                           → geçerliler SqlBulkCopy → hatalar SqlBulkCopy → sayaçlar güncellenir
  sonuç: Completed / PartiallyCompleted / Failed
```

---

## 4. Teknik tercihler ve gerekçeleri

| Konu | Tercih | Gerekçe | Değerlendirilen alternatif |
|---|---|---|---|
| **Çatı** | .NET 9, ASP.NET Core Web API (controller) | Güncel LTS dışı ama VS 2022 uyumlu sürüm; controller'lar XML yorumlarıyla zengin Swagger dokümanı üretir | Minimal API: daha az kod, ama büyük dokümantasyon ihtiyacında controller daha düzenli |
| **Asenkron işleme** | `System.Threading.Channels` + `BackgroundService` | Harici altyapı gerektirmez, thread-safe, yeterince hızlı. İş durumu veritabanında tutulduğu için kuyruk kaybı veri kaybı değildir (`ImportJobRecovery` açılışta `Pending` işleri tekrar kuyruğa alır) | RabbitMQ / Azure Service Bus: çok sunuculu ölçeklemede gerekli, tek sunucu için fazladan işletim yükü. `IImportQueue` arayüzü sayesinde sonradan değiştirilebilir |
| **Sıralı işleme** | Worker işleri tek tek işler | Aynı müşterinin eşzamanlı iki dosyadan eklenmesi (yarış durumu) önlenir; mükerrer kontrolü güvenilir kalır | Paralel işleme: daha yüksek verim, ama satır kilitleme / çakışma yönetimi gerekir |
| **CSV okuma** | Kendi yazdığımız `StreamingCsvReader` | 64 KB tamponla akış okuma, ayraç algılama (`,` `;` sekme), tırnaklı ve çok satırlı alanlar, BOM, satır numarası takibi; dosya belleğe alınmaz | CsvHelper: olgun bir kütüphane, ancak satır numarası + ham satır + bozuk satır raporlaması için özelleştirme gerekiyordu |
| **Validasyon** | `RecordValidationRule` soyut sınıfından türeyen kurallar | Her kural tek sorumluluklu ve ayrı test edilebilir; yeni kural eklemek mevcut kodu değiştirmez (OCP). Bir satırdaki tüm hatalar birlikte raporlanır | FluentValidation: güçlü, ama ek bağımlılık; kurallar basit olduğu için gerekmedi |
| **Veritabanı** | SQL Server + EF Core 9 (migration'lı) | Şema sürümlenir; açılışta otomatik migration. Sorgular ve sayfalama için EF Core, yazım için SqlBulkCopy | Dapper: hızlı, ama migration ve şema yönetimi ayrıca gerekirdi |
| **Toplu yazım** | `SqlBulkCopy` (5.000'lik partiler) | Satır satır `INSERT`'e göre kat kat hızlı. Ölçüm: 1 milyon satır ≈41 sn (≈24 bin kayıt/sn) | `EF Core AddRange + SaveChanges`: değişiklik izleme maliyeti nedeniyle büyük hacimde yavaş |
| **Mükerrer kontrolü** | Dosya içi (bellekte sözlük) + parti başına tek `IN` sorgusu + benzersiz indeksler | 1 milyon satır için 1 milyon sorgu yerine birkaç yüz sorgu. T.C. kimlikler `long` olarak tutulur (bellek tasarrufu). Benzersiz indeks son güvencedir | Veritabanına önce geçici tabloya yükleyip `MERGE`: daha hızlı olabilir, ama satır bazında hata mesajı üretmek zorlaşır |
| **Kimlikler** | UUID v7 (zaman sıralı GUID) | Dağıtık üretilebilir ve sıralı olduğu için indeks parçalanması azalır | `IDENTITY`: toplu yazımda kimliğin önceden bilinmesi zorlaşır |
| **Hata raporu** | `ImportErrors` tablosu + akışlı CSV dışa aktarma | Milyonlarca hata satırında bile sabit bellek; sayfalı API ve Excel uyumlu CSV (UTF-8 BOM, `;`) | Hataları JSON dosyasına yazmak: sorgulama ve sayfalama zorlaşır |
| **Hata yanıtları** | `IExceptionHandler` + ProblemDetails (RFC 7807) | Tüm hatalar standart ve Türkçe açıklamalı; istisna türü → HTTP kodu eşlemesi tek yerde | Controller'larda try/catch: tekrar eden kod |
| **Güvenlik** | JWT Bearer + rol bazlı yetki (Admin / User) + PBKDF2-SHA256 parola özeti | Durumsuz (stateless) kimlik doğrulama; müşteri verisi (T.C. kimlik) yalnızca Admin'e açık. Açılışta güvenlik ayarları doğrulanır, eksik ayarla uygulama başlamaz | ASP.NET Core Identity: kullanıcı yönetimi için tam çözüm, ama bu kapsam için fazla. `IUserStore` arayüzüyle veritabanı tabanlı kullanıcıya geçilebilir |
| **Dosya depolama** | Yerel disk, `yyyy/MM/dd/{guid}.csv` | Kullanıcının verdiği ad disk yolunda kullanılmaz (path traversal koruması) | Bulut depolama: `IFileStorage` arayüzüyle eklenebilir |
| **Dağıtım** | Dockerfile (çok aşamalı) + docker-compose (SQL Server + API) | Tek komutla çalışan ortam; root olmayan kullanıcı; kalıcı volume'ler | — |

---

## 5. Test stratejisi

| Seviye | Proje | Kapsam |
|---|---|---|
| **Birim (unit)** | `tests/CustomerImport.Tests` | T.C. kimlik algoritması, durum makinesi, validasyon kuralları, CSV okuyucu, JWT/PBKDF2, güvenlik ayarları; işleme motoru bellek içi sahte repository'lerle |
| **Entegrasyon (integration)** | `tests/CustomerImport.IntegrationTests` | `WebApplicationFactory` ile gerçek HTTP pipeline'ı + **gerçek SQL Server** (Testcontainers ile Docker'da). Giriş ve rol yetkileri, dosya yükleme → kuyruk → arka plan işleme → SqlBulkCopy → raporlama akışı, tekrar yüklemede veritabanı mükerrer kontrolü, geçersiz dosyaların reddi ve 10.000 kayıtlık örnek dosyanın beklenen sayaçlarla aktarılması |
| **Performans** | `tools/performans-testi.ps1` | 1 milyon satırlık dosyanın uçtan uca ölçümü |

Integration testlerinde her test **kendi boş veritabanını** oluşturur (migration'larla) ve test sonunda siler;
testler birbirinden bağımsızdır.

---

## 6. Bilinen sınırlar ve ölçekleme yolu

| Sınır | Neden kabul edildi | Gerektiğinde çözüm |
|---|---|---|
| Kuyruk bellek içinde, tek sunucu | Tek sunucuda yeterli; iş durumu veritabanında olduğu için kurtarılabilir | `IImportQueue` için RabbitMQ / Service Bus uygulaması; birden fazla worker |
| Dosyalar yerel diskte | Basit kurulum | `IFileStorage` için Blob/S3 uygulaması |
| Kullanıcılar yapılandırmada | Az sayıda operatör kullanıcısı | `IUserStore` için veritabanı tabanlı uygulama |
| Dosyalar sırayla işlenir | Mükerrer kontrolünün doğruluğu önceliklidir | Müşteri anahtarına göre bölümlenmiş paralel işleme |
| Yarıda kesilen iş `Failed` olur, kaldığı yerden devam etmez | Kayıtlar mükerrer kontrolüyle korunduğu için dosya güvenle tekrar yüklenebilir | İşlenen son satırı saklayıp kaldığı yerden devam (checkpoint) |

---

## 7. Veritabanı şeması ve migration'lar

Veritabanı ilk çalıştırmada **EF Core migration'larıyla** otomatik oluşturulur (`CustomerImportDb`).
Ayrıntılar: [Veritabanı ve migration'lar](#migrationlar).

```
┌──────────────────────────┐        ┌──────────────────────────┐
│        ImportJobs        │        │        Customers         │
├──────────────────────────┤        ├──────────────────────────┤
│ Id (PK)                  │◄───┐   │ Id (PK)                  │
│ TransactionNumber (UQ)   │    ├───│ SourceImportJobId (FK)   │
│ FileName                 │    │   │ CustomerNumber (UQ)      │
│ StoredFilePath           │    │   │ FirstName                │
│ FileSizeBytes            │    │   │ LastName                 │
│ UploadedAt (IX)          │    │   │ NationalId char(11) (UQ) │
│ Status (IX)              │    │   │ Email (IX)               │
│ TotalRecords             │    │   │ Phone                    │
│ ProcessedRecords         │    │   │ BirthDate (date)         │
│ SuccessfulRecords        │    │   │ RegisteredAt             │
│ FailedRecords            │    │   │ ImportedAt               │
│ DuplicateRecords         │    │   └──────────────────────────┘
│ StartedAt / CompletedAt  │    │
│ FailureReason            │    │   ┌──────────────────────────┐
└──────────────────────────┘    │   │       ImportErrors       │
                                │   ├──────────────────────────┤
                                │   │ Id (PK)                  │
                                └───│ ImportJobId (FK, cascade)│
                                    │ RowNumber                │
                                    │ ErrorType                │
                                    │ ErrorMessage             │
                                    │ CustomerNumber           │
                                    │ NationalId               │
                                    │ RawData                  │
                                    │ CreatedAt                │
                                    └──────────────────────────┘
       PK: birincil anahtar · FK: yabancı anahtar · UQ: benzersiz indeks · IX: indeks
```

- `Customers.CustomerNumber` ve `Customers.NationalId` üzerindeki **benzersiz indeksler**, mükerrer kayda karşı
  veritabanı seviyesindeki son güvencedir.
- `ImportErrors(ImportJobId, RowNumber)` ve `ImportErrors(ImportJobId, ErrorType)` indeksleri, hata listesinin
  milyonlarca satırda da hızlı sayfalanmasını sağlar.
- Bir `ImportJob` silinirse ona ait hatalar da silinir (cascade); müşteriler ise korunur (restrict).

### Migration'lar

Şema **EF Core migration'larıyla** yönetilir (`src/CustomerImport.Infrastructure/Persistence/Migrations`).

- Uygulama açılışında bekleyen migration'lar **otomatik uygulanır** (`Database:AutoMigrate`).
- Veritabanı yoksa oluşturulur.
- Projenin eski bir sürümüyle (migration'sız) oluşturulmuş bir veritabanı varsa tablolar silinmez;
  ilk migration uygulanmış olarak işaretlenir.
- SQL Server henüz hazır değilse açılışta 10 kez, 5'er saniye arayla tekrar denenir.

**Model değiştiğinde yeni migration eklemek** (*Package Manager Console*, *Default project*: `CustomerImport.Infrastructure`):
```powershell
Add-Migration YeniDegisiklik -StartupProject CustomerImport.Api
```
veya terminalden:
```powershell
dotnet tool install --global dotnet-ef
dotnet ef migrations add YeniDegisiklik --project src/CustomerImport.Infrastructure --startup-project src/CustomerImport.Api
```
Uygulama bir sonraki açılışta yeni migration'ı kendisi uygular.

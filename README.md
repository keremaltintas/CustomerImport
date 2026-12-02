# Müşteri Veri Aktarım Sistemi (CustomerImport)

Farklı kaynaklardan gelen müşteri verilerini **CSV dosyaları** üzerinden alan, her kaydı iş kurallarına göre doğrulayan,
**hatalı** ve **mükerrer** kayıtları ayrıştırıp raporlayan, geçerli kayıtları ise **merkezi müşteri veritabanına** aktaran
bir **.NET 9 Web API** projesidir.

| | |
|---|---|
| **Kapasite** | Tek dosyada 1.000.000 satıra kadar (ölçüm: 1 milyon satır ≈41 sn, ≈24 bin kayıt/sn) |
| **İşleme modeli** | Arka planda, kuyruk üzerinden (yükleme anında `202 Accepted`) |
| **Mükerrer kayıt** | Dosya içinde ve veritabanında kontrol edilir, **eklenmez** |
| **Hata raporu** | Satır numarası + hata açıklaması; API'den listelenir, CSV olarak indirilir |
| **Güvenlik** | JWT ile giriş, rol bazlı yetki (Admin / User), PBKDF2 parola özeti |
| **Arayüz** | Tarayıcıdan dosya yükleme, canlı ilerleme takibi, hata raporu indirme |
| **Kurulum** | Visual Studio (F5) veya Docker (`docker compose up`) |
| **Mimari** | Clean Architecture, OOP, SOLID |
| **Teknolojiler** | .NET 9, ASP.NET Core Web API, EF Core 9 (migration'lı), SQL Server, SqlBulkCopy, JWT, Swagger, Docker, xUnit, Testcontainers |

### Teslim edilenler

| # | Teslim kalemi | Nerede? |
|---|---|---|
| 1 | Çalışır durumda backend projesi | `src/` (4 katman) · [Kurulum ve çalıştırma](#16-kurulum-ve-çalıştırma) |
| 2 | Örnek CSV dosyası (en az 10.000 kayıt) | `samples/musteriler-10000.csv` (10.000 kayıt) + senaryo dosyaları · [Örnek veri](#23-örnek-veri-ve-1-milyon-satırlık-test) |
| 3 | Veritabanı şeması ve migration dosyaları | `src/CustomerImport.Infrastructure/Persistence/Migrations` · [Veritabanı modeli](#7-veritabanı-modeli) |
| 4 | API endpoint dokümantasyonu | [API uç noktaları](#12-api-uç-noktaları) · Swagger UI (`/swagger`) · `CustomerImport.Api.http` |
| 5 | Unit ve Integration testleri | `tests/CustomerImport.Tests` (unit) · `tests/CustomerImport.IntegrationTests` (gerçek SQL Server ile) · [Testler](#22-testler) |
| 6 | Dockerfile ve Docker Compose | `src/CustomerImport.Api/Dockerfile` · `docker-compose.yml` · `docker-compose.prod.yml` |
| 7 | Kurulum ve çalıştırma adımları | Bu README → [Kurulum ve çalıştırma](#16-kurulum-ve-çalıştırma) |
| 8 | Mimari tasarım ve teknik tercihler | [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) (kısa doküman) · ayrıntılar: [Mimari](#3-mimari) |

---

## İçindekiler

1. [Projenin amacı](#1-projenin-amacı)
2. [Kullanılan teknolojiler](#2-kullanılan-teknolojiler)
3. [Mimari](#3-mimari)
4. [Klasör yapısı](#4-klasör-yapısı)
5. [Katmanlar ve sınıflar](#5-katmanlar-ve-sınıflar)
6. [Bir dosyanın yolculuğu (işleme akışı)](#6-bir-dosyanın-yolculuğu-işleme-akışı)
7. [Veritabanı modeli](#7-veritabanı-modeli)
8. [CSV formatı](#8-csv-formatı)
9. [Validasyon kuralları](#9-validasyon-kuralları)
10. [Mükerrer kayıt kontrolü](#10-mükerrer-kayıt-kontrolü)
11. [İşlem durumları](#11-i̇şlem-durumları)
12. [API uç noktaları](#12-api-uç-noktaları)
13. [Hata yanıtları](#13-hata-yanıtları)
14. [Kimlik doğrulama ve yetkilendirme](#14-kimlik-doğrulama-ve-yetkilendirme)
15. [Web arayüzü](#15-web-arayüzü)
16. [Kurulum ve çalıştırma](#16-kurulum-ve-çalıştırma)
17. [Canlı ortam ayarları](#17-canlı-ortam-ayarları)
18. [Veritabanı ve migration'lar](#18-veritabanı-ve-migrationlar)
19. [Yapılandırma (appsettings.json)](#19-yapılandırma-appsettingsjson)
20. [Yüksek hacim için alınan önlemler](#20-yüksek-hacim-için-alınan-önlemler)
21. [Performans testi](#21-performans-testi)
22. [Testler](#22-testler)
23. [Örnek veri ve 1 milyon satırlık test](#23-örnek-veri-ve-1-milyon-satırlık-test)
24. [Projeyi genişletme](#24-projeyi-genişletme)
25. [Sık karşılaşılan sorunlar](#25-sık-karşılaşılan-sorunlar)
26. [Git ve branch stratejisi](#26-git-ve-branch-stratejisi)

---

## 1. Projenin amacı

Bir kurum, müşteri verilerini farklı sistemlerden (şubeler, eski uygulamalar, iş ortakları vb.) CSV dosyaları
halinde toplamaktadır. Bu proje:

1. Kullanıcının CSV dosyası **yüklemesini** sağlar ve dosyanın boyut / format kontrolünü yapar.
2. Her yükleme için **benzersiz bir işlem numarası** üretir ve yüklemeyi kayıt altına alır.
3. Dosyayı **arka planda** işler; kullanıcı beklemek zorunda kalmaz.
4. Her satırı **zorunlu alan, format, T.C. kimlik ve e-posta** kurallarına göre doğrular.
5. **Mükerrer** müşterileri (dosya içinde veya veritabanında zaten olanlar) tespit eder ve eklemez.
6. Geçerli kayıtları **merkezi müşteri veritabanına** aktarır.
7. Hatalı kayıtları **satır numarası ve hata açıklamasıyla** ayrı bir tabloda saklar.
8. Kullanıcının işlem durumunu **anlık olarak takip etmesini**, sonuç özetini görmesini ve
   hata raporunu **CSV olarak indirmesini** sağlar.
9. Tüm işlemleri **kullanıcı girişi (JWT)** ile korur; bunları API'nin yanında bir **web arayüzünden** de yapmayı sağlar.

---

## 2. Kullanılan teknolojiler

| Teknoloji | Kullanım amacı |
|---|---|
| **.NET 9 / C# 13** | Uygulama çatısı |
| **ASP.NET Core Web API** | REST uç noktaları (controller tabanlı) |
| **Entity Framework Core 9** | ORM, veritabanı şeması, sorgular |
| **SQL Server / LocalDB** | Merkezi müşteri veritabanı |
| **SqlBulkCopy** (Microsoft.Data.SqlClient) | Binlerce kaydı tek seferde, hızlı yazma |
| **System.Threading.Channels** | Bellek içi, thread-safe iş kuyruğu |
| **BackgroundService** | Kuyruğu dinleyen arka plan işleyicisi (harici kuyruk sunucusu gerekmez) |
| **JWT Bearer** | Kimlik doğrulama; rol bazlı yetkilendirme |
| **PBKDF2 (SHA-256)** | Parolaların güvenli şekilde özetlenmesi |
| **HTML + CSS + JavaScript** | Harici kütüphanesiz web arayüzü (API tarafından sunulur) |
| **Docker / docker-compose** | SQL Server + API'yi tek komutla çalıştırma |
| **Swashbuckle (Swagger UI)** | XML yorumlarından üretilen etkileşimli API dokümanı |
| **ProblemDetails (RFC 7807)** | Standart, Türkçe açıklamalı hata yanıtları |
| **xUnit** | Birim (unit) ve entegrasyon (integration) testleri |
| **WebApplicationFactory + Testcontainers** | Integration testlerinde API'yi bellekte, SQL Server'ı Docker'da çalıştırma |

> Proje ilk olarak .NET 10 hedefliyordu. Visual Studio 2022 .NET 10'u desteklemediği için **.NET 9**'a taşındı.
> Visual Studio 2026 kullanılırsa `Directory.Build.props` içindeki `net9.0` değeri `net10.0` yapılarak
> (paket sürümleriyle birlikte) .NET 10'a geçilebilir.

---

## 3. Mimari

> Teknik tercihlerin gerekçeleri, değerlendirilen alternatifler ve ölçekleme yolu için kısa doküman:
> **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**

Proje **Clean Architecture** (Temiz Mimari) yaklaşımıyla 4 katmana ayrılmıştır.
Temel kural: **bağımlılıklar her zaman içe doğrudur.** İç katmanlar dış katmanları bilmez.

```
┌─────────────────────────────────────────────────────────────────────┐
│                        CustomerImport.Api                            │
│        Controller'lar · Hata yönetimi · Swagger · Program.cs         │
└───────────────┬──────────────────────────────────┬──────────────────┘
                │                                  │
                ▼                                  ▼
┌───────────────────────────────┐   ┌─────────────────────────────────┐
│   CustomerImport.Application  │◄──│  CustomerImport.Infrastructure  │
│ Use case'ler · Arayüzler      │   │ EF Core · SqlBulkCopy · CSV     │
│ DTO'lar · Validasyon kuralları│   │ okuyucu · Kuyruk · Worker ·     │
│ İşleme motoru                 │   │ Dosya depolama · Rapor yazıcı   │
└───────────────┬───────────────┘   └─────────────────────────────────┘
                │
                ▼
┌───────────────────────────────┐
│     CustomerImport.Domain     │
│ Varlıklar · Enum'lar ·        │
│ İş kuralları (bağımsız)       │
└───────────────────────────────┘
```

| Katman | Neyi bilir? | Neyi bilmez? |
|---|---|---|
| **Domain** | Sadece kendisini | Veritabanı, web, dosya sistemi, hiçbir paket |
| **Application** | Domain'i ve kendi tanımladığı arayüzleri | SQL Server'ı, EF Core'u, HTTP'yi, diskteki dosyaları |
| **Infrastructure** | Application arayüzlerini ve dış teknolojileri | Controller'ları |
| **Api** | Hepsini (yalnızca bağımlılıkları birbirine bağlamak için) | – |

Bu sayede örneğin dosya depolama yeri, kullanıcı kaynağı veya veritabanı değiştiğinde
**iş kurallarına ve validasyon koduna dokunulmaz**; yalnızca Infrastructure katmanında yeni bir sınıf yazılır.

### Kullanılan OOP ve tasarım prensipleri

| Prensip | Projedeki karşılığı |
|---|---|
| **Kapsülleme (Encapsulation)** | `ImportJob`, `Customer`, `ImportError` varlıklarının tüm özellikleri `private set`'tir. `ImportJob`'un durumu yalnızca `Start()`, `UpdateProgress()`, `Complete()`, `Fail()` metotlarıyla değişir. Geçersiz bir geçiş (ör. biten bir işi tekrar başlatmak) `DomainException` fırlatır. |
| **Soyutlama (Abstraction)** | Application katmanı `IImportQueue`, `IFileStorage`, `ICsvReader`, `ICustomerRepository` gibi arayüzlerle çalışır; somut sınıfları tanımaz. |
| **Kalıtım (Inheritance)** | Her validasyon kuralı `RecordValidationRule` soyut sınıfından türer. Tüm varlıklar `BaseEntity`'den türer. |
| **Çok biçimlilik (Polymorphism)** | `CustomerRecordValidator`, kuralların hangi sınıf olduğunu bilmeden hepsini aynı `Validate()` çağrısıyla çalıştırır. |
| **Tek sorumluluk (SRP)** | Okuma (`StreamingCsvReader`), kolon eşleme (`CustomerCsvSchema`), doğrulama (`CustomerRecordValidator`), işleme (`ImportProcessor`), yazma (`SqlBulkWriter`), raporlama (`CsvErrorReportWriter`) ayrı sınıflardır. |
| **Açık/Kapalı (OCP)** | Yeni bir validasyon kuralı eklemek için mevcut kod değişmez; yeni bir sınıf yazılıp kaydedilir. |
| **Bağımlılıkların tersine çevrilmesi (DIP)** | Üst seviye modüller (`ImportProcessor`) alt seviye modüllere (`SqlBulkWriter`) değil, soyutlamalara (`ICustomerRepository`) bağımlıdır. Tüm bağımlılıklar Dependency Injection ile verilir. |

---

## 4. Klasör yapısı

```
CustomerImport/
├── CustomerImport.slnx                  # Visual Studio çözüm dosyası
├── Directory.Build.props                # Tüm projelerin ortak ayarları (net9.0, nullable vb.)
├── global.json                          # Kullanılacak .NET SDK sürümü (9.0.x)
├── docker-compose.yml                   # SQL Server + API (geliştirme)
├── docker-compose.prod.yml              # Canlı ortam ayarları (docker-compose.yml'nin üzerine)
├── .env.example                         # Canlı ortam için örnek gizli değerler
├── README.md
├── docs/
│   └── ARCHITECTURE.md                  # Mimari tasarım ve teknik tercihler
│
├── src/
│   ├── CustomerImport.Domain/           # ── ÇEKİRDEK ──
│   │   ├── Common/
│   │   │   ├── BaseEntity.cs            # Ortak Id (UUID v7)
│   │   │   └── DomainException.cs
│   │   ├── Entities/
│   │   │   ├── Customer.cs              # Müşteri
│   │   │   ├── ImportJob.cs             # Aktarım işlemi (durum makinesi)
│   │   │   └── ImportError.cs           # Hatalı / mükerrer satır
│   │   ├── Enums/
│   │   │   ├── ImportStatus.cs          # Pending, Processing, Completed, Failed, PartiallyCompleted
│   │   │   └── ImportErrorType.cs       # Format, Validation, Duplicate
│   │   ├── Rules/
│   │   │   └── TurkishNationalId.cs     # T.C. kimlik no algoritması
│   │   └── ValueObjects/
│   │       └── TransactionNumber.cs     # IMP-yyyyMMdd-HHmmss-XXXXXXXX üretimi
│   │
│   ├── CustomerImport.Application/      # ── KULLANIM SENARYOLARI ──
│   │   ├── Abstractions/                # Dış dünyaya açılan arayüzler (port'lar)
│   │   │   ├── Csv/ICsvReader.cs
│   │   │   ├── Persistence/             # ICustomerRepository, IImportJobRepository, IImportErrorRepository
│   │   │   ├── Queue/IImportQueue.cs
│   │   │   ├── Reporting/IErrorReportWriter.cs
│   │   │   ├── Security/                # IUserStore, IPasswordHasher, ITokenService
│   │   │   └── Storage/IFileStorage.cs
│   │   ├── Common/                      # PagedResult, PageRequest, istisnalar
│   │   ├── Dtos/                        # API'ye dönen veri modelleri
│   │   ├── Import/
│   │   │   ├── Processing/              # ImportProcessor (işleme motoru), ImportJobRecovery
│   │   │   ├── Schema/                  # CSV kolon şeması ve eşleme
│   │   │   ├── Upload/                  # Yüklenen dosyanın boyut/format kontrolü
│   │   │   └── Validation/              # Validator + kurallar (Rules/)
│   │   ├── Options/ImportOptions.cs     # Ayarlar
│   │   ├── Security/Roles.cs            # Admin, User
│   │   ├── Services/                    # ImportJobService, CustomerQueryService, AuthService
│   │   └── DependencyInjection.cs
│   │
│   ├── CustomerImport.Infrastructure/   # ── TEKNİK DETAYLAR ──
│   │   ├── BackgroundJobs/ImportWorker.cs
│   │   ├── Csv/StreamingCsvReader.cs
│   │   ├── Persistence/
│   │   │   ├── AppDbContext.cs
│   │   │   ├── Configurations/          # Tablo, kolon, indeks tanımları
│   │   │   ├── Migrations/              # EF Core migration'ları (InitialCreate)
│   │   │   ├── Repositories/            # Repository uygulamaları
│   │   │   ├── SqlBulkWriter.cs         # SqlBulkCopy sarmalayıcı
│   │   │   └── DatabaseInitializer.cs   # Açılışta migration uygulama
│   │   ├── Security/                    # JWT, PBKDF2 parola özeti, kullanıcı deposu
│   │   ├── Queue/ChannelImportQueue.cs
│   │   ├── Reporting/CsvErrorReportWriter.cs
│   │   ├── Storage/LocalFileStorage.cs
│   │   └── DependencyInjection.cs
│   │
│   └── CustomerImport.Api/              # ── SUNUM ──
│       ├── Controllers/
│       │   ├── AuthController.cs        # Giriş (JWT)
│       │   ├── ImportsController.cs     # Dosya yükleme, takip, hata raporu
│       │   └── CustomersController.cs   # Aktarılan müşteriler (Admin)
│       ├── ErrorHandling/GlobalExceptionHandler.cs
│       ├── Properties/launchSettings.json
│       ├── wwwroot/                     # Web arayüzü (index.html, css, js)
│       ├── appsettings.json
│       ├── CustomerImport.Api.http      # VS içinden istek göndermek için hazır örnekler
│       ├── Dockerfile
│       └── Program.cs
│
├── tests/
│   ├── CustomerImport.Tests/            # Birim (unit) testleri — xUnit
│   └── CustomerImport.IntegrationTests/ # Integration testleri — API + gerçek SQL Server (Testcontainers)
│
├── tools/
│   ├── CustomerImport.SampleGenerator/  # 1 milyon satırlık test CSV'si üretici
│   ├── CustomerImport.PasswordHashTool/ # Kullanıcı parolası için özet üretici
│   └── performans-testi.ps1             # Uçtan uca performans ölçümü
│
└── samples/
    ├── ornek-musteriler.csv             # Geçerli + hatalı + mükerrer örnek kayıtlar (14 satır)
    ├── ornek-musteriler-2.csv           # Veritabanı mükerrer senaryosu (16 satır)
    └── musteriler-10000.csv             # 10.000 kayıtlık örnek dosya (%5 hatalı/mükerrer)
```

---

## 5. Katmanlar ve sınıflar

### 5.1 Domain katmanı

#### `ImportJob` — Aktarım işlemi
Yüklenen her dosya için bir `ImportJob` oluşturulur. Takip edilen bilgiler:

| Özellik | Açıklama |
|---|---|
| `Id` | İşlem kimliği (GUID) |
| `TransactionNumber` | Benzersiz, okunabilir işlem numarası (`IMP-20261129-124501-3F9A1C2B`) |
| `FileName`, `FileSizeBytes`, `StoredFilePath` | Dosya bilgileri |
| `UploadedAt` | Yüklenme tarihi |
| `Status` | İşlem durumu |
| `TotalRecords` | Dosyadan okunan veri satırı sayısı |
| `ProcessedRecords` | İşlenen kayıt (= başarılı + hatalı + mükerrer) |
| `SuccessfulRecords` | Veritabanına aktarılan kayıt |
| `FailedRecords` | Format veya validasyon hatalı kayıt |
| `DuplicateRecords` | Mükerrer olduğu için eklenmeyen kayıt |
| `StartedAt`, `CompletedAt` | İşlem başlangıç ve bitiş zamanı |
| `FailureReason` | İşlem başarısızsa nedeni |

Durum geçişleri yalnızca metotlarla yapılır:

```csharp
var job = ImportJob.Create("musteriler.csv", path, size, now);  // → Pending
job.Start(now);                                                 // → Processing
job.UpdateProgress(total, success, failed, duplicate);          // sayaçlar
job.Complete(now);   // → Completed / PartiallyCompleted / Failed (sonuca göre otomatik)
job.Fail("neden", now);                                         // → Failed
```

#### `Customer` — Müşteri
`CustomerNumber`, `FirstName`, `LastName`, `NationalId`, `Email`, `Phone`, `BirthDate`, `RegisteredAt`
(CSV'deki *Created Date*), `SourceImportJobId` (hangi dosyadan geldiği) ve `ImportedAt` alanlarını tutar.

#### `ImportError` — Hatalı kayıt
`RowNumber` (dosyadaki satır no), `ErrorType`, `ErrorMessage`, `CustomerNumber`, `NationalId` ve
satırın ham hali (`RawData`) saklanır. Kullanıcı hatalı satırı düzeltip tekrar yükleyebilir.

#### `TurkishNationalId` — T.C. kimlik algoritması
Numaranın 11 hane olup olmadığını, rakamlardan oluşup oluşmadığını, 0 ile başlamadığını ve
10. ve 11. kontrol hanelerinin doğruluğunu kontrol eder. Hangi kuralın ihlal edildiğini ayrı ayrı döner;
böylece kullanıcıya net bir hata mesajı gösterilir.

### 5.2 Application katmanı

| Sınıf / Arayüz | Görevi |
|---|---|
| `IImportJobService` / `ImportJobService` | Dosya yükleme, işlem sorgulama, geçmiş listeleme, özet, hata listesi, hata raporu |
| `IImportProcessor` / `ImportProcessor` | **İşleme motoru.** Dosyayı okur, doğrular, mükerrerleri ayıklar, partiler halinde yazar |
| `IImportJobRecovery` / `ImportJobRecovery` | Uygulama açılışında yarım kalan işleri `Failed` yapar, bekleyenleri tekrar kuyruğa alır |
| `UploadedFileValidator` | Dosya uzantısı, boyutu, içerik türü ve adı kontrolü |
| `CustomerCsvSchema` / `CsvColumnMap` | Başlık satırından kolonların yerini bulur, satırı `CustomerCsvRecord`'a çevirir |
| `CustomerRecordValidator` | Kayıt üzerinde tüm kuralları sırayla çalıştırır, **tüm hataları tek seferde** toplar |
| `RecordValidationRule` (soyut) | Validasyon kurallarının ortak tabanı |
| `Rules/*` | Her biri tek bir kontrolü yapan 8 kural sınıfı (bkz. [Validasyon kuralları](#9-validasyon-kuralları)) |
| `ICustomerQueryService` | Aktarılan müşterilerin listelenmesi |
| `IAuthService` / `AuthService` | Kullanıcı adı/parola doğrulama ve token üretimi |

### 5.3 Infrastructure katmanı

| Sınıf | Görevi |
|---|---|
| `AppDbContext` | EF Core veritabanı bağlamı |
| `*Configuration` | Tablo adları, kolon uzunlukları, benzersiz indeksler |
| `ImportJobRepository`, `CustomerRepository`, `ImportErrorRepository` | Veritabanı işlemleri |
| `SqlBulkWriter` | `SqlBulkCopy` ile binlerce satırı tek seferde yazar |
| `StreamingCsvReader` | Dosyayı belleğe almadan, satır satır okuyan CSV ayrıştırıcı |
| `ChannelImportQueue` | `Channel<Guid>` tabanlı bellek içi kuyruk |
| `ImportWorker` | `BackgroundService`; kuyruktan iş alıp `ImportProcessor`'ı çalıştırır |
| `LocalFileStorage` | Yüklenen dosyaları `App_Data/uploads/yyyy/MM/dd/{guid}.csv` olarak saklar |
| `CsvErrorReportWriter` | Hata raporunu Excel uyumlu CSV olarak üretir |
| `DatabaseInitializer` | Açılışta bekleyen migration'ları uygular, SQL Server hazır değilse tekrar dener |
| `Migrations/*` | EF Core migration'ları ve model snapshot'ı |
| `JwtTokenService` | HS256 imzalı JWT üretir |
| `Pbkdf2PasswordHasher` | Parola özetleme ve doğrulama (sabit süreli karşılaştırma) |
| `ConfigurationUserStore` | Kullanıcıları `Security:Users` ayarından okur |
| `SecurityOptionsValidator` | Açılışta anahtar ve kullanıcı ayarlarını doğrular; hatalıysa uygulamayı başlatmaz |

### 5.4 Api katmanı

| Sınıf | Görevi |
|---|---|
| `AuthController` | Giriş ve oturum bilgisi uç noktaları |
| `ImportsController` | Dosya yükleme ve aktarım takibi uç noktaları (giriş gerekir) |
| `CustomersController` | Müşteri sorgulama uç noktaları (yalnızca Admin) |
| `wwwroot/` | Web arayüzü (statik dosyalar) |
| `GlobalExceptionHandler` | Tüm istisnaları Türkçe `ProblemDetails` yanıtına çevirir |
| `Program.cs` | Katmanların bağlanması, istek boyutu sınırları, kimlik doğrulama, Swagger, web arayüzü, veritabanı hazırlığı |

---

## 6. Bir dosyanın yolculuğu (işleme akışı)

```
 Kullanıcı                API (ImportsController)                Arka plan (ImportWorker)
 ─────────                ───────────────────────                ────────────────────────
     │  POST /api/imports        │
     │  (musteriler.csv)         │
     │──────────────────────────►│ 1. Uzantı / boyut / içerik türü kontrolü
     │                           │ 2. Dosya diske kaydedilir
     │                           │ 3. Başlık satırı okunur, kolonlar kontrol edilir
     │                           │ 4. ImportJob oluşturulur (Pending + işlem no)
     │                           │ 5. İş kimliği kuyruğa eklenir ──────────────┐
     │  202 Accepted             │                                             │
     │  { importJobId, işlem no }│                                             ▼
     │◄──────────────────────────│                                   ImportProcessor
     │                                                               Status = Processing
     │  GET /api/imports/{id}                                                  │
     │  (periyodik takip)                                    ┌─────────────────▼─────────────────┐
     │──────────────────────────►  sayaçlar her partide      │ Her satır için:                   │
     │                             güncellenir               │  ├─ Kolon sayısı doğru mu? ──► Format hatası
     │                                                       │  ├─ Validasyon kuralları ───► Validation hatası
     │                                                       │  ├─ Dosyada daha önce var mı? ► Duplicate
     │                                                       │  └─ Partiye ekle                  │
     │                                                       │                                   │
     │                                                       │ Parti 5.000 kayda ulaşınca:       │
     │                                                       │  ├─ Veritabanında var mı? ──► Duplicate
     │                                                       │  ├─ Kalanlar → SqlBulkCopy        │
     │                                                       │  ├─ Hatalar → SqlBulkCopy         │
     │                                                       │  └─ Sayaçlar güncellenir          │
     │                                                       └─────────────────┬─────────────────┘
     │                                                                         ▼
     │                                                       Completed / PartiallyCompleted / Failed
     │  GET /api/imports/{id}/summary
     │  GET /api/imports/{id}/errors
     │  GET /api/imports/{id}/errors/export  (CSV)
```

**Kuyruk nasıl çalışır?** Kuyruk, uygulamanın içinde çalışan bir `Channel<Guid>`'dır ve `ImportWorker`
(`BackgroundService`) tarafından dinlenir. RabbitMQ gibi ayrı bir kuyruk sunucusu kurmaya gerek yoktur.
Dosyalar yüklendikleri sırayla, tek tek işlenir.

**Neden arka planda?** 1 milyon satırlık bir dosyanın işlenmesi dakikalar sürebilir. HTTP isteğini bu süre boyunca
açık tutmak zaman aşımına, kaynak israfına ve kötü kullanıcı deneyimine yol açar. Bunun yerine istek hemen yanıtlanır;
iş veritabanına `Pending` olarak kaydedilir ve kuyruğa alınır.

**Uygulama kapanırsa ne olur?** Kuyrukta yalnızca iş kimliği tutulur, işin kendisi veritabanındadır.
Uygulama yeniden açıldığında `ImportJobRecovery`:
- `Pending` durumundaki işleri tekrar kuyruğa alır,
- `Processing` durumunda kalmış (yarıda kesilmiş) işleri `Failed` yapar.
Aynı dosya tekrar yüklenirse daha önce aktarılmış kayıtlar mükerrer kontrolüne takılır ve tekrar eklenmez.

---

## 7. Veritabanı modeli

Veritabanı ilk çalıştırmada **EF Core migration'larıyla** otomatik oluşturulur (`CustomerImportDb`).
Ayrıntılar: [Veritabanı ve migration'lar](#18-veritabanı-ve-migrationlar).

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

---

## 8. CSV formatı

### Kolonlar

```
Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date
CUST-0001,Ahmet,Yılmaz,10000000146,ahmet.yilmaz@example.com,0532 111 22 33,1985-03-12,2023-06-01 10:15:00
```

| Kolon | Açıklama |
|---|---|
| `Customer ID` | Müşteri numarası |
| `First Name` | Ad |
| `Last Name` | Soyad |
| `National ID` | T.C. kimlik numarası |
| `Email` | E-posta adresi |
| `Phone` | Telefon numarası |
| `Birth Date` | Doğum tarihi |
| `Created Date` | Kaynak sistemdeki kayıt tarihi |

### Esneklikler
- **Kolon sırası serbesttir.** Başlıklar büyük/küçük harf, boşluk, alt çizgi ve tireden bağımsız eşleşir:
  `Customer ID` = `customer_id` = `CustomerId` = `CUSTOMER-ID`.
- **Ayraç otomatik algılanır:** virgül `,`, noktalı virgül `;` (Türkçe Excel) veya sekme.
- **Tırnaklı alanlar** desteklenir: `"Yılmaz, Ayşe"`, kaçışlı tırnak `"O""Brien"`, birden fazla satıra yayılan alanlar.
- **Kodlama:** UTF-8 (BOM'lu veya BOM'suz) ve BOM'lu UTF-16. Türkçe karakterler sorunsuz okunur.
- **Boş satırlar** atlanır ama satır numaraları korunur (hata raporundaki satır no, dosyadaki gerçek satırdır).

### Dosya seviyesinde kontroller (yükleme anında)

| Kontrol | Hata mesajı örneği |
|---|---|
| Dosya boş mu? | `Dosya boş.` |
| Uzantı `.csv` mi? | `Geçersiz dosya formatı: '.xlsx'. İzin verilen uzantılar: .csv.` |
| Boyut sınırı (300 MB) | `Dosya boyutu (350 MB) izin verilen sınırı (300 MB) aşıyor.` |
| İçerik türü | `Geçersiz içerik türü: 'image/png'. Lütfen CSV dosyası yükleyiniz.` |
| Zorunlu kolonlar | `Dosyada zorunlu kolon(lar) eksik: National ID, Email.` |
| Tekrarlanan kolon | `Dosyada birden fazla kez tanımlanmış kolon(lar) var: Email.` |
| İkili (binary) dosya | `Dosya metin tabanlı bir CSV dosyası değil.` |
| Satır sınırı (1.000.000) | İşleme sırasında kontrol edilir; aşılırsa iş `Failed` olur |

---

## 9. Validasyon kuralları

Her satır aşağıdaki kurallardan sırayla geçer. **Bir satırdaki tüm hatalar tek seferde raporlanır**
(ör. hem T.C. kimlik hem e-posta hatalıysa ikisi birden yazılır, ` | ` ile ayrılır).
Bir alan boşsa yalnızca "zorunludur" hatası verilir; aynı alan için format hatası ayrıca üretilmez.

| Sıra | Kural sınıfı | Alan | Kural | Örnek hata mesajı |
|---|---|---|---|---|
| 0 | `RequiredFieldsRule` | Telefon hariç hepsi | Boş olamaz | `E-posta (Email) alanı zorunludur.` |
| 10 | `CustomerNumberRule` | Customer ID | En fazla 50 karakter; harf, rakam, `-`, `_` | `Müşteri numarası geçersiz karakter içeriyor: '#'.` |
| 20 | `NameRule` | First / Last Name | 2–100 karakter; harf (Türkçe dahil), boşluk, `'`, `.`, `-` | `Ad geçersiz karakter içeriyor: '3'.` |
| 30 | `NationalIdRule` | National ID | 11 hane, rakam, 0 ile başlamaz, kontrol haneleri doğru | `T.C. kimlik numarası geçersiz (kontrol haneleri hatalı).` |
| 40 | `EmailRule` | Email | Geçerli format, en fazla 254 karakter, `..` içermez | `E-posta adresi geçersiz formatta: 'elif.celik@'.` |
| 50 | `PhoneRule` | Phone (opsiyonel) | Türkiye formatı; `+90XXXXXXXXXX` olarak normalize edilir | `Telefon numarası geçersiz: '0612 123 45 67'.` |
| 60 | `BirthDateRule` | Birth Date | Geçerli tarih, gelecekte değil, 120 yıldan eski değil | `Doğum tarihi gelecekte bir tarih olamaz.` |
| 70 | `RegisteredDateRule` | Created Date | Geçerli tarih, gelecekte değil, doğum tarihinden önce değil | `Kayıt tarihi doğum tarihinden önce olamaz.` |

### T.C. kimlik numarası algoritması
1. 11 haneli olmalı ve yalnızca rakamlardan oluşmalı.
2. İlk hane 0 olamaz.
3. **10. hane** = ((1, 3, 5, 7, 9. hanelerin toplamı × 7) − (2, 4, 6, 8. hanelerin toplamı)) mod 10
4. **11. hane** = (ilk 10 hanenin toplamı) mod 10

Örnek: `10000000146` → tek haneler toplamı 2, çift haneler toplamı 0 → (2×7 − 0) mod 10 = **4** ✓;
ilk 10 hane toplamı 6 → 6 mod 10 = **6** ✓

### Desteklenen tarih formatları
`yyyy-MM-dd`, `dd.MM.yyyy`, `d.M.yyyy`, `dd/MM/yyyy`, `yyyy/MM/dd`, `yyyyMMdd`.
`Created Date` için saat opsiyoneldir: `HH:mm` veya `HH:mm:ss` (ör. `2024-01-10 09:30:00`, `15.02.2024 14:30`, ISO 8601).

### Normalizasyon
Geçerli kayıtlar veritabanına yazılmadan önce standart hale getirilir:
- E-posta küçük harfe çevrilir: `Ayse.Yilmaz@Example.COM` → `ayse.yilmaz@example.com`
- Telefon tek formata çevrilir: `0532 123 45 67`, `905321234567`, `+90 (532) 123-45-67` → `+905321234567`
- Tüm alanların başındaki/sonundaki boşluklar kırpılır.

---

## 10. Mükerrer kayıt kontrolü

Bir kayıt, **Müşteri No** veya **T.C. Kimlik No** değerlerinden biri başka bir kayıtla aynıysa mükerrer sayılır.
Mükerrer kayıtlar **veritabanına eklenmez**, `Duplicate` türüyle hata raporuna yazılır.

Kontrol 4 katmanda yapılır:

| # | Nerede? | Nasıl? | Örnek mesaj |
|---|---|---|---|
| 1 | **Dosya içinde** | Dosyada görülen anahtarlar bellekte (sözlükte) tutulur | `Dosya içinde mükerrer kayıt: Müşteri No 'CUST-0001' dosyanın 2. satırında zaten mevcut.` |
| 2 | **Veritabanında** | Her parti eklenmeden önce, partideki tüm anahtarlar tek sorguyla kontrol edilir | `Veritabanında mükerrer kayıt: T.C. Kimlik No '10000000214' zaten kayıtlı. Kayıt eklenmedi.` |
| 3 | **Veritabanı indeksi** | `CustomerNumber` ve `NationalId` benzersiz indeksli | Son savunma hattı |
| 4 | **Eşzamanlılık** | Worker işleri **sırayla** işler | İki dosyanın aynı müşteriyi aynı anda eklemesi engellenir |

Notlar:
- Müşteri numarası karşılaştırması **büyük/küçük harfe duyarsızdır** (`cust-1` = `CUST-1`).
- Dosya içinde ilk görülen kayıt geçerli kabul edilir; sonraki tekrarlar mükerrer sayılır.
- Hatalı (validasyondan geçemeyen) bir satır, mükerrer kontrolüne dahil edilmez.

---

## 11. İşlem durumları

```
             ┌──────────┐   worker alır   ┌────────────┐
 yükleme ──► │ Pending  │ ──────────────► │ Processing │
             └──────────┘                 └─────┬──────┘
                                                │
                  ┌─────────────────────────────┼─────────────────────────────┐
                  ▼                             ▼                             ▼
           ┌────────────┐            ┌────────────────────┐            ┌────────────┐
           │ Completed  │            │ PartiallyCompleted │            │   Failed   │
           └────────────┘            └────────────────────┘            └────────────┘
       tüm kayıtlar aktarıldı     bir kısmı aktarıldı;             dosya geçersiz, beklenmeyen
                                  hatalı/mükerrer var              hata veya hiç kayıt aktarılamadı
```

| Durum | Ne zaman? |
|---|---|
| `Pending` | Dosya yüklendi, kuyrukta bekliyor |
| `Processing` | Arka planda işleniyor; sayaçlar her 5.000 kayıtta güncellenir |
| `Completed` | Tüm kayıtlar hatasız aktarıldı |
| `PartiallyCompleted` | En az bir kayıt aktarıldı ama hatalı ve/veya mükerrer kayıtlar da var |
| `Failed` | Dosya boş, kolonlar eksik, satır sınırı aşıldı, beklenmeyen hata oluştu, uygulama işlem sırasında kapandı **veya hiçbir kayıt aktarılamadı** |

`Failed` durumunda neden `failureReason` alanında açıklanır.

---

## 12. API uç noktaları

Tüm uç noktalar XML yorumlarıyla açıklanmıştır. Uygulama çalışınca **Swagger UI**'da
(`https://localhost:7150/swagger`) her uç noktanın açıklaması, parametreleri ve yanıt örnekleri görülebilir
ve doğrudan denenebilir. Enum değerleri JSON'da metin olarak döner (`"Pending"`, `"Duplicate"` vb.).

> **Giriş gerekir.** `/api/auth/login` dışındaki tüm uç noktalar `Authorization: Bearer {token}` başlığı ister.
> Swagger'da önce `POST /api/auth/login` ile token alın, sonra sağ üstteki **Authorize** düğmesine yapıştırın.

| Metot | Uç nokta | Yetki | Açıklama |
|---|---|---|---|
| `POST` | `/api/auth/login` | Herkes | Giriş yap, JWT al |
| `GET` | `/api/auth/me` | Giriş | Oturum bilgisi |
| `POST` | `/api/imports` | Giriş | CSV yükle ve kuyruğa al |
| `GET` | `/api/imports` | Giriş | Yükleme geçmişi (sayfalı, filtreli) |
| `GET` | `/api/imports/{id}` | Giriş | İşlem durumu ve sayaçlar |
| `GET` | `/api/imports/by-transaction/{transactionNumber}` | Giriş | İşlem numarasıyla sorgulama |
| `GET` | `/api/imports/{id}/summary` | Giriş | Sonuç özeti |
| `GET` | `/api/imports/{id}/errors` | Giriş | Hatalı / mükerrer kayıtlar (sayfalı) |
| `GET` | `/api/imports/{id}/errors/export` | Giriş | Hata raporunu CSV olarak indir |
| `GET` | `/api/customers` | Admin | Aktarılan müşteriler |
| `GET` | `/api/customers/{customerNumber}` | Admin | Tek müşteri |

### 12.0 `POST /api/auth/login` — Giriş

```json
{ "userName": "admin", "password": "Admin123!" }
```

**Yanıt — `200 OK`**
```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "tokenType": "Bearer",
  "expiresAt": "2026-11-29T17:45:00Z",
  "userName": "admin",
  "displayName": "Sistem Yöneticisi",
  "role": "Admin"
}
```
Hatalı bilgide `401` ve `"Kullanıcı adı veya parola hatalı."` döner.

### 12.1 `POST /api/imports` — Dosya yükleme

`multipart/form-data` ile `file` alanında gönderilir.

```bash
curl -H "Authorization: Bearer {token}" -F "file=@samples/ornek-musteriler.csv" https://localhost:7150/api/imports
```

**Yanıt — `202 Accepted`** (`Location` başlığında işlem adresi döner)
```json
{
  "importJobId": "0193a0b2-7c4e-7a10-9d2f-5b8e1c3a4f60",
  "transactionNumber": "IMP-20261129-124501-3F9A1C2B",
  "fileName": "ornek-musteriler.csv",
  "status": "Pending",
  "message": "Dosya başarıyla yüklendi ve işlenmek üzere kuyruğa alındı. Durumu işlem numarası ile takip edebilirsiniz."
}
```

### 12.2 `GET /api/imports` — Yükleme geçmişi

| Parametre | Tür | Açıklama |
|---|---|---|
| `page` | int | Sayfa numarası (varsayılan 1) |
| `pageSize` | int | Sayfa büyüklüğü (varsayılan 50, en fazla 1000) |
| `status` | string | `Pending`, `Processing`, `Completed`, `PartiallyCompleted`, `Failed` |
| `fileName` | string | Dosya adında arama |
| `uploadedFrom` / `uploadedTo` | datetime | Yüklenme tarih aralığı (UTC) |

```
GET /api/imports?page=1&pageSize=20&status=PartiallyCompleted
```

**Yanıt — `200 OK`**
```json
{
  "items": [ { "id": "...", "transactionNumber": "IMP-...", "fileName": "ornek-musteriler.csv", "status": "PartiallyCompleted", "...": "..." } ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1,
  "hasNextPage": false,
  "hasPreviousPage": false
}
```

### 12.3 `GET /api/imports/{id}` — İşlem durumu

İşlem sürerken periyodik olarak çağrılarak ilerleme takip edilebilir.

**Yanıt — `200 OK`**
```json
{
  "id": "0193a0b2-7c4e-7a10-9d2f-5b8e1c3a4f60",
  "transactionNumber": "IMP-20261129-124501-3F9A1C2B",
  "fileName": "ornek-musteriler.csv",
  "fileSizeBytes": 1341,
  "uploadedAt": "2026-11-29T09:45:01.123Z",
  "status": "PartiallyCompleted",
  "totalRecords": 14,
  "processedRecords": 14,
  "successfulRecords": 5,
  "failedRecords": 7,
  "duplicateRecords": 2,
  "startedAt": "2026-11-29T09:45:01.250Z",
  "completedAt": "2026-11-29T09:45:01.480Z",
  "durationSeconds": 0.23,
  "failureReason": null
}
```

### 12.4 `GET /api/imports/by-transaction/{transactionNumber}`
Aynı yanıtı işlem numarasıyla döner: `GET /api/imports/by-transaction/IMP-20261129-124501-3F9A1C2B`

### 12.5 `GET /api/imports/{id}/summary` — Sonuç özeti

**Yanıt — `200 OK`**
```json
{
  "importJobId": "0193a0b2-7c4e-7a10-9d2f-5b8e1c3a4f60",
  "transactionNumber": "IMP-20261129-124501-3F9A1C2B",
  "fileName": "ornek-musteriler.csv",
  "status": "PartiallyCompleted",
  "uploadedAt": "2026-11-29T09:45:01.123Z",
  "startedAt": "2026-11-29T09:45:01.250Z",
  "completedAt": "2026-11-29T09:45:01.480Z",
  "durationSeconds": 0.23,
  "totalRecords": 14,
  "processedRecords": 14,
  "successfulRecords": 5,
  "failedRecords": 7,
  "duplicateRecords": 2,
  "successRate": 35.71,
  "failureRate": 50.0,
  "duplicateRate": 14.29,
  "recordsPerSecond": 60.9,
  "errorsByType": { "Format": 1, "Validation": 6, "Duplicate": 2 },
  "summary": "14 kayıttan 5 tanesi aktarıldı; 7 hatalı ve 2 mükerrer kayıt aktarılmadı. Ayrıntılar için hata raporunu inceleyiniz."
}
```

### 12.6 `GET /api/imports/{id}/errors` — Hatalı kayıtlar

| Parametre | Açıklama |
|---|---|
| `page`, `pageSize` | Sayfalama |
| `errorType` | `Format`, `Validation` veya `Duplicate` ile filtre |

```
GET /api/imports/{id}/errors?errorType=Duplicate
```

**Yanıt — `200 OK`**
```json
{
  "items": [
    {
      "rowNumber": 8,
      "errorType": "Duplicate",
      "errorMessage": "Dosya içinde mükerrer kayıt: Müşteri No 'CUST-0001' dosyanın 2. satırında zaten mevcut.",
      "customerNumber": "CUST-0001",
      "nationalId": "10000000764",
      "rawData": "CUST-0001,Can,Arslan,10000000764,can.arslan@example.com,05321234567,1991-09-09,2024-03-10"
    },
    {
      "rowNumber": 9,
      "errorType": "Duplicate",
      "errorMessage": "Dosya içinde mükerrer kayıt: T.C. Kimlik No '10000000214' dosyanın 3. satırında zaten mevcut.",
      "customerNumber": "CUST-0008",
      "nationalId": "10000000214",
      "rawData": "CUST-0008,Şule,Doğan,10000000214,sule.dogan@example.com,05321234567,1993-04-04,2024-03-10"
    }
  ],
  "page": 1, "pageSize": 50, "totalCount": 2, "totalPages": 1, "hasNextPage": false, "hasPreviousPage": false
}
```

### 12.7 `GET /api/imports/{id}/errors/export` — Hata raporu (CSV)

`hata-raporu-IMP-20261129-124501-3F9A1C2B.csv` adıyla dosya indirilir. Excel'de doğrudan açılabilir
(UTF-8 BOM, `;` ayraç).

```
Satır No;Hata Türü;Hata Açıklaması;Müşteri No;T.C. Kimlik No;Ham Veri
5;Validasyon Hatası;T.C. kimlik numarası geçersiz (kontrol haneleri hatalı).;CUST-0004;12345678901;"CUST-0004,Zeynep,..."
6;Validasyon Hatası;E-posta adresi geçersiz formatta: 'elif.celik@'.;CUST-0005;10000000528;"CUST-0005,Elif,..."
8;Mükerrer Kayıt;Dosya içinde mükerrer kayıt: Müşteri No 'CUST-0001' dosyanın 2. satırında zaten mevcut.;...
14;Format Hatası;"Kolon sayısı hatalı: beklenen 8, bulunan 3.";;;"CUST-0013,Eksik,Kolonlu"
```

Rapor veritabanından **akış halinde** üretildiği için milyonlarca hatalı satırda da bellek kullanımı sabittir.

### 12.8 `GET /api/customers` — Aktarılan müşteriler

| Parametre | Açıklama |
|---|---|
| `page`, `pageSize` | Sayfalama |
| `search` | Müşteri no / T.C. kimlik no / e-posta için tam eşleşme; ad ve soyad için "ile başlayan" |
| `importJobId` | Belirli bir dosyadan gelen müşteriler |

```
GET /api/customers?search=Ahmet
GET /api/customers/CUST-0001
```

> Tüm bu istekler `src/CustomerImport.Api/CustomerImport.Api.http` dosyasında hazırdır.
> Visual Studio'da dosyayı açıp isteğin üzerindeki **Send Request** bağlantısına tıklamanız yeterlidir.

---

## 13. Hata yanıtları

Tüm hatalar **ProblemDetails (RFC 7807)** formatında ve Türkçe açıklamayla döner.

| HTTP kodu | Ne zaman? |
|---|---|
| `400 Bad Request` | Dosya boş, uzantı/içerik türü geçersiz, kolonlar eksik, boyut sınırı aşıldı |
| `401 Unauthorized` | Token yok, süresi dolmuş veya kullanıcı adı/parola hatalı |
| `403 Forbidden` | Rol yetkisiz (ör. `User` rolüyle müşteri listesine erişim) |
| `404 Not Found` | İşlem veya müşteri bulunamadı |
| `409 Conflict` | İş kuralı ihlali (ör. geçersiz durum geçişi) |
| `413 Payload Too Large` | İstek sunucunun kabul ettiği boyutu aşıyor |
| `500 Internal Server Error` | Beklenmeyen hata (ayrıntı loglanır, kullanıcıya genel mesaj döner) |

**Örnek — eksik kolonlu dosya (`400`)**
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Dosya doğrulama hatası",
  "status": 400,
  "detail": "Dosyada zorunlu kolon(lar) eksik: National ID, Email. Beklenen başlık: Customer ID,First Name,...",
  "instance": "/api/imports",
  "errors": [
    "Dosyada zorunlu kolon(lar) eksik: National ID, Email.",
    "Beklenen başlık: Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date"
  ]
}
```

---

## 14. Kimlik doğrulama ve yetkilendirme

Sistem **JWT (JSON Web Token)** ile korunur.

1. Kullanıcı `POST /api/auth/login` ile kullanıcı adı ve parolasını gönderir.
2. Bilgiler doğruysa 8 saat (ayarlanabilir) geçerli, imzalı bir **token** döner.
3. Sonraki tüm isteklerde bu token `Authorization: Bearer {token}` başlığıyla gönderilir.

### Roller

| Rol | Yetkiler |
|---|---|
| **Admin** | Tüm aktarım işlemleri + merkezi müşteri verisinin görüntülenmesi (`/api/customers`) |
| **User** | Dosya yükleme, aktarım takibi, hatalı kayıtlar ve hata raporu |

Müşteri listesi T.C. kimlik numarası gibi kişisel veriler içerdiği için yalnızca **Admin** rolüne açıktır.

### Varsayılan kullanıcılar (geliştirme ortamı)

| Kullanıcı adı | Parola | Rol |
|---|---|---|
| `admin` | `Admin123!` | Admin |
| `kullanici` | `Kullanici123!` | User |

> Bu kullanıcılar ve JWT anahtarı yalnızca `appsettings.Development.json` içindedir; **canlı ortamda yüklenmez**.
> Canlı ortamda kendi anahtarınızı ve kullanıcılarınızı vermeniz gerekir (bkz. [Canlı ortam ayarları](#17-canlı-ortam-ayarları)).

### Kullanıcı eklemek veya parola değiştirmek
Kullanıcılar `Security:Users` ayarında tutulur (geliştirmede `appsettings.Development.json`, canlıda ortam değişkenleri). Parolalar düz metin olarak değil,
**PBKDF2 (SHA-256, 100.000 tekrar, rastgele tuz)** özeti olarak saklanır. Yeni özet üretmek için:

```powershell
dotnet run --project tools/CustomerImport.PasswordHashTool -- "YeniParola123!"
```

Çıktıyı ilgili kullanıcının `PasswordHash` alanına yapıştırın:

```json
"Security": {
  "Jwt": { "Issuer": "CustomerImport", "Audience": "CustomerImport.Clients", "SigningKey": "en-az-32-karakterlik-gizli-anahtar", "ExpiryMinutes": 480 },
  "Users": [
    { "UserName": "ayse", "DisplayName": "Ayşe Yılmaz", "Role": "User", "PasswordHash": "PBKDF2-SHA256$100000$...$..." }
  ]
}
```

### Güvenlik ayrıntıları
- Kullanıcı bulunamasa bile parola doğrulaması yapılır; yanıt süresinden kullanıcı adının var olup olmadığı anlaşılamaz.
- Parola özetleri sabit süreli karşılaştırılır (`CryptographicOperations.FixedTimeEquals`).
- Token; yayıncı (issuer), hedef (audience), imza ve süre bakımından doğrulanır.
- Başarısız giriş denemeleri loglanır.

---

## 15. Web arayüzü

Uygulama çalışınca ana adres (`https://localhost:7150/`) doğrudan **web arayüzünü** açar.
Arayüz API projesinin `wwwroot` klasöründedir ve harici bir kütüphane kullanmaz.

| Ekran | Özellikler |
|---|---|
| **Giriş** | Kullanıcı adı / parola ile giriş; oturum tarayıcı sekmesi kapanana kadar korunur |
| **Dosya yükle** | Sürükle-bırak veya dosya seçme, yükleme yüzdesi, işlem numarası |
| **Genel durum** | Toplam / işlenen / tamamlanan / başarısız dosya sayıları |
| **Yükleme geçmişi** | Durum filtresi, ilerleme çubuğu, sayaçlar, süre. İşlenen dosya varken **her 3 saniyede otomatik yenilenir** |
| **İşlem detayı** | Satıra tıklayınca: başarı/hata/mükerrer oranları, hız (kayıt/sn), hata türü dağılımı, özet metni |
| **Hatalı kayıtlar** | Satır no, hata türü, açıklama, ham veri; türe göre filtre ve sayfalama |
| **Hata raporu** | Tek tıkla CSV indirme (Excel uyumlu) |
| **Müşteriler** | (Yalnızca Admin) müşteri no, T.C. kimlik no, e-posta, ad/soyad ile arama |

Swagger'a arayüzün sağ üstündeki **API dokümanı** bağlantısından ulaşabilirsiniz.

---

## 16. Kurulum ve çalıştırma

### Gereksinimler
- **Visual Studio 2022 (17.14 veya üzeri)** — *ASP.NET and web development* iş yükü
- **.NET 9 SDK** (9.0.300 veya üzeri)
- **SQL Server LocalDB** (Visual Studio ile birlikte gelir) veya herhangi bir SQL Server

### Adımlar
1. `CustomerImport.slnx` dosyasını Visual Studio ile açın.
2. NuGet paketlerinin indirilmesini bekleyin (alttaki durum çubuğunda *Restore* tamamlanmalı).
3. Başlatma düğmesinde **CustomerImport.Api** seçili olmalı. Değilse: projeye sağ tıklayın → *Set as Startup Project*.
4. Gerekirse `src/CustomerImport.Api/appsettings.json` içindeki bağlantı cümlesini düzenleyin:
   ```json
   "ConnectionStrings": {
     "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=CustomerImportDb;Trusted_Connection=True;TrustServerCertificate=True"
   }
   ```
5. **F5** ile çalıştırın. Veritabanı ilk açılışta migration'larla otomatik oluşturulur.
6. Tarayıcıda **web arayüzü** açılır: `https://localhost:7150/` → `admin` / `Admin123!` ile giriş yapın.
7. `samples/ornek-musteriler.csv` dosyasını yükleme alanına sürükleyin.
8. Geçmiş listesinde dosyaya tıklayarak özeti ve hatalı kayıtları görün, hata raporunu indirin.

API'yi doğrudan denemek için Swagger: `https://localhost:7150/swagger`
(önce `POST /api/auth/login` → token'ı **Authorize** düğmesine yapıştırın).

### Terminalden çalıştırma
```powershell
dotnet run --project src/CustomerImport.Api
dotnet test
```

### Docker ile çalıştırma
Bilgisayarda .NET veya SQL Server kurulu olmasa bile [Docker Desktop](https://www.docker.com/products/docker-desktop/)
ile tüm sistem tek komutla çalışır:

```powershell
docker compose up -d --build
```

| Adres | Açıklama |
|---|---|
| `http://localhost:8080` | Web arayüzü |
| `http://localhost:8080/swagger` | Swagger |
| `localhost,1433` | SQL Server (kullanıcı `sa`) |

- `sqlserver` konteyneri hazır olana kadar API başlamaz (healthcheck). API de bağlantıyı birkaç kez tekrar dener.
- Veritabanı (`sqldata`) ve yüklenen dosyalar (`uploads`) kalıcı volume'larda tutulur.
- `docker-compose.yml` **geliştirme** içindir: deneme kullanıcılarıyla (`admin` / `Admin123!`) açılır.
  Canlı ortam için [Canlı ortam ayarları](#17-canlı-ortam-ayarları) bölümüne bakın.
- Durdurmak: `docker compose down` · Verilerle birlikte silmek: `docker compose down -v`

---

## 17. Canlı ortam ayarları

Geliştirme ortamındaki deneme kullanıcıları ve JWT anahtarı yalnızca `appsettings.Development.json` dosyasındadır.
`appsettings.json`'da **hiçbir parola veya anahtar yoktur**. Canlı ortamda (`ASPNETCORE_ENVIRONMENT=Production`)
bu değerler ortam değişkenleriyle verilmelidir.

### Açılışta güvenlik kontrolü
Uygulama açılırken `SecurityOptionsValidator` ayarları kontrol eder. Bir sorun varsa **uygulama başlamaz** ve
log'a neyin eksik olduğu yazılır:

| Kontrol | Hata mesajı örneği |
|---|---|
| JWT anahtarı en az 32 karakter | `'Security:Jwt:SigningKey' en az 32 karakter olmalıdır (ortam değişkeni: Security__Jwt__SigningKey).` |
| Geliştirme anahtarı canlıda kullanılamaz | `Geliştirme ortamına ait JWT imzalama anahtarı canlı ortamda kullanılamaz.` |
| En az bir kullanıcı | `'Security:Users' içinde en az bir kullanıcı tanımlanmalıdır.` |
| Geçerli rol (`Admin` / `User`) | `'ayse' kullanıcısı: Role 'SuperUser' geçersiz.` |
| Parola düz metin değil, PBKDF2 özeti | `'ayse' kullanıcısı: PasswordHash PBKDF2 özeti olmalıdır.` |
| Kullanıcı adları benzersiz | `Birden fazla kez tanımlanmış kullanıcı adı: admin.` |

Canlı ortamda ayrıca **HSTS** açılır; tarayıcılar siteye yalnızca HTTPS ile bağlanır.

### 1. Değerleri hazırlayın
```powershell
# Rastgele JWT anahtarı
[Convert]::ToBase64String([byte[]](1..48 | ForEach-Object { Get-Random -Maximum 256 }))

# Yönetici parolasının özeti
dotnet run --project tools/CustomerImport.PasswordHashTool -- "GucluBirParola!2026"
```

### 2a. Docker ile
`.env.example` dosyasını `.env` adıyla kopyalayıp değerleri doldurun. `.env` dosyası `.gitignore`'dadır ve
GitHub'a gönderilmez. Özet `$` içerdiği için **tek tırnak** içinde yazılmalıdır:
```
SA_PASSWORD=Degistir!Guclu-Parola-2026
JWT_SIGNING_KEY=6Jm0r...(en az 32 karakter)
ADMIN_USERNAME=admin
ADMIN_PASSWORD_HASH='PBKDF2-SHA256$100000$...$...'
```
Sonra canlı ortam dosyasıyla birlikte başlatın:
```powershell
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build
```
`.env`'de bir değer eksikse compose başlamadan önce hangi değerin eksik olduğunu söyler.

### 2b. IIS / Windows sunucu veya başka bir ortamda
Aynı ayarları ortam değişkeni olarak verin (`:` yerine `__` kullanılır):
```
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__DefaultConnection=Server=...;Database=CustomerImportDb;...
Security__Jwt__SigningKey=...
Security__Users__0__UserName=admin
Security__Users__0__DisplayName=Sistem Yöneticisi
Security__Users__0__Role=Admin
Security__Users__0__PasswordHash=PBKDF2-SHA256$100000$...
Security__Users__1__UserName=operator
Security__Users__1__Role=User
Security__Users__1__PasswordHash=PBKDF2-SHA256$100000$...
```

### Geliştirmede kendi parolanızı kullanmak (User Secrets)
Deneme parolalarını kendi bilgisayarınızda değiştirmek ama GitHub'a göndermemek isterseniz:
Visual Studio'da **CustomerImport.Api** projesine sağ tıklayın → **Manage User Secrets** → açılan `secrets.json` dosyasına yazın:
```json
{
  "Security": {
    "Users": [
      { "UserName": "admin", "DisplayName": "Sistem Yöneticisi", "Role": "Admin", "PasswordHash": "PBKDF2-SHA256$..." }
    ]
  }
}
```
Bu dosya proje klasörünün dışında tutulur ve commit'lenmez.

---

## 18. Veritabanı ve migration'lar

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

---

## 19. Yapılandırma (appsettings.json)

```json
{
  "ConnectionStrings": { "DefaultConnection": "..." },
  "Database":    { "AutoMigrate": true },
  "Import": {
    "MaxFileSizeBytes": 314572800,
    "MaxRowCount": 1000000,
    "BatchSize": 5000,
    "AllowedExtensions": [ ".csv" ]
  },
  "FileStorage": { "RootPath": "App_Data/uploads" },
  "Security": {
    "Jwt": { "Issuer": "CustomerImport", "Audience": "CustomerImport.Clients", "SigningKey": "...", "ExpiryMinutes": 480 },
    "Users": [ { "UserName": "admin", "DisplayName": "...", "Role": "Admin", "PasswordHash": "PBKDF2-SHA256$..." } ]
  }
}
```

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | LocalDB | SQL Server bağlantı cümlesi |
| `Database:AutoMigrate` | `true` | Açılışta veritabanını otomatik oluştur / güncelle |
| `Import:MaxFileSizeBytes` | 300 MB | İzin verilen en büyük dosya. Kestrel ve form sınırları da buna göre ayarlanır |
| `Import:MaxRowCount` | 1.000.000 | Dosya başına en fazla veri satırı |
| `Import:BatchSize` | 5.000 | Veritabanına toplu yazım parti büyüklüğü (en az 100) |
| `Import:AllowedExtensions` | `.csv` | İzin verilen uzantılar |
| `Import:AllowedContentTypes` | `text/csv`, `application/vnd.ms-excel`, … | İzin verilen içerik türleri |
| `FileStorage:RootPath` | `App_Data/uploads` | Yüklenen dosyaların saklandığı klasör |
| `Security:Jwt:SigningKey` | Boş (geliştirmede `appsettings.Development.json`) | Token imzalama anahtarı, **en az 32 karakter**. Canlıda ortam değişkeniyle verilir |
| `Security:Jwt:ExpiryMinutes` | 480 | Token geçerlilik süresi (dakika) |
| `Security:Users` | Boş (geliştirmede admin, kullanici) | Giriş yapabilecek kullanıcılar (bkz. [Kimlik doğrulama](#14-kimlik-doğrulama-ve-yetkilendirme)) |

Her ayar ortam değişkeniyle ezilebilir (ör. `Security__Jwt__SigningKey`, `ConnectionStrings__DefaultConnection`).

---

## 20. Yüksek hacim için alınan önlemler

| Önlem | Neden? |
|---|---|
| **Akış (streaming) okuma** | Dosya belleğe alınmaz; `StreamingCsvReader` 64 KB tamponla satır satır okur. 300 MB'lık dosya bellekte 300 MB yer kaplamaz. |
| **Parti (batch) işleme** | Kayıtlar 5.000'lik gruplar halinde işlenir; bellekte en fazla bir parti tutulur. |
| **SqlBulkCopy** | EF Core'un satır satır `INSERT` yerine SQL Server'ın toplu yükleme özelliği kullanılır. Kat kat daha hızlıdır. |
| **Parti başına tek mükerrer sorgusu** | 1 milyon kayıt için 1 milyon sorgu yerine parti başına birkaç `IN (...)` sorgusu (SQL Server'ın 2.100 parametre sınırı için 1.000'lik parçalar). |
| **Bellek dostu anahtar takibi** | Dosya içi mükerrer kontrolünde T.C. kimlik numaraları `string` yerine `long` olarak tutulur; 1 milyon kayıtta onlarca MB tasarruf. |
| **Arka plan işleme** | HTTP isteği işlemeyi beklemez; zaman aşımı riski yoktur. |
| **Akışlı hata raporu** | CSV raporu veritabanından satır satır okunup yazılır. |
| **Zaman sıralı GUID (UUID v7)** | Kimlikler sıralı üretildiği için indeks parçalanması azalır, toplu ekleme hızlanır. |
| **Doğru indeksler** | Hata listesi ve geçmiş sorguları büyük tablolarda da hızlıdır. |
| **İlerleme güncellemesi** | Sayaçlar her partide güncellenir; kullanıcı uzun işlemlerde ilerlemeyi görebilir. |

---

## 21. Performans testi

`tools/performans-testi.ps1` script'i uçtan uca ölçüm yapar:

1. 1 milyon satırlık test CSV'si üretir (`%5` hatalı/mükerrer satır içerir; dosya zaten varsa tekrar üretmez).
2. API'ye giriş yapar ve dosyayı yükler.
3. İşlem bitene kadar ilerlemeyi gösterir.
4. Yükleme süresi, işleme süresi, saniyedeki kayıt sayısı ve sonuç sayaçlarını raporlar.

API çalışırken Visual Studio'da **View > Terminal** açıp:

```powershell
.\tools\performans-testi.ps1                                  # Visual Studio (https://localhost:7150)
.\tools\performans-testi.ps1 -BaseUrl http://localhost:8080   # Docker
.\tools\performans-testi.ps1 -Rows 100000                     # daha küçük deneme
```

> Script çalışmazsa önce şu komutu verin: `Set-ExecutionPolicy -Scope Process Bypass`

**Ölçüm sonucu** (29.11.2026 · Windows · Visual Studio 2022 Debug · SQL Server LocalDB · `%5` hata oranı):

| Ölçüm | Değer |
|---|---|
| Toplam kayıt | **1.000.000** |
| Başarılı | 950.342 |
| Hatalı | 41.638 |
| Mükerrer | 8.020 |
| Yükleme süresi | 1,7 sn |
| İşleme süresi | **41,2 sn** |
| Hız | **≈24.250 kayıt/sn** |

Yani 1 milyon satırlık bir dosya **bir dakikadan kısa sürede** doğrulanıp aktarıldı. Hatalı (%4,2) ve mükerrer (%0,8)
oranları, test verisi üreticisinin %5 hata oranıyla uyumludur. Ölçüm Debug modunda ve yerel LocalDB üzerinde yapıldı;
Release derlemesi ve tam bir SQL Server ile sonuçların daha iyi olması beklenir.

Kendi ölçümlerinizi bu tabloya ekleyebilirsiniz:

| Satır | Ortam | İşleme süresi | Hız (kayıt/sn) |
|---|---|---|---|
| 1.000.000 | Visual Studio 2022 (Debug) + LocalDB | 41,2 sn | 24.254 |
| 1.000.000 | Docker Desktop (WSL2) + SQL Server 2022 konteyneri | 59,9 sn | 16.708 |

**Docker ölçümü:** 950.350 başarılı · 41.638 hatalı · 8.012 mükerrer. Docker'daki veritabanı boş olduğu için
LocalDB ölçümüne göre 8 kayıt daha fazla aktarıldı: bu 8 T.C. kimlik numarası, LocalDB'ye daha önce yüklenen
örnek CSV dosyalarında zaten bulunduğu için orada **veritabanı mükerrer kontrolüne** takılmıştı. Docker'da
işlem, konteynerler arası ağ ve WSL2 disk katmanı nedeniyle biraz daha uzun sürdü; yine de bir dakikanın altında kaldı.

> Aynı dosya ikinci kez yüklenirse tüm kayıtlar mükerrer sayılır. Temiz ölçüm için veritabanını sıfırlayın
> (LocalDB: SQL Server Object Explorer'dan `CustomerImportDb`'yi silin · Docker: `docker compose down -v`).

---

## 22. Testler

İki test projesi vardır:

| Proje | Tür | Gereksinim | Çalıştırma |
|---|---|---|---|
| `tests/CustomerImport.Tests` | Birim (unit) | Yok | `dotnet test tests/CustomerImport.Tests` |
| `tests/CustomerImport.IntegrationTests` | Entegrasyon (integration) | Docker Desktop **veya** bir SQL Server | `dotnet test tests/CustomerImport.IntegrationTests` |

Visual Studio'da **Test > Test Explorer > Run All** ikisini birlikte çalıştırır (komut satırında: `dotnet test`).

### 22.1 Birim testleri

`tests/CustomerImport.Tests` projesi xUnit ile yazılmıştır.

| Test sınıfı | Neyi test eder? |
|---|---|
| `TurkishNationalIdTests` | Geçerli/geçersiz T.C. kimlik numaraları, her hata türü |
| `ImportJobTests` | Durum geçişleri, nihai durumun belirlenmesi, işlem numarasının benzersizliği |
| `CustomerRecordValidatorTests` | Zorunlu alanlar, e-posta, telefon normalizasyonu, tarih kuralları, çoklu hata |
| `StreamingCsvReaderTests` | Ayraç algılama, tırnaklı alanlar, çok satırlı alanlar, BOM, bozuk satır, satır numaraları |
| `Pbkdf2PasswordHasherTests` | Parola özeti üretme/doğrulama, geçersiz özet biçimleri |
| `JwtTokenServiceTests` | Token üretimi ve doğrulanması, rol bilgisi, kısa anahtarın reddedilmesi |
| `AuthServiceTests` | Doğru/yanlış kullanıcı adı ve parola ile giriş |
| `SecurityOptionsValidatorTests` | Kısa/geliştirme anahtarı, kullanıcısız ayar, geçersiz rol, düz metin parola, tekrarlanan kullanıcı |
| `ImportProcessorTests` | **Uçtan uca:** hatalı/mükerrer ayrıştırma, veritabanı mükerrer kontrolü, partiler arası mükerrer kontrolü, eksik kolon, satır sınırı, tekrar işleme koruması |

`ImportProcessorTests` gerçek veritabanı yerine **in-memory sahte repository'ler** kullanır
(`TestHelpers/InMemoryFakes.cs`). Bu, Clean Architecture'ın sağladığı test edilebilirliğin bir örneğidir:
işleme motoru, veritabanı olmadan test edilebilir.

### 22.2 Integration testleri

`tests/CustomerImport.IntegrationTests` projesi uygulamayı **olduğu gibi** çalıştırır: `WebApplicationFactory`
ile API bellekte ayağa kalkar (Program.cs, middleware'ler, JWT, arka plan worker'ı, EF Core migration'ları ve
SqlBulkCopy dahil) ve **gerçek bir SQL Server**'a bağlanır. Sahte (mock) bileşen kullanılmaz.

- SQL Server, **Testcontainers** ile Docker'da otomatik başlatılır (`mcr.microsoft.com/mssql/server:2022-latest`)
  ve testler bitince silinir. İlk çalıştırmada imaj indirileceği için birkaç dakika sürebilir.
- Her test **kendi boş veritabanını** oluşturur (migration'larla) ve test sonunda siler; testler birbirini etkilemez.
- Docker kullanmak istemezseniz mevcut bir SQL Server'ı ortam değişkeniyle verebilirsiniz:

```powershell
# LocalDB ile (Docker gerekmez)
$env:CUSTOMERIMPORT_TEST_SQL = "Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test tests/CustomerImport.IntegrationTests
```

| Test sınıfı | Neyi test eder? |
|---|---|
| `AuthEndpointsTests` | Doğru/yanlış bilgilerle giriş, token ile `/api/auth/me`, token olmadan `401`, `User` rolünün müşteri verisine erişiminde `403` |
| `ImportEndpointsTests` | **Uçtan uca akış:** `samples/ornek-musteriler.csv` yükleme (`202` + işlem numarası) → arka plan işleme → `PartiallyCompleted` (5 başarılı · 7 hatalı · 2 mükerrer) → hata satır numaraları, hata türü dağılımı, işlem numarasıyla sorgu, veritabanına yazılan müşteriler, telefon normalizasyonu, CSV hata raporu indirme |
| | Aynı dosyanın ikinci kez yüklenmesi: 5 kayıt **veritabanında mükerrer** sayılır, hiçbir kayıt eklenmez, iş `Failed` olur |
| | `.txt` dosyası, zorunlu kolonları eksik dosya ve boş dosya yükleme anında `400` ile reddedilir; işlem oluşturulmaz. Olmayan işlem için `404` |
| `LargeFileImportTests` | `samples/musteriler-10000.csv` (10.000 kayıt) partiler halinde SqlBulkCopy ile aktarılır; sayaçlar, hata türleri ve veritabanındaki satır sayısı beklenen değerlerle birebir doğrulanır |

---

## 23. Örnek veri ve 1 milyon satırlık test

### Küçük örnek dosya
`samples/ornek-musteriler.csv` — 14 satırlık, her senaryoyu içeren örnek:

| Satır | Senaryo | Sonuç |
|---|---|---|
| 2, 3, 4, 12, 15 | Geçerli kayıtlar (farklı tarih ve telefon formatları, tırnaklı alan) | ✔ Aktarılır |
| 5 | Geçersiz T.C. kimlik | ✘ Validation |
| 6 | Hatalı e-posta | ✘ Validation |
| 7 | Ad boş | ✘ Validation |
| 8 | Müşteri no dosyada tekrar | ✘ Duplicate |
| 9 | T.C. kimlik dosyada tekrar | ✘ Duplicate |
| 10 | Gelecekte doğum tarihi | ✘ Validation |
| 11 | Geçersiz telefon | ✘ Validation |
| 13 | Kayıt tarihi doğum tarihinden önce | ✘ Validation |
| 14 | Eksik kolon | ✘ Format |

**Beklenen sonuç:** `PartiallyCompleted` · Toplam 14 · Başarılı 5 · Hatalı 7 · Mükerrer 2.
Aynı dosya **ikinci kez** yüklenirse 5 geçerli kayıt da veritabanında mükerrer olarak raporlanır ve
iş `Failed` olur (hiçbir yeni kayıt aktarılamadığı için).

### İkinci örnek dosya
`samples/ornek-musteriler-2.csv` — 16 satır. Yeni müşteri numaraları kullanır; ilk dosya yüklendikten **sonra**
yüklendiğinde veritabanı mükerrer kontrolünü de gösterir:

| Satır | Senaryo | Sonuç |
|---|---|---|
| 2–7, 17 | Geçerli kayıtlar (farklı tarih/telefon biçimleri, büyük harfli e-posta, tırnaklı ad, boş telefon) | ✔ Aktarılır |
| 8 | T.C. kimlik 10 haneli | ✘ Validation |
| 9 | E-posta `@@` içeriyor | ✘ Validation |
| 10 | Soyad boş **ve** geçersiz doğum tarihi (31 Şubat) — tek satırda iki hata | ✘ Validation |
| 11 | Geçersiz telefon | ✘ Validation |
| 16 | Kayıt tarihi gelecekte | ✘ Validation |
| 12 | Müşteri no dosyada tekrar (`CUST-1002`) | ✘ Duplicate (dosya içi) |
| 13 | T.C. kimlik dosyada tekrar (2. satırla aynı) | ✘ Duplicate (dosya içi) |
| 14 | `CUST-0001` ilk dosyadan veritabanında kayıtlı | ✘ Duplicate (veritabanı) |
| 15 | T.C. kimlik ilk dosyadaki `CUST-0002` ile aynı | ✘ Duplicate (veritabanı) |

**Beklenen sonuç (ilk dosyadan sonra yüklenirse):** `PartiallyCompleted` · Toplam 16 · Başarılı 7 · Hatalı 5 · Mükerrer 4.
Boş bir veritabanına yüklenirse 14. ve 15. satırlar da aktarılır: Başarılı 9 · Hatalı 5 · Mükerrer 2.

### 10.000 kayıtlık örnek dosya
`samples/musteriler-10000.csv` — **10.000 kayıt** (≈1 MB). `tools/CustomerImport.SampleGenerator` ile %5 hata oranıyla
üretilmiştir (03.12.2026 tarihinde: `dotnet run --project tools/CustomerImport.SampleGenerator -c Release -- 10000 samples/musteriler-10000.csv 5`).
Satırların %5'i bilerek hatalı veya mükerrerdir: geçersiz T.C. kimlik, hatalı e-posta, boş ad, gelecekte doğum tarihi,
eksik kolon ve dosya içinde tekrar eden müşteri numarası.

**Beklenen sonuç (boş veritabanına yüklendiğinde):**

| Sayaç | Değer |
|---|---|
| Durum | `PartiallyCompleted` |
| Toplam | 10.000 |
| Başarılı | **9.502** (%95,02) |
| Hatalı | 419 (347 `Validation` + 72 `Format`) |
| Mükerrer | 79 (dosya içi) |

Bu değerler `LargeFileImportTests` integration testinde birebir doğrulanır.

> Bu dosyadaki bazı T.C. kimlik numaraları `samples/ornek-musteriler.csv` ile aynıdır (iki dosya da aynı
> algoritmayla `10000000146`'dan başlar). Önce küçük örnek dosya yüklendiyse bu kayıtlar **veritabanında mükerrer**
> olarak raporlanır; bu beklenen davranıştır.

### 1 milyon satırlık dosya üretme
```powershell
dotnet run --project tools/CustomerImport.SampleGenerator -c Release -- 1000000 musteriler-1m.generated.csv 5
```

| Parametre | Açıklama |
|---|---|
| 1. | Satır sayısı (varsayılan 1.000.000) |
| 2. | Çıktı dosyası |
| 3. | Hata oranı % (varsayılan 5). Bu oranda satır bilerek hatalı veya mükerrer üretilir |

Üretilen dosya yaklaşık 120 MB'dır ve `.gitignore` tarafından hariç tutulur (`*.generated.csv`).

---

## 24. Projeyi genişletme

### Yeni bir validasyon kuralı eklemek
1. `src/CustomerImport.Application/Import/Validation/Rules/` altına yeni bir sınıf ekleyin:
   ```csharp
   public sealed class GmailYasakRule : RecordValidationRule
   {
       public override int Order => 45; // EmailRule'dan sonra çalışsın

       public override void Validate(CustomerCsvRecord record, RecordValidationContext context)
       {
           if (record.Email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase))
               context.AddError("Gmail adresleri kabul edilmemektedir.");
       }
   }
   ```
2. `DefaultValidationRules.Create()` listesine `new GmailYasakRule()` ekleyin. Başka hiçbir yere dokunmanız gerekmez.

### Telefonu zorunlu yapmak
`RequiredFieldsRule.Validate()` içine şu satırı ekleyin:
```csharp
Check(record.Phone, CustomerCsvSchema.Phone, "Telefon", context);
```

### Kullanıcıları veritabanından okumak
`IUserStore` arayüzünü uygulayan bir `DatabaseUserStore` sınıfı yazıp `Infrastructure/DependencyInjection.cs`
içinde `ConfigurationUserStore` yerine kaydetmek yeterlidir. Giriş ve token kodu değişmez.

### Dosyaları bulutta saklamak
Aynı şekilde `IFileStorage` arayüzünü uygulayan bir `AzureBlobFileStorage` / `S3FileStorage` sınıfı yazılabilir.

---

## 25. Sık karşılaşılan sorunlar

| Sorun | Çözüm |
|---|---|
| **Proje Visual Studio'da açılıyor ama çalışmıyor / derlenmiyor** | `global.json` 9.0.x SDK istiyor. *Visual Studio Installer*'dan VS 2022'yi 17.14+ sürümüne güncelleyin ve .NET 9 SDK'nın kurulu olduğundan emin olun (`dotnet --list-sdks`). |
| **"A project with an Output Type of Class Library cannot be started directly"** | Başlangıç projesi yanlış. `CustomerImport.Api`'ye sağ tıklayın → *Set as Startup Project*. |
| **Veritabanına bağlanılamıyor** | LocalDB kurulu mu? Komut satırında `sqllocaldb info` çalıştırın. Değilse *Visual Studio Installer* → *Individual components* → *SQL Server Express LocalDB*. Ya da `appsettings.json`'daki bağlantı cümlesini kendi SQL Server'ınıza göre değiştirin. |
| **Tarayıcıda sertifika uyarısı** | İlk çalıştırmada çıkan "ASP.NET Core SSL sertifikasına güvenilsin mi?" sorusuna *Evet* deyin veya `dotnet dev-certs https --trust` çalıştırın. |
| **Büyük dosya yüklenirken `413` hatası** | `Import:MaxFileSizeBytes` değerini artırın. IIS üzerinde çalıştırılıyorsa `web.config` içindeki `maxAllowedContentLength` da artırılmalıdır. |
| **Excel'de hata raporunda Türkçe karakterler bozuk** | Rapor UTF-8 BOM ile üretilir; dosyayı çift tıklayarak açın. *Veri > Metinden* ile açıyorsanız kodlamayı *UTF-8* seçin. |
| **Uygulama açılmıyor: `OptionsValidationException`** | Güvenlik ayarları eksik veya hatalı. Hata mesajı hangi ayarın düzeltileceğini söyler (bkz. [Canlı ortam ayarları](#17-canlı-ortam-ayarları)). |
| **`401 Unauthorized`** | Giriş yapılmamış veya token süresi dolmuş. Arayüzde tekrar giriş yapın; Swagger'da yeni token alıp **Authorize**'a yapıştırın. |
| **`403 Forbidden`** | `User` rolü müşteri listesine erişemez; `admin` ile giriş yapın. |
| **Docker'da API açılmıyor** | `docker compose logs api` ile logları inceleyin. SQL Server'ın ilk açılışı 30-60 sn sürebilir. |
| **Performans script'i "running scripts is disabled" hatası veriyor** | Önce `Set-ExecutionPolicy -Scope Process Bypass` çalıştırın. |
| **İş `Processing`'de takılı kaldı** | Uygulama işlem sırasında kapatılmış olabilir. Uygulama yeniden başlatıldığında bu iş otomatik olarak `Failed` yapılır; dosyayı tekrar yükleyin. |

---

## 26. Git ve branch stratejisi

| Branch | Amaç |
|---|---|
| `master` | Kararlı, yayına hazır sürüm |
| `development` | Aktif geliştirme. Tüm geliştirmeler burada yapılır; kararlı hale gelince `master`'a birleştirilir |

Commit mesajları Türkçe yazılır ve her geliştirme aşaması ayrı bir commit'tir:

```
* Docker performans ölçümü README'ye eklendi
* Performans ölçüm sonuçları README'ye eklendi
* Canlı ortam güvenlik ayarları ve açılış doğrulaması
* İkinci örnek CSV dosyası eklendi
* Performans testi script'i ve README güncellemesi
* Docker desteği eklendi
* Web arayüzü eklendi
* JWT kimlik doğrulama ve rol bazlı yetkilendirme eklendi
* EF Core migration'ları eklendi
* Detaylı README dokümantasyonu eklendi
* Proje .NET 9'a taşındı: Visual Studio 2022 uyumluluğu
* Başlangıç projesi düzeltildi: API projesi çözümde ilk sıraya alındı
* Dokümantasyon, örnek CSV ve test verisi üretici eklendi
* Birim testleri eklendi
* Web API katmanı eklendi: açıklamalı endpoint'ler, hata yönetimi ve OpenAPI dokümanı
* Infrastructure katmanı eklendi: EF Core, toplu yazım, CSV okuyucu ve arka plan kuyruğu
* Aktarım işleme motoru ve uygulama servisleri eklendi
* Application katmanı: arayüzler, DTO'lar ve kayıt validasyon kuralları eklendi
* Domain katmanı eklendi: müşteri, aktarım işlemi ve hata varlıkları, T.C. kimlik doğrulama kuralı
* İlk kurulum: çözüm dosyası, ortak derleme ayarları ve .gitignore eklendi   ← master
```

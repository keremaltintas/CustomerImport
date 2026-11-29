# Müşteri Veri Aktarım Sistemi (CustomerImport)

Farklı kaynaklardan gelen müşteri verilerini **CSV dosyaları** üzerinden alan, her kaydı iş kurallarına göre doğrulayan,
**hatalı** ve **mükerrer** kayıtları ayrıştırıp raporlayan, geçerli kayıtları ise **merkezi müşteri veritabanına** aktaran
bir **.NET 9 Web API** projesidir.

| | |
|---|---|
| **Kapasite** | Tek dosyada 1.000.000 satıra kadar |
| **İşleme modeli** | Arka planda, kuyruk üzerinden (yükleme anında `202 Accepted`) |
| **Mükerrer kayıt** | Dosya içinde ve veritabanında kontrol edilir, **eklenmez** |
| **Hata raporu** | Satır numarası + hata açıklaması; API'den listelenir, CSV olarak indirilir |
| **Mimari** | Clean Architecture, OOP, SOLID |
| **Teknolojiler** | .NET 9, ASP.NET Core Web API, EF Core 9, SQL Server, SqlBulkCopy, Swagger, xUnit |

---

## İçindekiler

1. [Projenin amacı](#1-projenin-amacı)
2. [Kullanılan teknolojiler](#2-kullanılan-teknolojiler)
3. [Mimari](#3-mimari)
4. [Klasör yapısı](#4-klasör-yapısı)
5. [Katmanlar ve sınıflar](#5-katmanlar-ve-sınıflar)
6. [Bir dosyanın yolculuğu (işleme akışı)](#6-bir-dosyanın-yolculuğu-i̇şleme-akışı)
7. [Veritabanı modeli](#7-veritabanı-modeli)
8. [CSV formatı](#8-csv-formatı)
9. [Validasyon kuralları](#9-validasyon-kuralları)
10. [Mükerrer kayıt kontrolü](#10-mükerrer-kayıt-kontrolü)
11. [İşlem durumları](#11-i̇şlem-durumları)
12. [API uç noktaları (örnek istek ve yanıtlarla)](#12-api-uç-noktaları)
13. [Hata yanıtları](#13-hata-yanıtları)
14. [Kurulum ve çalıştırma](#14-kurulum-ve-çalıştırma)
15. [Yapılandırma (appsettings.json)](#15-yapılandırma-appsettingsjson)
16. [Yüksek hacim için alınan önlemler](#16-yüksek-hacim-için-alınan-önlemler)
17. [Testler](#17-testler)
18. [Örnek veri ve 1 milyon satırlık test](#18-örnek-veri-ve-1-milyon-satırlık-test)
19. [Projeyi genişletme](#19-projeyi-genişletme)
20. [Sık karşılaşılan sorunlar](#20-sık-karşılaşılan-sorunlar)
21. [Git ve branch stratejisi](#21-git-ve-branch-stratejisi)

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
| **BackgroundService** | Kuyruğu dinleyen arka plan işleyicisi |
| **Swashbuckle (Swagger UI)** | XML yorumlarından üretilen etkileşimli API dokümanı |
| **ProblemDetails (RFC 7807)** | Standart, Türkçe açıklamalı hata yanıtları |
| **xUnit** | Birim ve uçtan uca testler |

> Proje ilk olarak .NET 10 hedefliyordu. Visual Studio 2022 .NET 10'u desteklemediği için **.NET 9**'a taşındı.
> Visual Studio 2026 kullanılırsa `Directory.Build.props` içindeki `net9.0` değeri `net10.0` yapılarak
> (paket sürümleriyle birlikte) .NET 10'a geçilebilir.

---

## 3. Mimari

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

Bu sayede örneğin kuyruk teknolojisi (RabbitMQ'ya geçmek gibi) veya veritabanı değiştiğinde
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
├── README.md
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
│   │   │   └── Storage/IFileStorage.cs
│   │   ├── Common/                      # PagedResult, PageRequest, istisnalar
│   │   ├── Dtos/                        # API'ye dönen veri modelleri
│   │   ├── Import/
│   │   │   ├── Processing/              # ImportProcessor (işleme motoru), ImportJobRecovery
│   │   │   ├── Schema/                  # CSV kolon şeması ve eşleme
│   │   │   ├── Upload/                  # Yüklenen dosyanın boyut/format kontrolü
│   │   │   └── Validation/              # Validator + kurallar (Rules/)
│   │   ├── Options/ImportOptions.cs     # Ayarlar
│   │   ├── Services/                    # ImportJobService, CustomerQueryService
│   │   └── DependencyInjection.cs
│   │
│   ├── CustomerImport.Infrastructure/   # ── TEKNİK DETAYLAR ──
│   │   ├── BackgroundJobs/ImportWorker.cs
│   │   ├── Csv/StreamingCsvReader.cs
│   │   ├── Persistence/
│   │   │   ├── AppDbContext.cs
│   │   │   ├── Configurations/          # Tablo, kolon, indeks tanımları
│   │   │   ├── Repositories/            # Repository uygulamaları
│   │   │   ├── SqlBulkWriter.cs         # SqlBulkCopy sarmalayıcı
│   │   │   └── DatabaseInitializer.cs   # Açılışta veritabanı oluşturma
│   │   ├── Queue/ChannelImportQueue.cs
│   │   ├── Reporting/CsvErrorReportWriter.cs
│   │   ├── Storage/LocalFileStorage.cs
│   │   └── DependencyInjection.cs
│   │
│   └── CustomerImport.Api/              # ── SUNUM ──
│       ├── Controllers/
│       │   ├── ImportsController.cs     # Dosya yükleme, takip, hata raporu
│       │   └── CustomersController.cs   # Aktarılan müşteriler
│       ├── ErrorHandling/GlobalExceptionHandler.cs
│       ├── Properties/launchSettings.json
│       ├── appsettings.json
│       ├── CustomerImport.Api.http      # VS içinden istek göndermek için hazır örnekler
│       └── Program.cs
│
├── tests/
│   └── CustomerImport.Tests/            # xUnit testleri
│
├── tools/
│   └── CustomerImport.SampleGenerator/  # 1 milyon satırlık test CSV'si üretici
│
└── samples/
    └── ornek-musteriler.csv             # Geçerli + hatalı + mükerrer örnek kayıtlar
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
| `DatabaseInitializer` | Açılışta veritabanını oluşturur veya migration'ları uygular |

### 5.4 Api katmanı

| Sınıf | Görevi |
|---|---|
| `ImportsController` | Dosya yükleme ve aktarım takibi uç noktaları |
| `CustomersController` | Müşteri sorgulama uç noktaları |
| `GlobalExceptionHandler` | Tüm istisnaları Türkçe `ProblemDetails` yanıtına çevirir |
| `Program.cs` | Katmanların bağlanması, istek boyutu sınırları, Swagger, veritabanı hazırlığı |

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

Veritabanı ilk çalıştırmada otomatik oluşturulur (`CustomerImportDb`).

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

| Metot | Uç nokta | Açıklama |
|---|---|---|
| `POST` | `/api/imports` | CSV yükle ve kuyruğa al |
| `GET` | `/api/imports` | Yükleme geçmişi (sayfalı, filtreli) |
| `GET` | `/api/imports/{id}` | İşlem durumu ve sayaçlar |
| `GET` | `/api/imports/by-transaction/{transactionNumber}` | İşlem numarasıyla sorgulama |
| `GET` | `/api/imports/{id}/summary` | Sonuç özeti |
| `GET` | `/api/imports/{id}/errors` | Hatalı / mükerrer kayıtlar (sayfalı) |
| `GET` | `/api/imports/{id}/errors/export` | Hata raporunu CSV olarak indir |
| `GET` | `/api/customers` | Aktarılan müşteriler |
| `GET` | `/api/customers/{customerNumber}` | Tek müşteri |

### 12.1 `POST /api/imports` — Dosya yükleme

`multipart/form-data` ile `file` alanında gönderilir.

```bash
curl -F "file=@samples/ornek-musteriler.csv" https://localhost:7150/api/imports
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

## 14. Kurulum ve çalıştırma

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
5. **F5** ile çalıştırın. Veritabanı ilk açılışta otomatik oluşturulur.
6. Tarayıcıda **Swagger UI** açılır: `https://localhost:7150/swagger`
7. Swagger'da `POST /api/imports` → *Try it out* → `samples/ornek-musteriler.csv` dosyasını seçin → *Execute*.
8. Dönen `importJobId` ile `GET /api/imports/{id}/summary` çağırarak sonucu görün.

### Terminalden çalıştırma
```powershell
dotnet run --project src/CustomerImport.Api
dotnet test
```

### Migration ile çalışmak (opsiyonel)
Uygulama, projede migration yoksa şemayı modelden oluşturur (`EnsureCreated`).
Şema değişikliklerini sürümlemek isterseniz *Package Manager Console*'da
(*Default project*: `CustomerImport.Infrastructure`):
```powershell
Add-Migration InitialCreate -StartupProject CustomerImport.Api
Update-Database -StartupProject CustomerImport.Api
```
Migration eklendikten sonra uygulama açılışta otomatik olarak `Migrate()` kullanır.
(Daha önce `EnsureCreated` ile oluşmuş veritabanını silip yeniden oluşturun.)

---

## 15. Yapılandırma (appsettings.json)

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
  "FileStorage": { "RootPath": "App_Data/uploads" }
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

---

## 16. Yüksek hacim için alınan önlemler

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

## 17. Testler

`tests/CustomerImport.Tests` projesi xUnit ile yazılmıştır. Visual Studio'da **Test > Test Explorer > Run All**
(veya `dotnet test`).

| Test sınıfı | Neyi test eder? |
|---|---|
| `TurkishNationalIdTests` | Geçerli/geçersiz T.C. kimlik numaraları, her hata türü |
| `ImportJobTests` | Durum geçişleri, nihai durumun belirlenmesi, işlem numarasının benzersizliği |
| `CustomerRecordValidatorTests` | Zorunlu alanlar, e-posta, telefon normalizasyonu, tarih kuralları, çoklu hata |
| `StreamingCsvReaderTests` | Ayraç algılama, tırnaklı alanlar, çok satırlı alanlar, BOM, bozuk satır, satır numaraları |
| `ImportProcessorTests` | **Uçtan uca:** hatalı/mükerrer ayrıştırma, veritabanı mükerrer kontrolü, partiler arası mükerrer kontrolü, eksik kolon, satır sınırı, tekrar işleme koruması |

`ImportProcessorTests` gerçek veritabanı yerine **in-memory sahte repository'ler** kullanır
(`TestHelpers/InMemoryFakes.cs`). Bu, Clean Architecture'ın sağladığı test edilebilirliğin bir örneğidir:
işleme motoru, veritabanı olmadan test edilebilir.

---

## 18. Örnek veri ve 1 milyon satırlık test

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

## 19. Projeyi genişletme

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

### RabbitMQ / Azure Service Bus'a geçmek
Birden fazla API sunucusu çalıştırılacaksa bellek içi kuyruk yeterli olmaz.
`IImportQueue` arayüzünü uygulayan yeni bir sınıf yazıp `Infrastructure/DependencyInjection.cs` içinde
`ChannelImportQueue` yerine kaydetmek yeterlidir. Application katmanı değişmez.

### Dosyaları bulutta saklamak
Aynı şekilde `IFileStorage` arayüzünü uygulayan bir `AzureBlobFileStorage` / `S3FileStorage` sınıfı yazılabilir.

---

## 20. Sık karşılaşılan sorunlar

| Sorun | Çözüm |
|---|---|
| **Proje Visual Studio'da açılıyor ama çalışmıyor / derlenmiyor** | `global.json` 9.0.x SDK istiyor. *Visual Studio Installer*'dan VS 2022'yi 17.14+ sürümüne güncelleyin ve .NET 9 SDK'nın kurulu olduğundan emin olun (`dotnet --list-sdks`). |
| **"A project with an Output Type of Class Library cannot be started directly"** | Başlangıç projesi yanlış. `CustomerImport.Api`'ye sağ tıklayın → *Set as Startup Project*. |
| **Veritabanına bağlanılamıyor** | LocalDB kurulu mu? Komut satırında `sqllocaldb info` çalıştırın. Değilse *Visual Studio Installer* → *Individual components* → *SQL Server Express LocalDB*. Ya da `appsettings.json`'daki bağlantı cümlesini kendi SQL Server'ınıza göre değiştirin. |
| **Tarayıcıda sertifika uyarısı** | İlk çalıştırmada çıkan "ASP.NET Core SSL sertifikasına güvenilsin mi?" sorusuna *Evet* deyin veya `dotnet dev-certs https --trust` çalıştırın. |
| **Büyük dosya yüklenirken `413` hatası** | `Import:MaxFileSizeBytes` değerini artırın. IIS üzerinde çalıştırılıyorsa `web.config` içindeki `maxAllowedContentLength` da artırılmalıdır. |
| **Excel'de hata raporunda Türkçe karakterler bozuk** | Rapor UTF-8 BOM ile üretilir; dosyayı çift tıklayarak açın. *Veri > Metinden* ile açıyorsanız kodlamayı *UTF-8* seçin. |
| **İş `Processing`'de takılı kaldı** | Uygulama işlem sırasında kapatılmış olabilir. Uygulama yeniden başlatıldığında bu iş otomatik olarak `Failed` yapılır; dosyayı tekrar yükleyin. |

---

## 21. Git ve branch stratejisi

| Branch | Amaç |
|---|---|
| `master` | Kararlı, yayına hazır sürüm |
| `development` | Aktif geliştirme. Tüm geliştirmeler burada yapılır; kararlı hale gelince `master`'a birleştirilir |

Commit mesajları Türkçe yazılır ve her geliştirme aşaması ayrı bir commit'tir:

```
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

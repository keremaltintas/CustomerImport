# Müşteri Veri Aktarım Sistemi (CustomerImport)

Müşteri verilerini CSV dosyalarıyla alan, her kaydı doğrulayan, hatalı ve mükerrer kayıtları satır numarasıyla
raporlayan ve geçerli kayıtları merkezi müşteri veritabanına aktaran bir **.NET 9 Web API** projesi.

- Dosyalar arka planda, kuyruk üzerinden işlenir. Yükleme isteği `202 Accepted` ile hemen döner.
- Dosya belleğe alınmadan akış halinde okunur ve 5.000'lik partiler halinde `SqlBulkCopy` ile yazılır.
  Ölçüm: **1 milyon satır ≈41 sn**.
- Mükerrer kayıtlar hem dosya içinde hem veritabanında kontrol edilir ve eklenmez.
- JWT ile giriş ve rol bazlı yetki (Admin / User) vardır. Basit bir web arayüzü de içerir.

**Teknolojiler:** .NET 9 · ASP.NET Core Web API · EF Core 9 · SQL Server · SqlBulkCopy · JWT · Swagger ·
Docker · xUnit · Testcontainers

## Teslim edilenler

| # | Teslim kalemi | Nerede? |
|---|---|---|
| 1 | Çalışır durumda backend projesi | `src/` · [Hızlı başlangıç](#hızlı-başlangıç) |
| 2 | Örnek CSV dosyası (en az 10.000 kayıt) | `samples/musteriler-10000.csv` · [Örnek veri](#örnek-veri) |
| 3 | Veritabanı şeması ve migration dosyaları | `src/CustomerImport.Infrastructure/Persistence/Migrations` · [Şema](docs/ARCHITECTURE.md#7-veritabanı-şeması-ve-migrationlar) |
| 4 | API endpoint dokümantasyonu | [docs/API.md](docs/API.md) · Swagger UI (`/swagger`) |
| 5 | Unit ve Integration testleri | `tests/` · [Testler](#testler) |
| 6 | Dockerfile ve Docker Compose | `src/CustomerImport.Api/Dockerfile` · `docker-compose.yml` |
| 7 | Kurulum ve çalıştırma adımları | [Hızlı başlangıç](#hızlı-başlangıç) · ayrıntılar: [docs/KURULUM.md](docs/KURULUM.md) |
| 8 | Mimari ve teknik tercihler | [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) |

## Hızlı başlangıç

### Docker ile (önerilen)

```powershell
docker compose up -d --build
```

Web arayüzü `http://localhost:8080`, Swagger ise `http://localhost:8080/swagger` adresinde açılır.
Veritabanı ilk açılışta migration'larla otomatik oluşturulur.

### Visual Studio ile

1. `CustomerImport.slnx` dosyasını açın (Visual Studio 2022 17.14+, .NET 9 SDK).
2. Başlangıç projesi olarak `CustomerImport.Api`'yi seçip **F5** ile çalıştırın. Varsayılan veritabanı SQL Server LocalDB'dir.
3. `https://localhost:7150` adresinde arayüz, `/swagger` adresinde API dokümanı açılır.

### Deneme kullanıcıları (yalnızca geliştirme ortamı)

| Kullanıcı | Parola | Rol |
|---|---|---|
| `admin` | `Admin123!` | Admin: tüm işlemler ve müşteri verisi |
| `kullanici` | `Kullanici123!` | User: dosya yükleme, takip, hata raporu |

Canlı ortam ayarları, yapılandırma seçenekleri ve sık karşılaşılan sorunlar: [docs/KURULUM.md](docs/KURULUM.md)

## API özeti

`/api/auth/login` dışındaki tüm uç noktalar `Authorization: Bearer {token}` başlığı ister.

| Metot | Uç nokta | Yetki | Açıklama |
|---|---|---|---|
| `POST` | `/api/auth/login` | Herkes | Giriş yap, JWT al |
| `POST` | `/api/imports` | Giriş | CSV yükle ve kuyruğa al (`202`) |
| `GET` | `/api/imports` | Giriş | Yükleme geçmişi (sayfalı, filtreli) |
| `GET` | `/api/imports/{id}` | Giriş | İşlem durumu ve sayaçlar |
| `GET` | `/api/imports/by-transaction/{no}` | Giriş | İşlem numarasıyla sorgulama |
| `GET` | `/api/imports/{id}/summary` | Giriş | Sonuç özeti ve oranlar |
| `GET` | `/api/imports/{id}/errors` | Giriş | Hatalı ve mükerrer kayıtlar (satır no ile) |
| `GET` | `/api/imports/{id}/errors/export` | Giriş | Hata raporunu CSV olarak indir |
| `GET` | `/api/customers` | Admin | Aktarılan müşteriler |

Örnek istek ve yanıtlar ile hata kodları için [docs/API.md](docs/API.md) dosyasına bakın.
Hazır istekler `src/CustomerImport.Api/CustomerImport.Api.http` dosyasındadır.

## CSV formatı

```
Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date
CUST-0001,Ahmet,Yılmaz,10000000146,ahmet.yilmaz@example.com,0532 111 22 33,1985-03-12,2023-06-01 10:15:00
```

Kolon sırası serbesttir. Ayraç (`,` `;` veya sekme) otomatik algılanır. Telefon dışındaki alanlar zorunludur.
T.C. kimlik numarası algoritmayla, e-posta formatıyla, tarihler de mantıksal tutarlılıkla doğrulanır.
Bir satırdaki tüm hatalar birlikte raporlanır. Kuralların tamamı: [docs/CSV-VE-KURALLAR.md](docs/CSV-VE-KURALLAR.md)

## Örnek veri

| Dosya | Kayıt | Amaç |
|---|---|---|
| `samples/musteriler-10000.csv` | 10.000 | Hacim testi. %5'i bilerek hatalı veya mükerrer |
| `samples/ornek-musteriler.csv` | 14 | Her hata senaryosundan bir örnek |
| `samples/ornek-musteriler-2.csv` | 16 | İlk dosyadan sonra yüklendiğinde veritabanı mükerrer kontrolü |

`musteriler-10000.csv` boş bir veritabanına yüklendiğinde beklenen sonuç: **9.502 başarılı**, 419 hatalı
(347 validasyon + 72 format) ve 79 mükerrer kayıt, durum `PartiallyCompleted`. Bu değerler integration testinde
birebir doğrulanır.

Daha büyük bir dosya üretmek için (dosya `.gitignore` kapsamındadır):

```powershell
dotnet run --project tools/CustomerImport.SampleGenerator -c Release -- 1000000 musteriler-1m.generated.csv 5
```

## Testler

```powershell
dotnet test tests/CustomerImport.Tests              # unit, gereksinim yok
dotnet test tests/CustomerImport.IntegrationTests   # integration, Docker Desktop gerekir
```

- **Unit testler:** T.C. kimlik algoritması, validasyon kuralları, CSV okuyucu, iş durum geçişleri, JWT/parola
  ve işleme motoru (bellek içi sahte repository'lerle).
- **Integration testler:** API, `WebApplicationFactory` ile gerçek HTTP pipeline'ında çalışır ve Testcontainers'ın
  Docker'da başlattığı **gerçek bir SQL Server**'a bağlanır. Her test kendi veritabanını oluşturup siler.
  Kapsananlar: giriş ve yetkiler, yükleme → arka plan işleme → raporlama akışı, tekrar yüklemede mükerrer kontrolü,
  geçersiz dosyaların reddi ve 10.000 kayıtlık dosyanın aktarımı.
  Docker yoksa: `$env:CUSTOMERIMPORT_TEST_SQL = "Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"`

## Performans

`tools/performans-testi.ps1` 1 milyon satırlık dosyayı üretir, yükler ve süreyi ölçer.

| Ortam | 1 milyon satır | Hız |
|---|---|---|
| Visual Studio (Debug) + LocalDB | 41,2 sn | ≈24.250 kayıt/sn |
| Docker Desktop + SQL Server 2022 | 59,9 sn | ≈16.700 kayıt/sn |

## Proje yapısı

```
src/
  CustomerImport.Domain/          Varlıklar, durum makinesi, T.C. kimlik kuralı (bağımlılıksız)
  CustomerImport.Application/     Use case'ler, arayüzler, validasyon kuralları, işleme motoru
  CustomerImport.Infrastructure/  EF Core, SqlBulkCopy, CSV okuyucu, kuyruk, worker, JWT
  CustomerImport.Api/             Controller'lar, hata yönetimi, Swagger, web arayüzü, Dockerfile
tests/
  CustomerImport.Tests/              Unit testler
  CustomerImport.IntegrationTests/   Integration testler (API + SQL Server)
tools/                            Örnek veri üretici, parola özeti aracı, performans script'i
samples/                          Örnek CSV dosyaları
docs/                             Mimari, API, iş kuralları ve kurulum dokümanları
```

Katmanlar Clean Architecture'a göre ayrılmıştır ve bağımlılıklar içe doğrudur. Tercihlerin gerekçeleri:
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)

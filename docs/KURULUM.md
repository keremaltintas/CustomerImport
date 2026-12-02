# Kurulum, Yapılandırma ve Canlı Ortam

Hızlı başlangıç için [README](../README.md). Bu doküman ayrıntılı adımları, canlı ortam ayarlarını ve sık karşılaşılan sorunları içerir.

## Kurulum ve çalıştırma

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
  Canlı ortam için [Canlı ortam ayarları](#canlı-ortam-ayarları) bölümüne bakın.
- Durdurmak: `docker compose down` · Verilerle birlikte silmek: `docker compose down -v`

---

## Canlı ortam ayarları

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

### Değerleri hazırlayın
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

## Yapılandırma (appsettings.json)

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
| `Security:Users` | Boş (geliştirmede admin, kullanici) | Giriş yapabilecek kullanıcılar (bkz. [Kimlik doğrulama](API.md#kimlik-doğrulama-ve-yetkilendirme)) |

Her ayar ortam değişkeniyle ezilebilir (ör. `Security__Jwt__SigningKey`, `ConnectionStrings__DefaultConnection`).

---

## Sık karşılaşılan sorunlar

| Sorun | Çözüm |
|---|---|
| **Proje Visual Studio'da açılıyor ama çalışmıyor / derlenmiyor** | `global.json` 9.0.x SDK istiyor. *Visual Studio Installer*'dan VS 2022'yi 17.14+ sürümüne güncelleyin ve .NET 9 SDK'nın kurulu olduğundan emin olun (`dotnet --list-sdks`). |
| **"A project with an Output Type of Class Library cannot be started directly"** | Başlangıç projesi yanlış. `CustomerImport.Api`'ye sağ tıklayın → *Set as Startup Project*. |
| **Veritabanına bağlanılamıyor** | LocalDB kurulu mu? Komut satırında `sqllocaldb info` çalıştırın. Değilse *Visual Studio Installer* → *Individual components* → *SQL Server Express LocalDB*. Ya da `appsettings.json`'daki bağlantı cümlesini kendi SQL Server'ınıza göre değiştirin. |
| **Tarayıcıda sertifika uyarısı** | İlk çalıştırmada çıkan "ASP.NET Core SSL sertifikasına güvenilsin mi?" sorusuna *Evet* deyin veya `dotnet dev-certs https --trust` çalıştırın. |
| **Büyük dosya yüklenirken `413` hatası** | `Import:MaxFileSizeBytes` değerini artırın. IIS üzerinde çalıştırılıyorsa `web.config` içindeki `maxAllowedContentLength` da artırılmalıdır. |
| **Excel'de hata raporunda Türkçe karakterler bozuk** | Rapor UTF-8 BOM ile üretilir; dosyayı çift tıklayarak açın. *Veri > Metinden* ile açıyorsanız kodlamayı *UTF-8* seçin. |
| **Uygulama açılmıyor: `OptionsValidationException`** | Güvenlik ayarları eksik veya hatalı. Hata mesajı hangi ayarın düzeltileceğini söyler (bkz. [Canlı ortam ayarları](#canlı-ortam-ayarları)). |
| **`401 Unauthorized`** | Giriş yapılmamış veya token süresi dolmuş. Arayüzde tekrar giriş yapın; Swagger'da yeni token alıp **Authorize**'a yapıştırın. |
| **`403 Forbidden`** | `User` rolü müşteri listesine erişemez; `admin` ile giriş yapın. |
| **Docker'da API açılmıyor** | `docker compose logs api` ile logları inceleyin. SQL Server'ın ilk açılışı 30-60 sn sürebilir. |
| **Performans script'i "running scripts is disabled" hatası veriyor** | Önce `Set-ExecutionPolicy -Scope Process Bypass` çalıştırın. |
| **İş `Processing`'de takılı kaldı** | Uygulama işlem sırasında kapatılmış olabilir. Uygulama yeniden başlatıldığında bu iş otomatik olarak `Failed` yapılır; dosyayı tekrar yükleyin. |

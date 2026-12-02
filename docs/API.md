# API Dokümantasyonu

Kısa özet ve kurulum için [README](../README.md). Uygulama çalışırken aynı bilgiler Swagger UI'da (`/swagger`) etkileşimli olarak da görülebilir.

## API uç noktaları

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

### `POST /api/auth/login` — Giriş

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

### `POST /api/imports` — Dosya yükleme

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

### `GET /api/imports` — Yükleme geçmişi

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

### `GET /api/imports/{id}` — İşlem durumu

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

### `GET /api/imports/by-transaction/{transactionNumber}`
Aynı yanıtı işlem numarasıyla döner: `GET /api/imports/by-transaction/IMP-20261129-124501-3F9A1C2B`

### `GET /api/imports/{id}/summary` — Sonuç özeti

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

### `GET /api/imports/{id}/errors` — Hatalı kayıtlar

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

### `GET /api/imports/{id}/errors/export` — Hata raporu (CSV)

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

### `GET /api/customers` — Aktarılan müşteriler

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

## Hata yanıtları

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

## Kimlik doğrulama ve yetkilendirme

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
> Canlı ortamda kendi anahtarınızı ve kullanıcılarınızı vermeniz gerekir (bkz. [Canlı ortam ayarları](KURULUM.md#canlı-ortam-ayarları)).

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

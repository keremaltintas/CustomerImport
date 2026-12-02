# CSV Formatı ve İş Kuralları

Dosyanın nasıl okunduğu, her satırın hangi kurallarla doğrulandığı, mükerrer kontrolü ve işlem durumları.

## CSV formatı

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

## Validasyon kuralları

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

## Mükerrer kayıt kontrolü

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

## İşlem durumları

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

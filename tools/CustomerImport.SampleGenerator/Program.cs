using System.Diagnostics;
using System.Text;

// Kullanım:
//   dotnet run --project tools/CustomerImport.SampleGenerator -- [satırSayısı] [çıktıDosyası] [hataOranı%]
// Örnek:
//   dotnet run --project tools/CustomerImport.SampleGenerator -- 1000000 musteriler-1m.generated.csv 5
//
// Hata oranı kadar satır bilerek hatalı (geçersiz T.C. kimlik, e-posta, tarih, eksik alan) veya
// mükerrer üretilir; böylece hata ayrıştırma ve raporlama da test edilebilir.

var rowCount = args.Length > 0 ? int.Parse(args[0]) : 1_000_000;
var outputPath = args.Length > 1 ? args[1] : $"musteriler-{rowCount}.generated.csv";
var errorRatePercent = args.Length > 2 ? double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture) : 5;

string[] firstNames = ["Ahmet", "Mehmet", "Ayşe", "Fatma", "Mustafa", "Zeynep", "Emre", "Elif", "Can", "Şule", "Çağrı", "Gökhan", "İrem", "Öykü", "Ümit"];
string[] lastNames = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Aydın", "Öztürk", "Arslan", "Doğan", "Kılıç", "Aslan", "Koç", "Kurt", "Özdemir"];

var random = new Random(20261129);
var stopwatch = Stopwatch.StartNew();
var errorThreshold = errorRatePercent / 100d;
var today = DateTime.Today;

await using var writer = new StreamWriter(outputPath, false, new UTF8Encoding(true), 1 << 20);
await writer.WriteLineAsync("Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date");

for (var i = 1; i <= rowCount; i++)
{
    var customerId = $"CUST-{i:D8}";
    var nationalId = NationalId(i);
    var first = firstNames[random.Next(firstNames.Length)];
    var last = lastNames[random.Next(lastNames.Length)];
    var email = $"musteri{i}@example.com";
    var phone = $"05{random.Next(30, 60)}{random.Next(1_000_000, 9_999_999)}";
    var birth = today.AddDays(-random.Next(18 * 365, 80 * 365));
    var created = today.AddDays(-random.Next(0, 3650)).AddSeconds(random.Next(0, 86_400));

    if (random.NextDouble() < errorThreshold)
    {
        switch (random.Next(6))
        {
            case 0: nationalId = "12345678901"; break;                         // algoritmaya uymayan T.C.
            case 1: email = "gecersiz-eposta"; break;                           // hatalı e-posta
            case 2: first = ""; break;                                          // eksik zorunlu alan
            case 3: customerId = $"CUST-{Math.Max(1, i - 1):D8}"; break;        // dosya içi mükerrer
            case 4: await writer.WriteLineAsync($"{customerId},{first}"); continue; // format hatası
            case 5: birth = today.AddYears(1); break;                          // gelecekte doğum tarihi
        }
    }

    await writer.WriteLineAsync(
        $"{customerId},{first},{last},{nationalId},{email},{phone},{birth:yyyy-MM-dd},{created:yyyy-MM-dd HH:mm:ss}");

    if (i % 100_000 == 0)
        Console.WriteLine($"{i:N0} satır yazıldı...");
}

Console.WriteLine($"Tamamlandı: {outputPath} ({rowCount:N0} satır, {stopwatch.Elapsed.TotalSeconds:N1} sn)");

// İlk 9 hane benzersiz sayıdan türetilir; 10. ve 11. haneler T.C. kimlik algoritmasıyla hesaplanır.
static string NationalId(int seed)
{
    var first9 = (100_000_000 + seed % 900_000_000).ToString();
    var odd = 0;
    var even = 0;
    var sum = 0;
    for (var k = 0; k < 9; k++)
    {
        var digit = first9[k] - '0';
        sum += digit;
        if (k % 2 == 0) odd += digit; else even += digit;
    }

    var tenth = ((odd * 7 - even) % 10 + 10) % 10;
    var eleventh = (sum + tenth) % 10;
    return $"{first9}{tenth}{eleventh}";
}

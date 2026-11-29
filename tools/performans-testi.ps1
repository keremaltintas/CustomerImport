<#
.SYNOPSIS
    Büyük bir CSV dosyasıyla uçtan uca performans testi yapar.

.DESCRIPTION
    1. Belirtilen satır sayısında test CSV'si üretir (zaten varsa tekrar üretmez).
    2. API'ye giriş yapıp dosyayı yükler.
    3. İşlem bitene kadar ilerlemeyi ekrana yazar.
    4. Yükleme süresi, işleme süresi, saniyedeki kayıt sayısı ve sonuç sayaçlarını raporlar.

    Çalıştırmadan önce API'yi başlatın (Visual Studio'da F5 veya docker compose up).

.EXAMPLE
    .\tools\performans-testi.ps1
    .\tools\performans-testi.ps1 -Rows 100000
    .\tools\performans-testi.ps1 -BaseUrl http://localhost:8080      # Docker
#>
param(
    [string]$BaseUrl = "https://localhost:7150",
    [int]$Rows = 1000000,
    [double]$ErrorRate = 5,
    [string]$UserName = "admin",
    [string]$Password = "Admin123!"
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$root = Split-Path -Parent $PSScriptRoot
$file = Join-Path $root "musteriler-$Rows.generated.csv"

Write-Host "== Müşteri Veri Aktarımı - Performans Testi ==" -ForegroundColor Cyan
Write-Host "API: $BaseUrl   Satır: $('{0:N0}' -f $Rows)   Hata oranı: %$ErrorRate"
Write-Host ""

# 1) Test dosyası
if (-not (Test-Path $file)) {
    Write-Host "[1/4] Test dosyası üretiliyor: $file"
    $rate = ([string]$ErrorRate).Replace(",", ".")
    dotnet run --project (Join-Path $root "tools/CustomerImport.SampleGenerator") -c Release -- $Rows $file $rate
    if ($LASTEXITCODE -ne 0) { throw "Test dosyası üretilemedi." }
} else {
    Write-Host "[1/4] Mevcut test dosyası kullanılıyor: $file"
}
$sizeMb = [math]::Round((Get-Item $file).Length / 1MB, 1)

# 2) Giriş
Write-Host "[2/4] Giriş yapılıyor ($UserName)"
$loginBody = @{ userName = $UserName; password = $Password } | ConvertTo-Json
$login = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/login" -ContentType "application/json" -Body $loginBody
$headers = @{ Authorization = "Bearer $($login.accessToken)" }

# 3) Yükleme (PowerShell 5.1 ile uyumlu olması için Windows'taki curl.exe kullanılır)
Write-Host "[3/4] Dosya yükleniyor ($sizeMb MB)"
$uploadWatch = [Diagnostics.Stopwatch]::StartNew()
$uploadJson = & curl.exe -s -k -X POST "$BaseUrl/api/imports" `
    -H "Authorization: Bearer $($login.accessToken)" `
    -F "file=@$file;type=text/csv"
$uploadWatch.Stop()
if ($LASTEXITCODE -ne 0) { throw "Yükleme başarısız (curl çıkış kodu $LASTEXITCODE)." }
$upload = $uploadJson | ConvertFrom-Json
if (-not $upload.importJobId) { throw "Yükleme başarısız: $uploadJson" }
Write-Host "      İşlem no: $($upload.transactionNumber)  (yükleme: $([math]::Round($uploadWatch.Elapsed.TotalSeconds, 1)) sn)"

# 4) İşlemin bitmesini bekle
Write-Host "[4/4] İşleniyor..."
do {
    Start-Sleep -Seconds 2
    $job = Invoke-RestMethod -Uri "$BaseUrl/api/imports/$($upload.importJobId)" -Headers $headers
    $percent = if ($job.totalRecords -gt 0) { [math]::Min(100, [math]::Round($job.processedRecords * 100 / [math]::Max($job.totalRecords, 1))) } else { 0 }
    Write-Progress -Activity "Aktarım: $($job.status)" -Status ("Okunan {0:N0} · Başarılı {1:N0} · Hatalı {2:N0} · Mükerrer {3:N0}" -f `
        $job.totalRecords, $job.successfulRecords, $job.failedRecords, $job.duplicateRecords) -PercentComplete $percent
} while ($job.status -eq "Pending" -or $job.status -eq "Processing")
Write-Progress -Activity "Aktarım" -Completed

$summary = Invoke-RestMethod -Uri "$BaseUrl/api/imports/$($upload.importJobId)/summary" -Headers $headers

Write-Host ""
Write-Host "== Sonuç ==" -ForegroundColor Cyan
[pscustomobject]@{
    "Dosya"                 = Split-Path -Leaf $file
    "Boyut (MB)"            = $sizeMb
    "Durum"                 = $summary.status
    "Toplam kayıt"          = '{0:N0}' -f $summary.totalRecords
    "Başarılı"              = '{0:N0}' -f $summary.successfulRecords
    "Hatalı"                = '{0:N0}' -f $summary.failedRecords
    "Mükerrer"              = '{0:N0}' -f $summary.duplicateRecords
    "Yükleme süresi (sn)"   = [math]::Round($uploadWatch.Elapsed.TotalSeconds, 1)
    "İşleme süresi (sn)"    = $summary.durationSeconds
    "Hız (kayıt/sn)"        = '{0:N0}' -f $summary.recordsPerSecond
} | Format-List

Write-Host "Not: Aynı dosyayı ikinci kez yüklerseniz tüm kayıtlar mükerrer sayılır." -ForegroundColor DarkGray
Write-Host "     Temiz ölçüm için veritabanını sıfırlayın veya farklı satır sayısı kullanın." -ForegroundColor DarkGray

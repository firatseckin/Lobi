# Lobi kurulum dosyasını üretir: uygulamayı yayınlar (self-contained, win-x64) ve Inno Setup ile derler.
# Kullanım (proje klasöründe):  powershell -ExecutionPolicy Bypass -File kurulum\derle.ps1
$ErrorActionPreference = "Stop"
$kurulum = $PSScriptRoot
$kok = Split-Path $kurulum -Parent
$yayin = Join-Path $kurulum "yayin"

Write-Host "1/3 Uygulama yayınlanıyor..." -ForegroundColor Cyan
if (Test-Path $yayin) { Remove-Item $yayin -Recurse -Force }
dotnet publish (Join-Path $kok "src\Lobi.UI\Lobi.UI.csproj") -c Release -r win-x64 --self-contained true `
    -p:DebugType=none -p:SatelliteResourceLanguages=tr -o $yayin
if ($LASTEXITCODE -ne 0) { throw "dotnet publish başarısız oldu." }

# Geliştirme sırasında oluşmuş veritabanı varsa kuruluma girmesin; uygulama ilk açılışta kendisi oluşturur.
Get-ChildItem $yayin -Filter "*.db*" | Remove-Item -Force

Write-Host "2/3 Inno Setup derleyicisi aranıyor..." -ForegroundColor Cyan
$iscc = @(
    (Get-ChildItem "$env:USERPROFILE\.nuget\packages\tools.innosetup" -Recurse -Filter ISCC.exe -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName),
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup bulunamadı. Inno Setup 6'yı kurun ya da 'Tools.InnoSetup' NuGet paketini geri yükleyin." }

Write-Host "3/3 Kurulum derleniyor ($iscc)..." -ForegroundColor Cyan
& $iscc (Join-Path $kurulum "Lobi.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup derlemesi başarısız oldu." }

$cikti = Get-ChildItem (Join-Path $kurulum "cikti") -Filter "*.exe" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Write-Host ("Hazır: {0} ({1:N1} MB)" -f $cikti.FullName, ($cikti.Length / 1MB)) -ForegroundColor Green

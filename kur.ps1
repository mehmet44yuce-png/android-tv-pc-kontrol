# Android TV'yi PC'den yonetme — kurulum
# Sag tik > "PowerShell ile calistir".
# 1) scrcpy yoksa winget ile kurar
# 2) TV'nin IP adresini sorar, tv.txt'ye yazar
# 3) TV'ye baglanmayi dener (TV ekraninda "izin ver" sorusu cikar)
# 4) Masaustune "TV'yi Ac" kisayolu koyar

$ErrorActionPreference = 'Stop'
$klasor = Split-Path -Parent $MyInvocation.MyCommand.Path

function Scrcpy-Klasoru {
    $paketler = Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages'
    if (-not (Test-Path $paketler)) { return $null }
    $bulunan = Get-ChildItem $paketler -Directory -Filter 'Genymobile.scrcpy*' -ErrorAction SilentlyContinue |
        ForEach-Object { Get-ChildItem $_.FullName -Directory } |
        Where-Object { Test-Path (Join-Path $_.FullName 'scrcpy.exe') } |
        Sort-Object Name -Descending | Select-Object -First 1
    if ($bulunan) { return $bulunan.FullName }
    return $null
}

Write-Host "`n== 1/4 scrcpy ==" -ForegroundColor Cyan
$scr = Scrcpy-Klasoru
if (-not $scr -and (Test-Path (Join-Path $klasor 'scrcpy\scrcpy.exe'))) { $scr = Join-Path $klasor 'scrcpy' }
if (-not $scr) {
    Write-Host "scrcpy kuruluyor (winget)..."
    winget install --id Genymobile.scrcpy -e --silent --accept-source-agreements --accept-package-agreements
    $scr = Scrcpy-Klasoru
    if (-not $scr) { throw "scrcpy kurulamadi. https://github.com/Genymobile/scrcpy adresinden indirip bu klasorde 'scrcpy' alt klasorune acabilirsiniz." }
}
Write-Host "scrcpy: $scr"

Write-Host "`n== 2/4 TV adresi ==" -ForegroundColor Cyan
Write-Host "TV'de: Ayarlar > Cihaz Tercihleri > Hakkinda > 'Yapi' satirina 7 kez basin (gelistirici modu)."
Write-Host "Sonra: Ayarlar > Cihaz Tercihleri > Gelistirici secenekleri > 'USB hata ayiklama' ve 'Ag uzerinden hata ayiklama' acik."
Write-Host "TV'nin IP adresi: Ayarlar > Ag ve Internet > bagli oldugunuz ag."
$tvDosya = Join-Path $klasor 'tv.txt'
$eski = if (Test-Path $tvDosya) { (Get-Content $tvDosya -TotalCount 1).Trim() } else { '' }
$ip = Read-Host "TV'nin IP adresi$(if ($eski) { " [$eski]" })"
if (-not $ip) { $ip = $eski }
if (-not $ip) { throw "IP adresi girilmedi." }
Set-Content -Path $tvDosya -Value $ip -Encoding ASCII
$hedef = if ($ip -match ':') { $ip } else { "${ip}:5555" }

Write-Host "`n== 3/4 TV'ye baglanma ==" -ForegroundColor Cyan
Write-Host "TV ekraninda 'USB hata ayiklamaya izin verilsin mi?' sorusu cikarsa 'Her zaman izin ver' isaretleyip Tamam deyin."
& (Join-Path $scr 'adb.exe') connect $hedef
Start-Sleep 3
& (Join-Path $scr 'adb.exe') devices

Write-Host "`n== 4/4 Masaustu kisayolu ==" -ForegroundColor Cyan
$masaustu = [Environment]::GetFolderPath('Desktop')
$ws = New-Object -ComObject WScript.Shell
$k = $ws.CreateShortcut((Join-Path $masaustu "TV'yi Ac.lnk"))
$k.TargetPath = Join-Path $env:WINDIR 'System32\wscript.exe'
$k.Arguments = '//B //Nologo "' + (Join-Path $klasor 'TVyiAc.vbs') + '"'
$k.WorkingDirectory = $klasor
$k.IconLocation = (Join-Path $scr 'scrcpy.exe') + ',0'
$k.Description = "Android TV ekranini bu bilgisayarda acar"
$k.Save()
Write-Host "Masaustune 'TV'yi Ac' kisayolu kondu. Cift tiklayin."
Write-Host "Fareyi TV'den bilgisayara geri almak icin: sol Alt tusuna bir kez basin.`n"
Read-Host "Kapatmak icin Enter"

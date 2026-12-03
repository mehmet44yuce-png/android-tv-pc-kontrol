# Android Ekran — Windows için tek satır kurulum.
# Kullanım (Win+R'ye yapıştırıp Enter):
#   powershell -ExecutionPolicy Bypass -c "irm https://github.com/mehmet44yuce-png/android-tv-tablet-telefon-pc-kontrol/releases/latest/download/kur.ps1 | iex"
# Programı tarayıcı kullanmadan indirir (Windows Akıllı Uygulama Denetimi'nin "internetten gelen dosya"
# engeline takılmaz), %LOCALAPPDATA%\AndroidEkran klasörüne koyar ve cihaz ekleme ekranını açar.
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$klasor = Join-Path $env:LOCALAPPDATA 'AndroidEkran'
New-Item -ItemType Directory -Force $klasor | Out-Null
$exe = Join-Path $klasor 'TVyiAc.exe'
Get-Process TVyiAc -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
Write-Host 'Android Ekran indiriliyor...'
Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/mehmet44yuce-png/android-tv-tablet-telefon-pc-kontrol/releases/latest/download/TVyiAc.exe' -OutFile $exe
Unblock-File $exe
Write-Host "Kuruldu: $exe"
Start-Process $exe -ArgumentList '--kur'

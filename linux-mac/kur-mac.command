#!/usr/bin/env bash
# Android Ekran — macOS kurulumu (Android TV, tablet ve telefonu PC'den yönetme)
# Çalıştırma: Terminal'de  bash kur-mac.command      (her çalıştırmada bir cihaz ekler)
#  1) Homebrew ile scrcpy ve adb kurar
#  2) Ağı tarar, bulunan TV / tablet / telefonları listeler (eşleştirme kodu ve elle adres de var)
#  3) Seçilen cihaza bağlanır (cihaz ekranında izin sorusu çıkar), ad sorar
#  4) ~/Applications içine ve masaüstüne "<ad> - Aç" uygulaması koyar
set -euo pipefail
BURASI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export PATH="/opt/homebrew/bin:/usr/local/bin:$PATH"

echo "== Android Ekran - macOS kurulumu =="
echo
echo "Cihazda (TV / tablet / telefon) bir kez yapılacaklar:"
echo " 1. Geliştirici modu: Ayarlar > Hakkında (TV'de: Cihaz Tercihleri > Hakkında) > 'Yapı numarası'na 7 kez basın."
echo " 2. Geliştirici seçenekleri içinde açın: 'USB hata ayıklama' ve"
echo "    'Kablosuz hata ayıklama' (TV'lerde: 'Ağ üzerinden hata ayıklama')."
echo " 3. Cihaz bu bilgisayarla aynı ağda olsun."
echo

echo "== 1/3 scrcpy =="
if ! command -v brew >/dev/null 2>&1; then
    echo "Homebrew gerekli. Kurmak için Terminal'e şunu yapıştırın, sonra bu betiği yeniden çalıştırın:"
    echo '  /bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)"'
    exit 1
fi
command -v scrcpy >/dev/null 2>&1 || brew install scrcpy
command -v adb >/dev/null 2>&1 || brew install --cask android-platform-tools
scrcpy --version | head -n1
ADB=adb

# shellcheck source=ortak.sh
source "$BURASI/ortak.sh"

echo
echo "== 2/3 Cihaz =="
set +e
cihaz_ekle || exit 0
set -e

echo
echo "== 3/3 Uygulama =="
mkdir -p "$HOME/.local/bin" "$HOME/Applications"
install -m 755 "$BURASI/tv-ac" "$HOME/.local/bin/tv-ac"
UYGULAMA="$HOME/Applications/$SECILEN_AD - Aç.app"
rm -rf "$UYGULAMA"
AD_AS="$(printf '%s' "$SECILEN_AD" | sed 's/\\/\\\\/g; s/"/\\"/g')"
osacompile -o "$UYGULAMA" -e "do shell script quoted form of (POSIX path of (path to home folder) & \".local/bin/tv-ac\") & \" \" & quoted form of \"$AD_AS\" & \" >/dev/null 2>&1 &\""
ln -sf "$UYGULAMA" "$HOME/Desktop/$SECILEN_AD - Aç"
echo "Hazır. Masaüstünde ve ~/Applications içinde '$SECILEN_AD - Aç' var."
echo "Fareyi cihazdan bilgisayara geri almak için: sol Option ya da Cmd tuşuna bir kez basın."
echo "Başka cihaz eklemek için bu betiği yeniden çalıştırın."

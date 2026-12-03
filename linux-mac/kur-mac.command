#!/usr/bin/env bash
# Android TV'yi PC'den yönetme — macOS kurulumu
# Çalıştırma: Terminal'de  bash kur-mac.command
#  1) Homebrew ile scrcpy ve adb kurar
#  2) TV'nin IP adresini sorar, ~/.config/tv-ac/tv.txt'ye yazar
#  3) TV'ye bağlanmayı dener (TV ekranında izin sorusu çıkar)
#  4) Uygulamalar klasörüne ve masaüstüne "TV'yi Aç" uygulaması koyar
set -euo pipefail
BURASI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export PATH="/opt/homebrew/bin:/usr/local/bin:$PATH"

echo "== 1/4 scrcpy =="
if ! command -v brew >/dev/null 2>&1; then
    echo "Homebrew gerekli. Kurmak için Terminal'e şunu yapıştırın, sonra bu betiği yeniden çalıştırın:"
    echo '  /bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)"'
    exit 1
fi
command -v scrcpy >/dev/null 2>&1 || brew install scrcpy
command -v adb >/dev/null 2>&1 || brew install --cask android-platform-tools
scrcpy --version | head -n1

echo
echo "== 2/4 TV adresi =="
echo "TV'de: Ayarlar > Cihaz Tercihleri > Hakkında > 'Yapı' satırına 7 kez basın."
echo "Sonra: Geliştirici seçenekleri > 'USB hata ayıklama' ve 'Ağ üzerinden hata ayıklama' açık."
AYAR_KLASORU="$HOME/.config/tv-ac"
mkdir -p "$AYAR_KLASORU"
ESKI="$(head -n1 "$AYAR_KLASORU/tv.txt" 2>/dev/null || true)"
read -r -p "TV'nin IP adresi${ESKI:+ [$ESKI]}: " IP
IP="${IP:-$ESKI}"
[ -n "$IP" ] || { echo "IP adresi girilmedi."; exit 1; }
echo "$IP" > "$AYAR_KLASORU/tv.txt"
case "$IP" in *:*) HEDEF="$IP" ;; *) HEDEF="$IP:5555" ;; esac

echo
echo "== 3/4 TV'ye bağlanma =="
echo "TV ekranında 'USB hata ayıklamaya izin verilsin mi?' çıkarsa 'Her zaman izin ver' + Tamam."
adb connect "$HEDEF" || true
sleep 3
adb devices

echo
echo "== 4/4 Uygulama =="
mkdir -p "$HOME/.local/bin" "$HOME/Applications"
install -m 755 "$BURASI/tv-ac" "$HOME/.local/bin/tv-ac"
UYGULAMA="$HOME/Applications/TV'yi Aç.app"
rm -rf "$UYGULAMA"
osacompile -o "$UYGULAMA" -e "do shell script quoted form of (POSIX path of (path to home folder) & \".local/bin/tv-ac\") & \" >/dev/null 2>&1 &\""
ln -sf "$UYGULAMA" "$HOME/Desktop/TV'yi Aç"
echo "Hazır. Masaüstünde ve ~/Applications içinde 'TV'yi Aç' var."
echo "Fareyi TV'den bilgisayara geri almak için: sol Option ya da Cmd tuşuna bir kez basın."

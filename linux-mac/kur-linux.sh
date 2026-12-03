#!/usr/bin/env bash
# Android Ekran — Linux kurulumu (Android TV, tablet ve telefonu PC'den yönetme)
# Çalıştırma:  bash kur-linux.sh      (her çalıştırmada bir cihaz ekler)
#  1) scrcpy ve adb yoksa paket yöneticisiyle kurar (apt / dnf / pacman / zypper / snap)
#  2) Ağı tarar, bulunan TV / tablet / telefonları listeler (eşleştirme kodu ve elle adres de var)
#  3) Seçilen cihaza bağlanır (cihaz ekranında izin sorusu çıkar), ad sorar
#  4) Uygulama menüsüne ve masaüstüne "<ad> - Aç" koyar
set -euo pipefail
BURASI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

echo "== Android Ekran - Linux kurulumu =="
echo
echo "Cihazda (TV / tablet / telefon) bir kez yapılacaklar:"
echo " 1. Geliştirici modu: Ayarlar > Hakkında (TV'de: Cihaz Tercihleri > Hakkında) > 'Yapı numarası'na 7 kez basın."
echo " 2. Geliştirici seçenekleri içinde açın: 'USB hata ayıklama' ve"
echo "    'Kablosuz hata ayıklama' (TV'lerde: 'Ağ üzerinden hata ayıklama')."
echo " 3. Cihaz bu bilgisayarla aynı ağda olsun."
echo

echo "== 1/3 scrcpy =="
if ! command -v scrcpy >/dev/null 2>&1 || ! command -v adb >/dev/null 2>&1; then
    if command -v apt-get >/dev/null 2>&1; then sudo apt-get update && sudo apt-get install -y scrcpy adb
    elif command -v dnf >/dev/null 2>&1; then sudo dnf install -y scrcpy android-tools || { sudo dnf copr enable -y zeno/scrcpy && sudo dnf install -y scrcpy android-tools; }
    elif command -v pacman >/dev/null 2>&1; then sudo pacman -S --needed --noconfirm scrcpy android-tools
    elif command -v zypper >/dev/null 2>&1; then sudo zypper install -y scrcpy android-tools
    elif command -v snap >/dev/null 2>&1; then sudo snap install scrcpy
    else echo "Paket yöneticisi bulunamadı. scrcpy'yi elle kurun: https://github.com/Genymobile/scrcpy"; exit 1
    fi
fi
scrcpy --version | head -n1
ADB=adb; command -v adb >/dev/null 2>&1 || ADB=scrcpy.adb

# shellcheck source=ortak.sh
source "$BURASI/ortak.sh"

echo
echo "== 2/3 Cihaz =="
set +e
cihaz_ekle || exit 0
set -e

echo
echo "== 3/3 Kısayollar =="
mkdir -p "$HOME/.local/bin" "$HOME/.local/share/applications"
install -m 755 "$BURASI/tv-ac" "$HOME/.local/bin/tv-ac"
DOSYA_ADI="android-ekran-$(printf '%s' "$SECILEN_AD" | tr -c 'A-Za-z0-9' '-' | tr 'A-Z' 'a-z').desktop"
MASAUSTU_DOSYA="$HOME/.local/share/applications/$DOSYA_ADI"
cat >"$MASAUSTU_DOSYA" <<EOF
[Desktop Entry]
Type=Application
Name=$SECILEN_AD - Aç
Comment=Android cihazın ekranını bu bilgisayarda açar
Exec="$HOME/.local/bin/tv-ac" "$SECILEN_AD"
Icon=video-display
Terminal=false
Categories=Utility;
EOF
chmod +x "$MASAUSTU_DOSYA"
MASAUSTU="$(xdg-user-dir DESKTOP 2>/dev/null || echo "$HOME/Desktop")"
if [ -d "$MASAUSTU" ]; then
    cp "$MASAUSTU_DOSYA" "$MASAUSTU/"
    chmod +x "$MASAUSTU/$DOSYA_ADI"
    gio set "$MASAUSTU/$DOSYA_ADI" metadata::trusted true 2>/dev/null || true
fi
echo "Hazır. Uygulama menüsünde ve masaüstünde '$SECILEN_AD - Aç' var."
echo "Fareyi cihazdan bilgisayara geri almak için: sol Alt tuşuna bir kez basın."
echo "Başka cihaz eklemek için bu betiği yeniden çalıştırın."

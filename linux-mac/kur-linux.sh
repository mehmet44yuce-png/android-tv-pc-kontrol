#!/usr/bin/env bash
# Android TV'yi PC'den yönetme — Linux kurulumu
# Çalıştırma:  bash kur-linux.sh
#  1) scrcpy ve adb yoksa paket yöneticisiyle kurar (apt / dnf / pacman / zypper / snap)
#  2) TV'nin IP adresini sorar, ~/.config/tv-ac/tv.txt'ye yazar
#  3) TV'ye bağlanmayı dener (TV ekranında izin sorusu çıkar)
#  4) Uygulama menüsüne ve masaüstüne "TV'yi Aç" koyar
set -euo pipefail
BURASI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

echo "== 1/4 scrcpy =="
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
if ! command -v adb >/dev/null 2>&1 && command -v scrcpy.adb >/dev/null 2>&1; then ADB=scrcpy.adb; else ADB=adb; fi

echo
echo "== 2/4 TV adresi =="
echo "TV'de: Ayarlar > Cihaz Tercihleri > Hakkında > 'Yapı' satırına 7 kez basın."
echo "Sonra: Geliştirici seçenekleri > 'USB hata ayıklama' ve 'Ağ üzerinden hata ayıklama' açık."
AYAR_KLASORU="${XDG_CONFIG_HOME:-$HOME/.config}/tv-ac"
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
"$ADB" connect "$HEDEF" || true
sleep 3
"$ADB" devices

echo
echo "== 4/4 Kısayollar =="
mkdir -p "$HOME/.local/bin" "$HOME/.local/share/applications"
install -m 755 "$BURASI/tv-ac" "$HOME/.local/bin/tv-ac"
MASAUSTU_DOSYA="$HOME/.local/share/applications/tv-ac.desktop"
cat > "$MASAUSTU_DOSYA" <<EOF
[Desktop Entry]
Type=Application
Name=TV'yi Aç
Comment=Android TV ekranını bu bilgisayarda açar
Exec=$HOME/.local/bin/tv-ac
Icon=video-display
Terminal=false
Categories=Utility;
EOF
chmod +x "$MASAUSTU_DOSYA"
MASAUSTU="$(xdg-user-dir DESKTOP 2>/dev/null || echo "$HOME/Desktop")"
if [ -d "$MASAUSTU" ]; then
    cp "$MASAUSTU_DOSYA" "$MASAUSTU/"
    chmod +x "$MASAUSTU/tv-ac.desktop"
    gio set "$MASAUSTU/tv-ac.desktop" metadata::trusted true 2>/dev/null || true
fi
echo "Hazır. Uygulama menüsünde ve masaüstünde 'TV'yi Aç' var."
echo "Fareyi TV'den bilgisayara geri almak için: sol Alt tuşuna bir kez basın."

# Linux ve macOS kurulumlarının ortak kısmı: ağ taraması, eşleştirme, bağlanma, cihaz kaydı.
# kur-linux.sh / kur-mac.command tarafından "source" edilir; tek başına çalıştırılmaz.

AYAR_KLASORU="${XDG_CONFIG_HOME:-$HOME/.config}/tv-ac"
CIHAZ_DOSYASI="$AYAR_KLASORU/cihazlar.txt"
mkdir -p "$AYAR_KLASORU"

# Bilgisayarın bağlı olduğu gerçek ağların ilk üç hanesi (ör. 192.168.1), sanal ağlar hariç.
ag_onekleri() {
    if command -v ip >/dev/null 2>&1; then
        ip -4 -o addr show scope global 2>/dev/null \
            | awk '$2 !~ /^(docker|br-|virbr|veth|tailscale|wg|zt|tun|tap|lxc|vmnet|vboxnet)/ {print $4}'
    else
        ifconfig 2>/dev/null | awk '/^[a-z]/ {i=$1} /inet / && $2 != "127.0.0.1" && i !~ /^(utun|bridge|vmnet|vboxnet|awdl|llw)/ {print $2}'
    fi | cut -d/ -f1 | grep -vE '^169\.254\.' | awk -F. '{print $1"."$2"."$3}' | sort -u
}

# 5555 kapısı açık adresleri bulur (aynı anda dener, ~2 sn).
kapi_tara() {
    local onek i gecici
    gecici="$(mktemp)"
    for onek in $(ag_onekleri); do
        for i in $(seq 1 254); do
            ( exec 3<>"/dev/tcp/$onek.$i/5555" ) 2>/dev/null && echo "$onek.$i:5555" >>"$gecici" &
        done
    done
    sleep 2
    jobs -p | xargs kill 2>/dev/null || true
    wait 2>/dev/null || true
    sort -u "$gecici"
    rm -f "$gecici"
}

# Cihazı tanır: "durum<TAB>tür<TAB>marka model<TAB>seri". durum: device | unauthorized | yok
tani() {
    local adres="$1" satir bilgi
    "$ADB" connect "$adres" >/dev/null 2>&1 || true
    satir="$("$ADB" devices 2>/dev/null | awk -v a="$adres" '$1 == a {print $2}')"
    case "$satir" in
        device)
            bilgi="$("$ADB" -s "$adres" shell 'getprop ro.product.manufacturer; getprop ro.product.model; getprop ro.build.characteristics; getprop ro.serialno' 2>/dev/null | tr -d '\r')"
            local marka model ozellik seri tur
            marka="$(echo "$bilgi" | sed -n 1p)"; model="$(echo "$bilgi" | sed -n 2p)"
            ozellik="$(echo "$bilgi" | sed -n 3p)"; seri="$(echo "$bilgi" | sed -n 4p)"
            case "$ozellik" in *tv*) tur="TV" ;; *tablet*) tur="Tablet" ;; *) tur="Telefon" ;; esac
            case "$(echo "$model" | tr 'A-Z' 'a-z')" in *"$(echo "$marka" | tr 'A-Z' 'a-z')"*) ;; *) model="$marka $model" ;; esac
            printf 'device\t%s\t%s\t%s\n' "$tur" "$model" "$seri" ;;
        unauthorized) printf 'unauthorized\tCihaz\tAndroid cihaz - cihazda izin bekliyor\t\n' ;;
        *) "$ADB" disconnect "$adres" >/dev/null 2>&1 || true; printf 'yok\t\t\t\n' ;;
    esac
}

cihazlari_bul() {
    { kapi_tara
      "$ADB" mdns services 2>/dev/null | grep -oE '_adb-tls-connect\._tcp\.?[[:space:]]+[0-9.]+:[0-9]+' | awk '{print $2}'
    } | awk -F: '!gordum[$1]++'
}

eslestir() {
    echo
    echo "Telefon / tablette: Geliştirici seçenekleri > Kablosuz hata ayıklama > 'Cihazı eşleme koduyla eşle'."
    read -r -p "Orada görünen IP adresi ve bağlantı noktası (ör. 192.168.1.50:37215): " E_ADRES
    read -r -p "6 haneli eşleme kodu: " E_KOD
    if "$ADB" pair "$E_ADRES" "$E_KOD" | grep -q "Successfully paired"; then
        echo "Eşleştirildi."; sleep 2
    else
        echo "Eşleştirilemedi. Kod ve adres cihazda göründüğü gibi mi? Kod birkaç dakika geçerlidir."
    fi
}

cihaz_kaydet() {   # ad adres seri
    local gecici; gecici="$(mktemp)"
    [ -f "$CIHAZ_DOSYASI" ] && awk -F'\t' -v a="$1" -v s="$3" 'tolower($1) != tolower(a) && (s == "" || $3 != s)' "$CIHAZ_DOSYASI" >"$gecici"
    printf '%s\t%s\t%s\n' "$1" "$2" "$3" >>"$gecici"
    mv -f "$gecici" "$CIHAZ_DOSYASI"
}

# Etkileşimli kurulum: tarar, listeler, seçtirir, bağlanır, ad sorar, kaydeder. Sonuç: SECILEN_AD
cihaz_ekle() {
    while true; do
        echo
        echo "Ağ taranıyor..."
        ADRESLER=(); ADLAR=(); TURLER=(); SERILER=()
        while IFS= read -r a; do
            [ -n "$a" ] || continue
            IFS=$'\t' read -r d t ad s <<<"$(tani "$a")"
            [ "$d" = "yok" ] && continue
            ADRESLER+=("$a"); ADLAR+=("$ad"); TURLER+=("$t"); SERILER+=("$s")
        done < <(cihazlari_bul)
        echo
        if [ "${#ADRESLER[@]}" -eq 0 ]; then
            echo "Ağda cihaz bulunamadı."
        else
            echo "Bulunan cihazlar:"
            for i in "${!ADRESLER[@]}"; do echo "  $((i + 1))) ${TURLER[$i]} - ${ADLAR[$i]}   (${ADRESLER[$i]})"; done
        fi
        echo "  t) yeniden tara    e) telefon/tablet: eşleştirme kodu ile eşleştir    m) adresi elle yaz    q) çık"
        read -r -p "Seçiminiz: " S
        case "$S" in
            t) continue ;;
            e) eslestir; continue ;;
            q) return 1 ;;
            m) read -r -p "Cihazın IP adresi (ör. 192.168.1.50 ya da 192.168.1.50:37215): " HEDEF
               case "$HEDEF" in *:*) ;; *) HEDEF="$HEDEF:5555" ;; esac ;;
            *) if [[ "$S" =~ ^[0-9]+$ ]] && [ "$S" -ge 1 ] && [ "$S" -le "${#ADRESLER[@]}" ]; then
                   HEDEF="${ADRESLER[$((S - 1))]}"
               else echo "Geçersiz seçim."; continue; fi ;;
        esac
        echo "Bağlanılıyor... Cihaz ekranında 'USB hata ayıklamaya izin verilsin mi?' çıkarsa 'Her zaman izin ver' + Tamam."
        for _ in $(seq 1 45); do
            IFS=$'\t' read -r d t ad s <<<"$(tani "$HEDEF")"
            [ "$d" = "device" ] && break
            sleep 2
        done
        if [ "$d" != "device" ]; then echo "Bağlanılamadı. Ayarları kontrol edip yeniden deneyin."; continue; fi
        ONERI="$t"; n=2
        while [ -f "$CIHAZ_DOSYASI" ] && awk -F'\t' -v a="$ONERI" -v s="$s" 'tolower($1) == tolower(a) && $3 != s {b=1} END {exit !b}' "$CIHAZ_DOSYASI"; do
            ONERI="$t $n"; n=$((n + 1))
        done
        echo "Bağlandı: $ad"
        read -r -p "Bu cihazın adı ne olsun? [$ONERI]: " AD
        AD="${AD:-$ONERI}"; AD="${AD//$'\t'/ }"
        cihaz_kaydet "$AD" "$HEDEF" "$s"
        SECILEN_AD="$AD"
        return 0
    done
}

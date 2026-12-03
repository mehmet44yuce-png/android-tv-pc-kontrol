# Android TV'yi PC'den yönetme

Android TV'nin ekranını bilgisayarda bir pencerede açar. Bilgisayarın faresi ve klavyesiyle TV'yi kullanırsınız; TV'de gerçek bir fare oku görünür. Masaüstüne tek tıklık bir **"TV'yi Aç"** simgesi koyar.

**Windows, Linux ve macOS** için. Arkada açık kaynak [scrcpy](https://github.com/Genymobile/scrcpy) çalışır; bu depo onu kolay kurulan, TV için ayarlanmış bir uygulamaya çevirir.

## TV'de bir kez yapılacaklar

1. **Ayarlar > Cihaz Tercihleri > Hakkında > Yapı** satırına 7 kez basın (geliştirici modu açılır).
2. **Ayarlar > Cihaz Tercihleri > Geliştirici seçenekleri** içinde **USB hata ayıklama** ve **Ağ üzerinden hata ayıklama**yı açın.
3. TV'nin IP adresini not edin: **Ayarlar > Ağ ve İnternet >** bağlı olduğunuz ağ.

İlk bağlanmada TV ekranında **"USB hata ayıklamaya izin verilsin mi?"** çıkar: **Her zaman izin ver**'i işaretleyip **Tamam** deyin.

## Windows

1. [Releases](../../releases/latest) sayfasından **TVyiAc.exe**'yi indirin, istediğiniz bir klasöre koyun.
2. Çift tıklayın. İlk açılışta:
   - scrcpy yoksa sizden izin alıp kurar (winget ile, 1-2 dakika),
   - TV'nin IP adresini sorar ve bağlanır,
   - masaüstüne ve Başlat menüsüne **"TV'yi Aç"** koyar.
3. Sonraki açılışlarda doğrudan TV ekranı gelir.

- Pencereyi **aşağı indirince saatin yanına (sistem tepsisine) iner**; simgeye tıklayınca geri gelir. Sağ tık menüsünde **TV'yi kapat** var.
- TV adresini değiştirmek için: Başlat menüsünde **"TV'yi Aç - Ayarlar"**.
- Hiçbir siyah komut penceresi açılmaz.
- İmzasız olduğu için Windows ilk açılışta "Windows kişisel bilgisayarınızı korudu" diyebilir: **Ek bilgi > Yine de çalıştır**.

Kendiniz derlemek isterseniz: `windows\derle.ps1` (ek kurulum gerekmez, Windows'un kendi C# derleyicisini kullanır).

## Linux

[Releases](../../releases/latest) sayfasından **TVyiAc-linux.zip**'i indirip açın, klasörde bir terminal açıp:

```bash
bash kur-linux.sh
```

scrcpy ve adb'yi paket yöneticinizle kurar (apt, dnf, pacman, zypper ya da snap), TV adresini sorar, uygulama menüsüne ve masaüstüne **"TV'yi Aç"** koyar.
Not: Eski dağıtımların scrcpy paketi (2.4'ten eski) TV'de fare okunu desteklemez; o durumda fare yine çalışır, yalnız TV'de ok görünmez.

## macOS

[Homebrew](https://brew.sh) gerekir. [Releases](../../releases/latest) sayfasından **TVyiAc-mac.zip**'i indirip açın, Terminal'de o klasöre geçip:

```bash
bash kur-mac.command
```

scrcpy ve adb'yi kurar, TV adresini sorar, **~/Applications** içine ve masaüstüne **"TV'yi Aç"** uygulamasını koyar.

## Kullanım

- Pencerenin içine tıklayınca fare TV'ye geçer, TV'de ok görünür.
- **Fareyi bilgisayara geri almak için sol Alt tuşuna** (Mac'te sol Option ya da Cmd) **bir kez basın.**
- TV'nin sesi TV'den çalmaya devam eder.

## Ayarlar

Görüntü TV'nin işlemcisi yetişsin diye küçük ve hafif tutulur: 1024 piksel, 3 Mbit/sn, 30 kare/sn. Değiştirmek için Windows'ta `windows/TVyiAc.cs` içindeki `Ayarlar` satırını, Linux/Mac'te `linux-mac/tv-ac` içindeki `ARG` satırlarını düzenleyin.

## Sorun giderme

- **Gecikme çok:** TV aynı anda ağır video oynatıyorsa işlemcisi yetişemez; `--max-size=800 --video-bit-rate=2M` deneyin.
- **Bağlanamıyor:** TV açık ve aynı ağda mı? TV'nin IP adresi değişmiş olabilir; modemden TV'ye sabit IP vermek en kalıcı çözümdür.

## Lisans

MIT. scrcpy, Genymobile'ın Apache 2.0 lisanslı projesidir; bu depo onu içermez, kurulumda indirir.

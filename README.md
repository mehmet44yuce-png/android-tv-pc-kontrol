# Android TV'yi PC'den yönetme

Android TV'nin ekranını Windows bilgisayarda bir pencerede açar. Bilgisayarın faresi ve klavyesiyle TV'yi kullanırsınız; TV'de gerçek bir fare oku görünür. Masaüstüne tek tıklık bir **"TV'yi Aç"** simgesi koyar, siyah komut penceresi açmaz.

Arkada açık kaynak [scrcpy](https://github.com/Genymobile/scrcpy) çalışır; bu depo onu kolay kurulan, TV için ayarlanmış bir kısayola çevirir.

## Gerekenler

- Windows 10/11 (winget ile)
- Aynı ağda bir Android TV (Android 9 ve üstü; TV'de fare oku için Android 14 ile denendi)

## Kurulum

1. Bu depoyu indirin (yeşil **Code > Download ZIP**) ve bir klasöre açın.
2. TV'de geliştirici modunu açın:
   - **Ayarlar > Cihaz Tercihleri > Hakkında > Yapı** satırına 7 kez basın.
   - **Ayarlar > Cihaz Tercihleri > Geliştirici seçenekleri** içinde **USB hata ayıklama** ve **Ağ üzerinden hata ayıklama**yı açın.
3. `kur.ps1` dosyasına sağ tıklayın, **PowerShell ile çalıştır** deyin.
   - scrcpy yoksa kurar, TV'nin IP adresini sorar.
   - TV ekranında **"USB hata ayıklamaya izin verilsin mi?"** çıkınca **Her zaman izin ver**'i işaretleyip **Tamam** deyin.
   - Masaüstüne **"TV'yi Aç"** simgesini koyar.

## Kullanım

- **TV'yi Aç** simgesine çift tıklayın, TV ekranı bir pencerede açılır.
- Pencerenin içine tıklayınca fare TV'ye geçer.
- **Fareyi bilgisayara geri almak için sol Alt tuşuna bir kez basın.** (Olmazsa Windows tuşu.)
- Pencereyi kapatınca bağlantı biter. TV'nin sesi TV'de çalmaya devam eder.

## Ayarlar

`TVyiAc.vbs` içindeki komut satırını değiştirebilirsiniz:

| Ayar | Ne yapar |
|---|---|
| `--max-size=1024` | Görüntü boyu. Büyütmek netliği artırır, TV yavaşsa gecikmeyi de artırır. |
| `--video-bit-rate=3M` | Görüntü kalitesi. |
| `--max-fps=30` | Saniyedeki kare sayısı. |
| `--mouse=uhid` | TV'de gerçek fare oku. Silerseniz fare pencereden kendiliğinden çıkar ama TV'de ok görünmez. |
| `--no-audio` | Ses TV'de kalır. Silerseniz ses bilgisayardan gelir. |

TV adresi `tv.txt` dosyasında durur; adres değişirse `kur.ps1`'i yeniden çalıştırın ya da dosyayı düzeltin.

## Sorun giderme

- **Gecikme çok:** TV aynı anda ağır bir video oynatıyorsa işlemcisi yetişemez. `--max-size=800` ve `--video-bit-rate=2M` deneyin.
- **Simge açılmıyor:** TV açık ve aynı ağda mı? TV'nin IP adresi değişmiş olabilir; modemden TV'ye sabit IP vermek en kalıcı çözümdür.
- **"scrcpy bulunamadı":** `kur.ps1`'i yeniden çalıştırın.

## Lisans

MIT. scrcpy, Genymobile'ın Apache 2.0 lisanslı projesidir; bu depo onu içermez, winget ile kurar.

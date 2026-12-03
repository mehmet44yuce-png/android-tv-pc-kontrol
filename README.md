# Android Ekran — Android TV, tablet ve telefonu PC'den yönetme

Android TV'nin, tabletin ya da telefonun ekranını bilgisayarda bir pencerede açar. Bilgisayarın faresi ve klavyesiyle cihazı kullanırsınız; cihazda gerçek bir fare oku görünür.

- **Ağ taraması:** Aynı ağdaki Android cihazları kendisi bulur, adlarıyla listeler (ör. "TV - Vestel …", "Tablet - Samsung …"). IP adresi aramanız gerekmez.
- **Birden fazla cihaz:** TV, tablet ve telefonu ayrı ayrı ekleyin; her biri için masaüstünde ayrı simge olur ("TV - Aç", "Tablet - Aç", "Telefon - Aç"). Aynı anda açılabilirler.
- **Kendini günceller:** Her açılışta yeni sürüm var mı diye bakar, varsa kendini günceller.
- **Windows, Linux ve macOS.** Arkada açık kaynak [scrcpy](https://github.com/Genymobile/scrcpy) çalışır.

## Cihazda (TV / tablet / telefon) bir kez yapılacaklar

1. **Geliştirici modunu açın:** Ayarlar > Hakkında (TV'de: Ayarlar > Cihaz Tercihleri > Hakkında) > **Yapı numarası** satırına 7 kez basın.
2. **Geliştirici seçenekleri** içinde şunları açın:
   - **USB hata ayıklama**
   - **Kablosuz hata ayıklama** (TV'lerde adı: **Ağ üzerinden hata ayıklama**)
3. Cihaz bilgisayarla **aynı ağda** (aynı modemde) olsun.

Bunları açınca program cihazı ağda kendisi bulur. İlk bağlanmada cihaz ekranında **"USB hata ayıklamaya izin verilsin mi?"** çıkar: **Her zaman izin ver**'i işaretleyip **Tamam** deyin.

**Telefon ve tabletlerde** (ve Kablosuz hata ayıklama kullanan yeni TV'lerde) bir kez eşleştirme gerekir. Cihaz listede **"eşleştirme gerekiyor"** diye görünür; seçip **Bağlan**'a basın. Cihazda Kablosuz hata ayıklama > **Cihazı eşleme koduyla eşle**'ye dokunun ve ekranda çıkan **6 haneli kodu** programa yazın. Adresi ve bağlantı noktasını program kendisi bulur.

## Windows

**En kolay kurulum (önerilen):** Klavyede **Windows + R**'ye basın, aşağıdaki satırı yapıştırıp **Enter**'a basın:

```
powershell -ExecutionPolicy Bypass -c "irm https://github.com/mehmet44yuce-png/android-tv-tablet-telefon-pc-kontrol/releases/latest/download/kur.ps1 | iex"
```

Program indirilir, kurulur ve cihaz ekleme ekranı açılır. Bu yol Windows'un **Akıllı Uygulama Denetimi** uyarısına takılmaz.

**Ya da elle:**

1. [Releases](../../releases/latest) sayfasından **TVyiAc.exe**'yi indirin, kalıcı bir klasöre koyun ve çift tıklayın.
   - "Windows kişisel bilgisayarınızı korudu" derse: **Ek bilgi > Yine de çalıştır**.
   - "**Akıllı Uygulama Denetimi** güvenli olmayabilecek bir dosyayı engelledi" derse: dosyaya sağ tıklayın > **Özellikler** > alttaki **Engellemeyi kaldır** kutusunu işaretleyin > **Tamam**, sonra yeniden açın. (Program imzasız olduğu için bu uyarı çıkar.)
2. scrcpy yoksa kurulsun mu diye sorar: **Evet** (1-2 dakika).
3. Açılan pencere ağı kendiliğinden tarar. Listeden cihazınızı seçip **Bağlan**'a basın.
4. Cihaz ekranındaki izin sorusunu onaylayın, cihaza bir ad verin (ör. "TV"). Masaüstüne **"TV - Aç"** konur.
5. **Başka cihaz eklemek (ağı taramak) için:** masaüstündeki **Android Ekran - Cihaz ekle** simgesi, ya da program açıkken saatin yanındaki simgeye sağ tık > **Yeni cihaz ekle (TV / tablet / telefon) - ağı tara**.

## Linux

[Releases](../../releases/latest) sayfasından **TVyiAc-linux.zip**'i indirip açın, klasörde bir terminal açıp:

```bash
bash kur-linux.sh
```

scrcpy ve adb'yi kurar, ağı tarar, cihazları listeler; seçtiğiniz cihaz için uygulama menüsüne ve masaüstüne **"<ad> - Aç"** koyar. Başka cihaz için yeniden çalıştırın.
Not: Eski dağıtımların scrcpy paketi (2.4'ten eski) cihazda fare okunu desteklemez; fare yine çalışır.

## macOS

[Homebrew](https://brew.sh) gerekir. [Releases](../../releases/latest) sayfasından **TVyiAc-mac.zip**'i indirip açın, Terminal'de o klasöre geçip:

```bash
bash kur-mac.command
```

## Kullanım

- **"<ad> - Aç"** simgesine çift tıklayın, cihazın ekranı bir pencerede açılır.
- **Fare cihaza:** Pencerenin içine bir kez tıklayın. Fare cihaza geçer, cihazda fare oku görünür; klavye de cihaza yazar.
- **Fare bilgisayara:** **Sol Alt** tuşuna bir kez basın (Mac'te sol **Option** ya da **Cmd**). Olmazsa Windows tuşu.
- **Aşağı indir (Windows):** Pencere saatin yanına (sistem tepsisine) iner; simgeye tıklayınca geri gelir, sağ tık > **kapat**.
- **Yardım (Windows):** Saatin yanındaki simgeye sağ tık > **Yardım** (ya da cihaz ekleme penceresindeki **Yardım** düğmesi): tüm tuşlar ve sık sorunların çözümü.
- **Cihaz tuşları:** **Alt + B** = Geri, **Alt + H** = Ana ekran, **Alt + S** = Son uygulamalar (Mac'te Alt yerine sol Option/Cmd). Cihazda fare oku açıkken sağ tık "geri" değil, normal sağ tıktır; geri için Alt + B kullanın.
- Cihazın sesi cihazdan çalmaya devam eder.
- **Film uygulamalarında siyah ekran** (Tabii, Netflix vb.): Bu uygulamalar kopya koruması yüzünden film görüntüsünü ekran paylaşımına vermez; film cihazın kendi ekranında oynar. Filmden çıkmak için **Alt + B**.

## Ayarlar

Görüntü cihazın işlemcisi yetişsin diye küçük ve hafif tutulur: 1024 piksel, 3 Mbit/sn, 30 kare/sn. Değiştirmek için `windows/TVyiAc.cs` içindeki `Ayarlar` satırını ya da `linux-mac/tv-ac` içindeki `TEMEL` satırını düzenleyin.

## Sorun giderme

- **Cihaz listede yok:** Cihaz açık mı (ekranı açık), aynı ağda mı, geliştirici seçeneklerinde hata ayıklama ayarları açık mı? Telefonlarda Kablosuz hata ayıklama ekran kilitlenince ya da Wi-Fi değişince kendiliğinden kapanabilir; yeniden açıp **Ağı yeniden tara**'ya basın. Hâlâ yoksa **"Listede yok mu? Eşleştirme kodu ile eşleştir"** düğmesini kullanın ya da adresi elle yazın.
- **Cihaz başka ağda mı?** Cihaz ekleme penceresindeki **Ağ bilgisi (kopyala)** düğmesi bilgisayarın adresini, Wi-Fi adını, ağda görünen cihazları ve taramanın sonucunu gösterir ve panoya kopyalar. Cihazın Kablosuz hata ayıklama ekranındaki adres, bilgisayarın adresiyle aynı başlangıca sahip olmalı (ör. ikisi de 192.168.1.…). Yardım isterken bu metni yapıştırın; şifre içermez.
- **Windows ilk taramada "ağ erişimine izin ver" sorarsa** izin verin: cihaz duyurularını dinlemek içindir.
- **Fare donarak / takılarak hareket ediyor (Windows):** Saatin yanındaki simgeye sağ tık > **Görüntü ve fare ayarı** > **Bilgisayarın fare oku - en akıcı**. Bu ayarda cihazda ok görünmez, bilgisayarın oku kullanılır; tıklama ve kaydırma aynen çalışır. Ayar o cihaz için hatırlanır. Hızlı ağda **Akıcı görüntü (60 kare/sn)**, yavaş ağda **Hafif** de denenebilir.
- **Gecikme çok:** Cihaz aynı anda ağır video oynatıyorsa işlemcisi yetişemez.
- **Bağlantı koptu / adres değişti:** Program cihazı seri numarasıyla ağda yeniden arar; bulamazsa kurulumu açmayı önerir.
- Windows'ta ayrıntılı kayıt için `TVYIAC_GUNLUK` ortam değişkenine bir dosya yolu verin; `TVyiAc.exe --tara sonuc.txt` ağdaki cihazları dosyaya yazar.

## Lisans

MIT. scrcpy, Genymobile'ın Apache 2.0 lisanslı projesidir; bu depo onu içermez, kurulumda indirir.

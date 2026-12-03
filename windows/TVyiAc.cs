// Android Ekran — Android TV, tablet ve telefonu Windows bilgisayardan yönetme.
// Tek dosya: ilk açılışta kurulum (scrcpy, ağ taraması, cihaz seçimi, kısayollar), sonra cihaz ekranını açar.
// Birden fazla cihaz: her biri için masaüstünde ayrı simge ("TV - Aç", "Tablet - Aç", "Telefon - Aç").
// Pencere aşağı indirilince sistem tepsisine iner. Hiçbir konsol penceresi açmaz. Açılışta kendini günceller.
// Derleme: windows\derle.ps1 (Windows'un kendi C# derleyicisiyle, ek kurulum gerekmez).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Android Ekran")]
[assembly: AssemblyProduct("Android TV, tablet ve telefonu PC'den yönetme")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]

static class Program
{
    const string UygulamaAdi = "Android Ekran";
    const string Depo = "mehmet44yuce-png/android-tv-tablet-telefon-pc-kontrol";
    const string Ayarlar = "--no-audio --max-size=1024 --video-bit-rate=3M --max-fps=30";

    // Cihaz başına görüntü / fare ayarı (tepsi simgesi > sağ tık > Görüntü ve fare ayarı).
    static readonly string[][] Modlar = {
        new[] { "",       "Normal (cihazda fare oku, 30 kare/sn)" },
        new[] { "pcfare", "Bilgisayarın fare oku - en akıcı (cihazda ok görünmez)" },
        new[] { "akici",  "Akıcı görüntü (cihazda fare oku, 60 kare/sn, hızlı ağ ister)" },
        new[] { "hafif",  "Hafif (yavaş ağ / eski cihaz, 800 piksel)" } };

    static string ModAyarlari(string mod)
    {
        switch (mod)
        {
            case "akici": return "--no-audio --max-size=1280 --video-bit-rate=8M --max-fps=60";
            case "hafif": return "--no-audio --max-size=800 --video-bit-rate=2M --max-fps=30";
            case "pcfare": return "--no-audio --max-size=1024 --video-bit-rate=4M --max-fps=60";
            default: return Ayarlar;
        }
    }
    static bool ModUhid(string mod) { return mod != "pcfare"; }

    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    delegate bool PencereGezici(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(PencereGezici f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

    // ================= cihazlar =================
    public class Cihaz
    {
        public string Ad, Adres, Seri;
        public string Mod = "";   // görüntü / fare ayarı: "" normal, "akici", "pcfare", "hafif"
        public string Hedef { get { return Adres.Contains(":") ? Adres : Adres + ":5555"; } }
    }

    static readonly string AyarKlasoru = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TVyiAc");
    static string CihazDosyasi { get { return Path.Combine(AyarKlasoru, "cihazlar.txt"); } }

    // Satır biçimi: ad <TAB> adres <TAB> seri. Eski sürümün tv.txt'si "TV" olarak alınır.
    public static List<Cihaz> CihazlariOku()
    {
        var l = new List<Cihaz>();
        try
        {
            if (File.Exists(CihazDosyasi))
                foreach (var satir in File.ReadAllLines(CihazDosyasi, Encoding.UTF8))
                {
                    var p = satir.Split('\t');
                    if (p.Length >= 2 && p[0].Trim() != "" && p[1].Trim() != "")
                        l.Add(new Cihaz { Ad = p[0].Trim(), Adres = p[1].Trim(), Seri = p.Length > 2 ? p[2].Trim() : "",
                                          Mod = p.Length > 3 ? p[3].Trim() : "" });
                }
            else
            {
                string eski = Path.Combine(AyarKlasoru, "tv.txt");
                if (File.Exists(eski))
                {
                    string ip = File.ReadAllLines(eski).Select(x => x.Trim()).FirstOrDefault(x => x != "");
                    if (!string.IsNullOrEmpty(ip)) { l.Add(new Cihaz { Ad = "TV", Adres = ip, Seri = "" }); CihazlariYaz(l); }
                }
            }
        }
        catch { }
        return l;
    }

    public static void CihazlariYaz(List<Cihaz> l)
    {
        Directory.CreateDirectory(AyarKlasoru);
        File.WriteAllLines(CihazDosyasi, l.Select(c => c.Ad + "\t" + c.Adres + "\t" + (c.Seri ?? "") +
            (string.IsNullOrEmpty(c.Mod) ? "" : "\t" + c.Mod)).ToArray(), Encoding.UTF8);
    }

    public static void CihazKaydet(Cihaz yeni)
    {
        var l = CihazlariOku();
        l.RemoveAll(c => c.Ad.Equals(yeni.Ad, StringComparison.OrdinalIgnoreCase) ||
                         (yeni.Seri != "" && c.Seri == yeni.Seri));
        l.Add(yeni);
        CihazlariYaz(l);
    }

    // ================= başlangıç =================
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        string istenen = null;
        int ci = Array.IndexOf(args, "--cihaz");
        if (ci >= 0 && ci + 1 < args.Length) istenen = args[ci + 1];

        // Güncelleme ve kurulum için tek kilit (aynı anda iki güncelleme olmasın).
        bool ilk;
        using (var genel = new Mutex(true, "Local\\TVyiAc-Genel", out ilk))
        {
            if (ilk && !args.Contains("--guncelleme-yok") && Guncelle(genel)) return;
            if (ilk) genel.ReleaseMutex();
        }

        Iz("basladi: " + string.Join(" ", args));
        string scr = ScrcpyBul() ?? ScrcpyKur();
        Iz("scrcpy: " + scr);
        if (scr == null) return;
        if (Array.IndexOf(args, "--tara") < 0) EkleKisayolunuKur(false);

        if (args.Contains("--yardim")) { YardimGoster(); Application.Run(yardimPenceresi); return; }

        int ti = Array.IndexOf(args, "--tara");
        if (ti >= 0 && ti + 1 < args.Length)
        {   // Sorun giderme: ağdaki cihazları bulup dosyaya yazar, pencere açmaz.
            var sonuc = KurulumFormu.CihazlariBul(AdbYolu(scr), m => { });
            var satirlar = sonuc.Select(b => b.ToString()).ToList();
            satirlar.Add(""); satirlar.Add(AgBilgisi(AdbYolu(scr)));
            File.WriteAllLines(args[ti + 1], satirlar.ToArray(), Encoding.UTF8);
            return;
        }

        Cihaz cihaz = null;
        if (args.Contains("--kur"))
        {
            cihaz = new KurulumFormu(scr).Goster();
            if (cihaz == null) return;
        }
        else
        {
            var liste = CihazlariOku();
            if (istenen != null) cihaz = liste.FirstOrDefault(c => c.Ad.Equals(istenen, StringComparison.OrdinalIgnoreCase));
            if (cihaz == null)
            {
                if (liste.Count == 0) cihaz = new KurulumFormu(scr).Goster();
                else if (liste.Count == 1) cihaz = liste[0];
                else cihaz = SecimFormu.Sec(scr, liste);
            }
            if (cihaz == null) return;
        }

        bool tek;
        using (var kilit = new Mutex(true, "Local\\TVyiAc-" + Convert.ToBase64String(Encoding.UTF8.GetBytes(cihaz.Ad.ToLowerInvariant())).Replace('/', '_'), out tek))
        {
            if (!tek)
            {   // Bu cihaz zaten açık: gizli pencereyi geri getir.
                IntPtr h = CihazPenceresi(0, cihaz.Ad);
                if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); }
                return;
            }
            bool tekrarDenendi = false;
            while (true)
            {
                var o = new Oturum(scr, cihaz);
                var sonuc = o.Calistir();
                if (sonuc == Sonuc.Kapandi) return;
                // Bağlanamadı. Kablosuz hata ayıklamada kapı yeniden başlatınca değişir: seri numarasıyla yeniden bul.
                if (!tekrarDenendi)
                {
                    tekrarDenendi = true;
                    string yeniAdres = null;
                    Bekle(cihaz.Ad + " ağda aranıyor...", delegate { yeniAdres = YenidenBul(AdbYolu(scr), cihaz); });
                    if (yeniAdres != null && yeniAdres != cihaz.Hedef)
                    {
                        cihaz.Adres = yeniAdres; CihazKaydet(cihaz);
                        continue;
                    }
                }
                var c = MessageBox.Show(cihaz.Ad + " cihazına bağlanılamadı (" + cihaz.Hedef + ").\n\n" +
                    "• Cihaz açık ve bu bilgisayarla aynı ağda mı?\n" +
                    "• Geliştirici seçeneklerinde \"USB hata ayıklama\" ve \"Ağ üzerinden / Kablosuz hata ayıklama\" açık mı?\n" +
                    "• Cihaz ekranında izin sorusu çıktıysa \"Her zaman izin ver\" deyin.\n\n" +
                    "Kurulumu açıp cihazı yeniden aramak ister misiniz?\n\n" + Son(o.Cikti, 400),
                    UygulamaAdi, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (c != DialogResult.Yes) return;
                var yeni = new KurulumFormu(scr).Goster();
                if (yeni == null) return;
                cihaz = yeni; tekrarDenendi = true;
            }
        }
    }

    // Seri numarası bilinen cihazın güncel adresini bulur (mdns, sonra ağ taraması).
    static string YenidenBul(string adb, Cihaz c)
    {
        if (string.IsNullOrEmpty(c.Seri)) return null;
        var k = MdnsAra(3000).FirstOrDefault(x => !x.Esleme && x.Seri == c.Seri);
        if (k != null) return k.Adres;
        string o;
        Calistir(adb, "mdns services", 8000, out o);
        var m = Regex.Match(o, @"adb-" + Regex.Escape(c.Seri) + @"[^\s]*\s+_adb-tls-connect\._tcp\.?\s+(\d+\.\d+\.\d+\.\d+:\d+)");
        if (m.Success) return m.Groups[1].Value;
        foreach (var b in KurulumFormu.CihazlariBul(adb, x => { }))
            if (b.Seri == c.Seri) return b.Adres;
        return null;
    }

    public static string AdbYolu(string scr)
    {
        string a = Path.Combine(Path.GetDirectoryName(scr), "adb.exe");
        return File.Exists(a) ? a : "adb.exe";
    }

    // scrcpy penceresini bulur (gizliyken de). pid verilirse yalnız o süreçte arar.
    // FindWindow bazı oturumlarda pencereyi göremiyor; EnumWindows görüyor.
    static IntPtr CihazPenceresi(int pid, string baslik)
    {
        var pidler = pid > 0 ? new[] { pid } : Process.GetProcessesByName("scrcpy").Select(x => x.Id).ToArray();
        IntPtr bulunan = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            uint wp; GetWindowThreadProcessId(h, out wp);
            if (!pidler.Contains((int)wp)) return true;
            var sb = new StringBuilder(128); GetWindowText(h, sb, 128);
            if (sb.ToString() != baslik) return true;
            bulunan = h; return false;
        }, IntPtr.Zero);
        return bulunan;
    }

    // ================= kendini güncelleme =================
    // GitHub'daki en yeni sürüm bu programdan yeniyse indirir, kendi yerine koyar ve yeniden açar.
    // true: yeni sürüm başlatıldı, bu kopya kapanmalı. Her hata sessizce geçilir (internet yoksa vb.).
    static bool Guncelle(Mutex kilit)
    {
        string exe = Application.ExecutablePath;
        try { File.Delete(exe + ".eski"); } catch { }
        try
        {
            System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;   // TLS 1.2
            string json;
            using (var w = new ZamanliIstemci(4000))
            {
                w.Headers["User-Agent"] = "TVyiAc";
                w.Headers["Accept"] = "application/vnd.github+json";
                w.Encoding = Encoding.UTF8;
                json = w.DownloadString("https://api.github.com/repos/" + Depo + "/releases/latest");
            }
            var etiket = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)\"");
            var adres = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"(https://[^\"]+/TVyiAc\\.exe)\"");
            if (!etiket.Success || !adres.Success) return false;
            Version yeni, simdiki = Assembly.GetExecutingAssembly().GetName().Version;
            if (!Version.TryParse(etiket.Groups[1].Value, out yeni)) return false;
            if (yeni.Major < 1) return false;
            if (new Version(yeni.Major, yeni.Minor, Math.Max(yeni.Build, 0)) <=
                new Version(simdiki.Major, simdiki.Minor, Math.Max(simdiki.Build, 0))) return false;

            string gecici = exe + ".yeni";
            bool indi = false;
            Bekle("Yeni sürüm (" + etiket.Groups[1].Value + ") indiriliyor...", delegate
            {
                try
                {
                    using (var w = new ZamanliIstemci(120000))
                    {
                        w.Headers["User-Agent"] = "TVyiAc";
                        w.DownloadFile(adres.Groups[1].Value, gecici);
                    }
                    // Bozuk/yarım indirme olmasın: geçerli bir .NET programı ve sürümü doğru mu?
                    var ad = AssemblyName.GetAssemblyName(gecici);
                    indi = ad.Version.Major == yeni.Major && ad.Version.Minor == yeni.Minor;
                }
                catch { indi = false; }
            });
            if (!indi) { try { File.Delete(gecici); } catch { } return false; }

            File.Move(exe, exe + ".eski");          // çalışan program yeniden adlandırılabilir
            try { File.Move(gecici, exe); }
            catch { File.Move(exe + ".eski", exe); return false; }
            kilit.ReleaseMutex();
            var psi = new ProcessStartInfo(exe, string.Join(" ", Environment.GetCommandLineArgs().Skip(1)
                .Select(a => "\"" + a + "\"").ToArray()));
            psi.UseShellExecute = false;
            Process.Start(psi);
            return true;
        }
        catch { return false; }
    }

    class ZamanliIstemci : System.Net.WebClient
    {
        readonly int ms;
        public ZamanliIstemci(int ms) { this.ms = ms; }
        protected override System.Net.WebRequest GetWebRequest(Uri u)
        {
            var r = base.GetWebRequest(u);
            r.Timeout = ms;
            return r;
        }
    }

    // ================= scrcpy =================
    static string ScrcpyBul()
    {
        string yan = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "scrcpy", "scrcpy.exe");
        if (File.Exists(yan)) return yan;
        string paketler = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                       "Microsoft", "WinGet", "Packages");
        if (Directory.Exists(paketler))
        {
            var bulunan = Directory.GetDirectories(paketler, "Genymobile.scrcpy*")
                .SelectMany(p => Directory.GetDirectories(p))
                .Select(d => Path.Combine(d, "scrcpy.exe"))
                .Where(File.Exists)
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                .FirstOrDefault();
            if (bulunan != null) return bulunan;
        }
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            try { string f = Path.Combine(d.Trim(), "scrcpy.exe"); if (File.Exists(f)) return f; }
            catch { }
        }
        return null;
    }

    static string ScrcpyKur()
    {
        var cevap = MessageBox.Show(
            "Cihaza bağlanmak için ücretsiz ve açık kaynak \"scrcpy\" programı gerekiyor.\n\nŞimdi kurulsun mu? (İnternet gerekir, 1-2 dakika sürer.)",
            UygulamaAdi, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (cevap != DialogResult.Yes) return null;
        string winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                     "Microsoft", "WindowsApps", "winget.exe");
        if (!File.Exists(winget)) winget = "winget.exe";
        string cikti = "";
        Bekle("scrcpy kuruluyor, lütfen bekleyin...", delegate
        {
            Calistir(winget, "install --id Genymobile.scrcpy -e --silent --accept-source-agreements --accept-package-agreements --disable-interactivity", 600000, out cikti);
        });
        string scr = ScrcpyBul();
        if (scr == null)
            MessageBox.Show("scrcpy kurulamadı.\n\nElle kurmak için: https://github.com/Genymobile/scrcpy/releases\n" +
                            "İndirdiğiniz ZIP'i bu programın yanında \"scrcpy\" adlı klasöre açın.\n\n" + Son(cikti, 600),
                            UygulamaAdi, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return scr;
    }

    // ================= yardımcılar =================
    // Sorun giderme kaydı: TVYIAC_GUNLUK ortam değişkeni bir dosya yolu ise adımlar oraya yazılır.
    static readonly string GunlukYolu = Environment.GetEnvironmentVariable("TVYIAC_GUNLUK");
    public static void Iz(string m)
    {
        if (string.IsNullOrEmpty(GunlukYolu)) return;
        try { lock (GunlukYolu) File.AppendAllText(GunlukYolu, DateTime.Now.ToString("HH:mm:ss.fff") + " " + m + Environment.NewLine); } catch { }
    }

    // Konsol programını gizli çalıştırır, çıktısını toplar.
    public static int Calistir(string dosya, string arg, int zamanAsimiMs, out string cikti)
    {
        var sb = new StringBuilder();
        Iz("calistir: " + Path.GetFileName(dosya) + " " + arg);
        try
        {
            var psi = new ProcessStartInfo(dosya, arg);
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            using (var p = Process.Start(psi))
            using (var bitti1 = new ManualResetEvent(false))
            using (var bitti2 = new ManualResetEvent(false))
            {
                p.OutputDataReceived += (s, e) => { if (e.Data != null) { lock (sb) sb.AppendLine(e.Data); } else try { bitti1.Set(); } catch { } };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) { lock (sb) sb.AppendLine(e.Data); } else try { bitti2.Set(); } catch { } };
                p.BeginOutputReadLine(); p.BeginErrorReadLine();
                if (!p.WaitForExit(zamanAsimiMs)) { try { p.Kill(); } catch { } lock (sb) cikti = sb.ToString(); return -1; }
                // Parametresiz WaitForExit KULLANMA: adb ilk çalışmada arka plan sunucusu başlatır, sunucu
                // çıktı borularını devralır ve akışlar hiç kapanmaz -> sonsuz bekleme. Kısa süre bekle, al.
                bitti1.WaitOne(1000); bitti2.WaitOne(500);   // (WaitAll STA iş parçacığında çalışmaz)
                lock (sb) cikti = sb.ToString();
                Iz("  bitti (" + p.ExitCode + "): " + Son(cikti, 150).Replace("\r", "").Replace("\n", " | "));
                return p.ExitCode;
            }
        }
        catch (Exception ex) { cikti = ex.Message; return -1; }
    }

    public static string Son(string s, int n) { s = (s ?? "").Trim(); return s.Length <= n ? s : "..." + s.Substring(s.Length - n); }

    // İş sürerken küçük bir "bekleyin" penceresi gösterir.
    public static void Bekle(string mesaj, ThreadStart is_)
    {
        var f = new Form();
        f.Text = UygulamaAdi; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.ControlBox = false;
        f.StartPosition = FormStartPosition.CenterScreen; f.ClientSize = new Size(380, 80); f.Font = new Font("Segoe UI", 10f);
        var l = new Label(); l.Text = mesaj; l.Dock = DockStyle.Fill; l.TextAlign = ContentAlignment.MiddleCenter;
        f.Controls.Add(l);
        var t = new Thread(() => { try { is_(); } finally { f.BeginInvoke((MethodInvoker)f.Close); } });
        t.IsBackground = true;
        f.Shown += (s, e) => t.Start();
        Application.Run(f);
    }

    public static Icon UygulamaSimgesi()
    {
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return SystemIcons.Application; }
    }

    // ================= kısayollar =================
    static string DosyaAdi(string s)
    {
        foreach (var ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch, '-');
        return s;
    }

    // Masaüstü klasörleri: Windows'un kayıtlı masaüstü (ör. OneDrive\Desktop) ve varsa kullanıcı klasöründeki Desktop.
    static List<string> Masaustleri()
    {
        var l = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
        string yerel = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop");
        if (Directory.Exists(yerel) && !l.Any(x => string.Equals(x.TrimEnd('\\'), yerel.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
            l.Add(yerel);
        return l;
    }

    const string EkleKisayolu = UygulamaAdi + " - Cihaz ekle.lnk";

    public static void KisayollariKur(Cihaz c)
    {
        string exe = Application.ExecutablePath;
        string ikon = exe + ",0";
        string ad = DosyaAdi(c.Ad) + " - Aç.lnk";
        string arg = "--cihaz \"" + c.Ad + "\"";
        foreach (var m in Masaustleri()) Kisayol(Path.Combine(m, ad), exe, arg, ikon);
        Kisayol(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ad), exe, arg, ikon);
        EkleKisayolunuKur(true);
    }

    // "Cihaz ekle" simgesi masaüstünde ve Başlat menüsünde olsun (eski sürümden gelenlerde hiç oluşmamıştı).
    public static void EkleKisayolunuKur(bool zorla)
    {
        string exe = Application.ExecutablePath;
        var yerler = Masaustleri();
        yerler.Add(Environment.GetFolderPath(Environment.SpecialFolder.Programs));
        foreach (var y in yerler)
        {
            string yol = Path.Combine(y, EkleKisayolu);
            if (zorla || !File.Exists(yol)) Kisayol(yol, exe, "--kur", exe + ",0");
        }
    }

    // Ayrı bir pencerede cihaz ekleme / ağ tarama ekranını açar.
    public static void CihazEkleAc()
    {
        try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--kur --guncelleme-yok") { UseShellExecute = false }); }
        catch { }
    }

    static void Kisayol(string yol, string hedef, string arg, string ikon)
    {
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { yol });
            Type lt = l.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { hedef });
            lt.InvokeMember("Arguments", BindingFlags.SetProperty, null, l, new object[] { arg });
            lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, l, new object[] { Path.GetDirectoryName(hedef) });
            lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, l, new object[] { ikon });
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, l, new object[] { "Android cihazın ekranını bu bilgisayarda açar" });
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        }
        catch { }
    }

    // ================= yardım =================
    const string YardimMetni =
        "FARE VE KLAVYE\r\n" +
        "• Pencerenin içine bir kez tıklayın: fare ve klavye cihaza geçer.\r\n" +
        "• Sol Alt tuşuna bir kez basın: fare bilgisayara geri döner.\r\n" +
        "• Ctrl + V: bilgisayarda kopyaladığınız yazıyı cihaza yapıştırır.\r\n" +
        "\r\n" +
        "CİHAZ TUŞLARI (sol Alt'ı basılı tutup harfe basın)\r\n" +
        "• Alt + B : Geri (filmden / uygulamadan çıkmak için bir iki kez)\r\n" +
        "• Alt + H : Ana ekran\r\n" +
        "• Alt + S : Son açılan uygulamalar\r\n" +
        "• Alt + M : Menü tuşu\r\n" +
        "• Alt + ↑ / Alt + ↓ : Ses aç / kıs\r\n" +
        "• Alt + P : Güç tuşu (ekranı aç / kapat)\r\n" +
        "• Alt + N : Bildirimleri aç\r\n" +
        "• Alt + F : Tam ekran aç / kapat\r\n" +
        "• Alt + R : Ekranı döndür\r\n" +
        "Not: Cihazda fare oku açıkken sağ tık \"geri\" değil, normal sağ tıktır; geri için Alt + B.\r\n" +
        "\"Bilgisayarın fare oku\" ayarında ise sağ tık = geri.\r\n" +
        "\r\n" +
        "PENCERE VE SİMGE\r\n" +
        "• Pencereyi küçültünce saatin yanına (sistem tepsisine) iner; simgeye tıklayınca geri gelir.\r\n" +
        "• Simgeye sağ tık: Görüntü ve fare ayarı, Yeni cihaz ekle, Yardım, Kapat.\r\n" +
        "• Program her açılışta kendini günceller.\r\n" +
        "\r\n" +
        "FARE DONUYOR / GÖRÜNTÜ TAKILIYOR\r\n" +
        "Simgeye sağ tık > Görüntü ve fare ayarı:\r\n" +
        "• Akıcı görüntü (60 kare/sn): hızlı Wi-Fi'de daha akıcı.\r\n" +
        "• Bilgisayarın fare oku - en akıcı: cihazda ok görünmez, bilgisayarın oku kullanılır.\r\n" +
        "• Hafif: yavaş ağ ya da eski cihaz. Seçim o cihaz için hatırlanır.\r\n" +
        "\r\n" +
        "FİLM UYGULAMALARINDA SİYAH EKRAN (Tabii, Netflix vb.)\r\n" +
        "Bu uygulamalar kopya koruması yüzünden film görüntüsünü ekran paylaşımına vermez; film cihazın\r\n" +
        "kendi ekranında oynar. Bu programın hatası değildir. Filmden çıkmak için Alt + B.\r\n" +
        "\r\n" +
        "YENİ CİHAZ EKLEMEK\r\n" +
        "• Masaüstündeki \"Android Ekran - Cihaz ekle\" ya da simgeye sağ tık > Yeni cihaz ekle.\r\n" +
        "• Cihazda: Geliştirici modu (Hakkında > Yapı numarasına 7 kez basın), USB hata ayıklama ve\r\n" +
        "  Kablosuz hata ayıklama (TV'de: Ağ üzerinden hata ayıklama) açık; cihaz aynı Wi-Fi'de.\r\n" +
        "• Telefon / tablet ilk sefer eşleştirilir: cihazda Kablosuz hata ayıklama > \"Cihazı eşleme\r\n" +
        "  koduyla eşle\". Programa 6 haneli kodu yazın. Adres sorarsa KODUN ALTINDAKİ adresi yazın;\r\n" +
        "  Kablosuz hata ayıklama ana sayfasındaki adres bağlanma adresidir, eşleştirme için değil\r\n" +
        "  (yanlış adres \"protocol fault\" hatası verir).\r\n" +
        "\r\n" +
        "BAĞLANAMADI\r\n" +
        "• Cihazın ekranı açık ve aynı Wi-Fi'de mi? Telefon / tablet yeniden başlayınca ya da Wi-Fi\r\n" +
        "  değişince Kablosuz hata ayıklama kapanır: yeniden açın, program cihazı kendisi bulur.\r\n" +
        "• Cihaz listede çıkmıyorsa: Kablosuz hata ayıklama sayfası açıkken \"Ağı yeniden tara\";\r\n" +
        "  yine yoksa \"Listede yok mu? Eşleştirme kodu ile eşleştir\".\r\n" +
        "• \"Ağ bilgisi (kopyala)\": bilgisayarın adresini gösterir. Cihazın adresi aynı sayılarla\r\n" +
        "  başlamalı (ör. ikisi de 192.168.2.); başlamıyorsa cihaz başka ağdadır.\r\n" +
        "• Cihazda \"USB hata ayıklamaya izin verilsin mi?\" çıkarsa: \"Her zaman izin ver\" + Tamam.\r\n" +
        "\r\n" +
        "MARKAYA ÖZEL AYARLAR (Geliştirici seçenekleri)\r\n" +
        "• Honor / Huawei: \"Yalnızca şarj modunda ADB hata ayıklamaya izin ver\" açık;\r\n" +
        "  \"ADB üzerinden yüklemeye izin ver\" açık, \"ADB yüklemelerini izle\" kapalı.\r\n" +
        "• Xiaomi / Redmi / POCO: \"USB hata ayıklama (Güvenlik ayarları)\" açık (SIM ve Mi hesabı ister);\r\n" +
        "  kapalıysa görüntü gelir ama fare / klavye çalışmaz.\r\n" +
        "\r\n" +
        "WINDOWS \"AKILLI UYGULAMA DENETİMİ ENGELLEDİ\"\r\n" +
        "TVyiAc.exe'ye sağ tık > Özellikler > \"Engellemeyi kaldır\" > Tamam. Ya da Windows + R'ye\r\n" +
        "GitHub sayfasındaki tek satır kurulum komutunu yapıştırın.\r\n" +
        "\r\n" +
        "Ayrıntılar: github.com/" + Depo;

    static Form yardimPenceresi;
    public static void YardimGoster()
    {
        if (yardimPenceresi != null && !yardimPenceresi.IsDisposed)
        { yardimPenceresi.WindowState = FormWindowState.Normal; yardimPenceresi.Activate(); return; }
        var f = new Form();
        f.Text = UygulamaAdi + " " + Application.ProductVersion.Substring(0, 5) + " - Yardım";
        f.Icon = UygulamaSimgesi(); f.StartPosition = FormStartPosition.CenterScreen;
        f.ClientSize = new Size(760, 640); f.MinimumSize = new Size(500, 300);
        var k = new TextBox();
        k.Multiline = true; k.ReadOnly = true; k.ScrollBars = ScrollBars.Vertical; k.BackColor = SystemColors.Window;
        k.Font = new Font("Segoe UI", 10.5f); k.Dock = DockStyle.Fill; k.Text = YardimMetni;
        k.BorderStyle = BorderStyle.None;
        var kenar = new Panel(); kenar.Dock = DockStyle.Fill; kenar.Padding = new Padding(14, 10, 6, 6);
        kenar.BackColor = SystemColors.Window; kenar.Controls.Add(k);
        f.Controls.Add(kenar);
        f.Shown += (s, e) => { k.SelectionStart = 0; k.SelectionLength = 0; };
        yardimPenceresi = f;
        f.Show();
    }

    // ================= cihaz penceresi + sistem tepsisi =================
    enum Sonuc { Kapandi, Baglanamadi }

    class Oturum
    {
        readonly string scr;
        readonly Cihaz cihaz;
        Process p;
        IntPtr hwnd = IntPtr.Zero;
        NotifyIcon ikon;
        System.Windows.Forms.Timer zaman;
        readonly StringBuilder cikti = new StringBuilder();
        bool basarili, uyarildi, uhidDenendi;
        DateTime baslangic;

        public string Cikti { get { lock (cikti) return cikti.ToString(); } }

        public Oturum(string scr, Cihaz cihaz) { this.scr = scr; this.cihaz = cihaz; }

        void Baslat(bool uhid)
        {
            // uhid: cihazda gerçek fare oku. Desteklemeyen eski cihazlarda normal fareyle yeniden denenir.
            var psi = new ProcessStartInfo(scr, "--tcpip=" + cihaz.Hedef + " " + ModAyarlari(cihaz.Mod) +
                (uhid ? " --mouse=uhid" : "") + " --window-title=\"" + cihaz.Ad.Replace("\"", "'") + "\"");
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            psi.WorkingDirectory = Path.GetDirectoryName(scr);
            p = Process.Start(psi);
            p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (cikti) cikti.AppendLine(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (cikti) cikti.AppendLine(e.Data); };
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            baslangic = DateTime.Now;
        }

        public Sonuc Calistir()
        {
            Baslat(ModUhid(cihaz.Mod));

            ikon = new NotifyIcon();
            ikon.Icon = UygulamaSimgesi();
            ikon.Text = Kisalt(cihaz.Ad + " - bağlanıyor...");
            ikon.Visible = true;
            var menu = new ContextMenuStrip();
            menu.Items.Add(cihaz.Ad + " - göster", null, (s, e) => Goster());
            var ayar = new ToolStripMenuItem("Görüntü ve fare ayarı (fare donuyorsa)");
            foreach (var m in Modlar)
            {
                string kod = m[0];
                var oge = new ToolStripMenuItem(m[1]);
                oge.Checked = (cihaz.Mod ?? "") == kod;
                oge.Click += (s, e) => ModDegistir(kod);
                ayar.DropDownItems.Add(oge);
            }
            menu.Items.Add(ayar);
            menu.Items.Add("Yeni cihaz ekle (TV / tablet / telefon) - ağı tara...", null, (s, e) => CihazEkleAc());
            menu.Items.Add("Yardım (tuşlar: Alt+B geri, Alt+H ana ekran...)", null, (s, e) => YardimGoster());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(cihaz.Ad + " - kapat", null, (s, e) => Kapat());
            ikon.ContextMenuStrip = menu;
            ikon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Goster(); };

            zaman = new System.Windows.Forms.Timer();
            zaman.Interval = 300;
            zaman.Tick += Tik;
            zaman.Start();
            Application.Run();

            zaman.Stop(); ikon.Visible = false; ikon.Dispose();
            return basarili ? Sonuc.Kapandi : Sonuc.Baglanamadi;
        }

        static string Kisalt(string s) { return s.Length <= 63 ? s : s.Substring(0, 63); }

        void Tik(object s, EventArgs e)
        {
            if (hwnd == IntPtr.Zero)
            {
                IntPtr h = p.HasExited ? IntPtr.Zero : CihazPenceresi(p.Id, cihaz.Ad.Replace("\"", "'"));
                if (h != IntPtr.Zero && IsWindowVisible(h))
                {
                    hwnd = h; basarili = true;
                    ikon.Text = Kisalt(cihaz.Ad + " - sağ tık: yeni cihaz ekle");
                    // Simge hep görünür kalır: sağ tık menüsünde "Yeni cihaz ekle" var.
                    ikon.ShowBalloonTip(6000, cihaz.Ad,
                        "Pencereye tıklayınca fare cihaza geçer; geri almak için sol Alt.\nFare donuyorsa ya da yeni cihaz eklemek için bu simgeye sağ tıklayın.",
                        ToolTipIcon.Info);
                }
                else if (p.HasExited && !uhidDenendi && Cikti.ToLower().Contains("uhid"))
                {
                    uhidDenendi = true;   // cihaz gerçek fare okunu desteklemiyor: normal fareyle aç
                    Baslat(false);
                }
                else if (p.HasExited || (DateTime.Now - baslangic).TotalSeconds > 60)
                {
                    if (!p.HasExited) try { p.Kill(); } catch { }
                    Application.ExitThread();
                }
                return;
            }
            if (yenidenBasla && p.HasExited)
            {   // ayar değişti: aynı cihazı yeni ayarla yeniden aç
                yenidenBasla = false; hwnd = IntPtr.Zero; uhidDenendi = false;
                lock (cikti) cikti.Length = 0;
                ikon.Text = Kisalt(cihaz.Ad + " - yeniden bağlanıyor...");
                Baslat(ModUhid(cihaz.Mod));
                return;
            }
            if (yenidenBasla) return;   // eski pencere kapanıyor
            if (p.HasExited || !IsWindow(hwnd)) { Application.ExitThread(); return; }
            if (IsWindowVisible(hwnd) && IsIconic(hwnd))
            {
                ShowWindow(hwnd, 0);   // görev çubuğundan kalkar
                ikon.Visible = true;
                if (!uyarildi)
                {
                    uyarildi = true;
                    ikon.ShowBalloonTip(2500, cihaz.Ad, cihaz.Ad + " burada. Açmak için simgeye tıklayın.", ToolTipIcon.None);
                }
            }
        }

        void Goster()
        {
            if (hwnd == IntPtr.Zero) return;
            ShowWindow(hwnd, 9); SetForegroundWindow(hwnd);
        }

        bool yenidenBasla;

        void ModDegistir(string mod)
        {
            if ((cihaz.Mod ?? "") == mod || hwnd == IntPtr.Zero || yenidenBasla) return;
            cihaz.Mod = mod;
            try { CihazKaydet(cihaz); } catch { }
            foreach (ToolStripItem o in ikon.ContextMenuStrip.Items)
            {
                var ust = o as ToolStripMenuItem;
                if (ust == null || ust.DropDownItems.Count != Modlar.Length) continue;
                for (int i = 0; i < Modlar.Length; i++) ((ToolStripMenuItem)ust.DropDownItems[i]).Checked = Modlar[i][0] == mod;
            }
            yenidenBasla = true;
            PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);   // pencereyi kapat; Tik yeni ayarla açar
        }

        void Kapat()
        {
            if (hwnd != IntPtr.Zero) PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);   // WM_CLOSE
            else if (!p.HasExited) try { p.Kill(); } catch { }
        }
    }

    // ================= birden fazla cihaz: seçim =================
    class SecimFormu : Form
    {
        Cihaz secilen;

        public static Cihaz Sec(string scr, List<Cihaz> liste)
        {
            var f = new SecimFormu(scr, liste);
            f.ShowDialog();
            return f.secilen;
        }

        SecimFormu(string scr, List<Cihaz> liste)
        {
            Text = UygulamaAdi; Font = new Font("Segoe UI", 11f); Icon = UygulamaSimgesi();
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            var akis = new FlowLayoutPanel();
            akis.FlowDirection = FlowDirection.TopDown; akis.Dock = DockStyle.Fill; akis.Padding = new Padding(16);
            akis.AutoSize = true; akis.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var l = new Label(); l.Text = "Hangi cihaz açılsın?"; l.AutoSize = true; l.Margin = new Padding(0, 0, 0, 10);
            akis.Controls.Add(l);
            foreach (var c in liste)
            {
                var b = new Button(); b.Text = c.Ad; b.Width = 300; b.Height = 44;
                var cc = c;
                b.Click += (s, e) => { secilen = cc; Close(); };
                akis.Controls.Add(b);
            }
            var ekle = new Button(); ekle.Text = "+ Yeni cihaz ekle"; ekle.Width = 300; ekle.Height = 38;
            ekle.Margin = new Padding(3, 14, 3, 3);
            ekle.Click += (s, e) => { Hide(); secilen = new KurulumFormu(scr).Goster(); Close(); };
            akis.Controls.Add(ekle);
            Controls.Add(akis);
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        }
    }

    // ================= kurulum: ağ taraması, eşleştirme, bağlanma =================
    public class Bulunan
    {
        public string Adres, Ad, Tur, Seri;
        public bool Izinli, Eslesmeli;
        public string Ip { get { return Adres.Split(':')[0]; } }
        public override string ToString() { return Ad + "   (" + Adres + ")"; }
    }

    // ================= mDNS: "Kablosuz hata ayıklama" duyurularını doğrudan dinler =================
    // Telefon/tablet (ve yeni TV'ler) kablosuz hata ayıklamada sabit kapı kullanmaz; adresini ağda mDNS ile duyurur:
    //   adb-<seri>-<rastgele>._adb-tls-connect._tcp.local  (bağlanma kapısı)
    //   adb-<seri>-<rastgele>._adb-tls-pairing._tcp.local  (yalnız "eşleme koduyla eşle" ekranı açıkken)
    // adb'nin kendi mDNS dinleyicisi Windows güvenlik duvarında izni yoksa hiçbir şey göremez; bu sorgu
    // cevabı doğrudan kendi adresimize istediği (QU) için güvenlik duvarına takılmaz.
    public class MdnsKayit
    {
        public string Ip, Seri, Ornek;
        public int Kapi;
        public bool Esleme;
        public string Adres { get { return Ip + ":" + Kapi; } }
    }

    static List<System.Net.IPAddress> YerelAdresler()
    {
        var l = new List<System.Net.IPAddress>();
        foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback ||
                ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Tunnel) continue;
            string tanim = (ni.Description + " " + ni.Name).ToLowerInvariant();
            if (tanim.Contains("hyper-v") || tanim.Contains("vethernet") || tanim.Contains("virtual") ||
                tanim.Contains("vmware") || tanim.Contains("virtualbox") || tanim.Contains("wsl") ||
                tanim.Contains("tailscale") || tanim.Contains("zerotier") || tanim.Contains("vpn")) continue;
            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                var b = ua.Address.GetAddressBytes();
                if (b[0] == 169 && b[1] == 254) continue;
                l.Add(ua.Address);
            }
        }
        return l;
    }

    // Son taramanın özeti (Ağ bilgisi penceresi için).
    public static int SonMdnsPaket = -1;
    public static string SonMdnsHizmet = "", SonTaramaOzet = "";

    // Bu bilgisayarın ağ bilgisi: adresler, Wi-Fi adı, ağda görünen cihaz sayısı. Şifre içermez.
    public static string AgBilgisi(string adb)
    {
        var sb = new StringBuilder();
        sb.AppendLine(UygulamaAdi + " " + Application.ProductVersion + " - ağ bilgisi (" + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + ")");
        sb.AppendLine();
        sb.AppendLine("Bu bilgisayarın ağları:");
        foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
            var ip = ni.GetIPProperties();
            foreach (var ua in ip.UnicastAddresses)
            {
                if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                string ag = "";
                foreach (var g in ip.GatewayAddresses)
                    if (g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) ag = " modem " + g.Address;
                string maske = "";
                try { maske = " maske " + ua.IPv4Mask; } catch { }
                sb.AppendLine("  " + ni.Name + " (" + ni.Description + "): " + ua.Address + maske + ag);
            }
        }
        string o;
        Calistir("netsh", "wlan show interfaces", 8000, out o);
        var ssid = Regex.Matches(o, @"^\s*SSID\s*:\s*(.+?)\s*$", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
        sb.AppendLine("Wi-Fi adı: " + (ssid.Length > 0 ? string.Join(", ", ssid) : "(Wi-Fi'ye bağlı değil, kablolu)"));
        Calistir("arp", "-a", 8000, out o);
        var komsu = Regex.Matches(o, @"^\s*(\d+\.\d+\.\d+\.\d+)\s+[0-9a-f]{2}-", RegexOptions.Multiline | RegexOptions.IgnoreCase)
            .Cast<Match>().Select(m => m.Groups[1].Value)
            .Where(x => !x.EndsWith(".255") && int.Parse(x.Split('.')[0]) < 224).Distinct().ToList();
        sb.AppendLine("Ağda görünen diğer cihazlar (" + komsu.Count + "): " + string.Join(", ", komsu.ToArray()));
        sb.AppendLine();
        sb.AppendLine("Son tarama: " + (SonTaramaOzet == "" ? "(yapılmadı)" : SonTaramaOzet));
        sb.AppendLine("Kablosuz hata ayıklama duyuruları: " + (SonMdnsPaket < 0 ? "(bakılmadı)" :
            SonMdnsPaket + " paket" + (SonMdnsHizmet != "" ? " - " + SonMdnsHizmet : "")));
        if (File.Exists(adb))
        {
            Calistir(adb, "devices -l", 8000, out o);
            sb.AppendLine("Bağlı cihazlar (adb): " + Regex.Replace(o.Replace("\r", "").Replace("List of devices attached", "").Trim(), @"\n+", " | "));
        }
        return sb.ToString();
    }

    public static List<MdnsKayit> MdnsAra(int sureMs)
    {
        var sonuc = new List<MdnsKayit>();
        var ptr = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var srv = new Dictionary<string, KeyValuePair<int, string>>(StringComparer.OrdinalIgnoreCase);
        var a = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var kaynak = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var soketler = new List<System.Net.Sockets.UdpClient>();
        var grup = new System.Net.IPEndPoint(System.Net.IPAddress.Parse("224.0.0.251"), 5353);
        foreach (var yerel in YerelAdresler())
        {
            try
            {
                var u = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(yerel, 0));
                u.Client.SetSocketOption(System.Net.Sockets.SocketOptionLevel.IP,
                    System.Net.Sockets.SocketOptionName.MulticastInterface, yerel.GetAddressBytes());
                u.Client.SetSocketOption(System.Net.Sockets.SocketOptionLevel.IP,
                    System.Net.Sockets.SocketOptionName.MulticastTimeToLive, 255);
                soketler.Add(u);
            }
            catch { }
        }
        // Cevabı herkese (çoklu yayın) gönderen cihazlar için 5353'ü de dinle. İlk seferde Windows
        // "ağ erişimine izin ver" diye sorabilir; izin verilmezse yukarıdaki doğrudan cevap yolu yine çalışır.
        try
        {
            var dinle = new System.Net.Sockets.UdpClient();
            dinle.Client.SetSocketOption(System.Net.Sockets.SocketOptionLevel.Socket,
                System.Net.Sockets.SocketOptionName.ReuseAddress, true);
            dinle.Client.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 5353));
            dinle.MulticastLoopback = false;   // kendi sorularımızı geri duymayalım
            foreach (var yerel in YerelAdresler()) try { dinle.JoinMulticastGroup(grup.Address, yerel); } catch { }
            soketler.Add(dinle);
        }
        catch { }
        Action<IEnumerable<KeyValuePair<string, ushort>>> gonder = sorular =>
        {
            var paket = MdnsSorgu(sorular);
            foreach (var u in soketler) try { u.Send(paket, paket.Length, grup); } catch { }
        };
        var hizmetler = new List<KeyValuePair<string, ushort>> {
            new KeyValuePair<string, ushort>("_adb-tls-connect._tcp.local", 12),
            new KeyValuePair<string, ushort>("_adb-tls-pairing._tcp.local", 12) };
        string ekHizmet = Environment.GetEnvironmentVariable("TVYIAC_MDNS_DENE");   // sorun giderme: başka hizmeti de sor
        if (!string.IsNullOrEmpty(ekHizmet))
            foreach (var h in ekHizmet.Split(',')) hizmetler.Add(new KeyValuePair<string, ushort>(h.Trim(), 12));
        int paketSayisi = 0;
        gonder(hizmetler);
        var bitis = DateTime.Now.AddMilliseconds(sureMs);
        bool ikinci = false, srvSoruldu = false;
        while (DateTime.Now < bitis)
        {
            foreach (var u in soketler)
            {
                try
                {
                    while (u.Available > 0)
                    {
                        System.Net.IPEndPoint k = null;
                        var d = u.Receive(ref k);
                        paketSayisi++;
                        MdnsCoz(d, k.Address.ToString(), ptr, srv, a, kaynak);
                    }
                }
                catch { }
            }
            double kalan = (bitis - DateTime.Now).TotalMilliseconds;
            if (!ikinci && kalan < sureMs * 0.66) { ikinci = true; gonder(hizmetler); }
            // Yalnız PTR gelip SRV gelmediyse örnek adlarını ayrıca sor.
            if (!srvSoruldu && kalan < sureMs * 0.4)
            {
                srvSoruldu = true;
                var eksik = ptr.Where(p => !srv.ContainsKey(p)).ToList();
                if (eksik.Count > 0) gonder(eksik.Select(p => new KeyValuePair<string, ushort>(p, 33)));
            }
            Thread.Sleep(40);
        }
        foreach (var u in soketler) try { u.Close(); } catch { }
        SonMdnsPaket = paketSayisi;
        SonMdnsHizmet = string.Join(", ", ptr.ToArray());
        Iz("mdns ham: soket=" + soketler.Count + " paket=" + paketSayisi + " ptr=[" + string.Join("; ", ptr.ToArray()) +
           "] srv=" + srv.Count + " a=" + a.Count);
        foreach (var s in srv)
        {
            string ornek = s.Key;
            bool esleme = ornek.IndexOf("._adb-tls-pairing.", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!esleme && ornek.IndexOf("._adb-tls-connect.", StringComparison.OrdinalIgnoreCase) < 0) continue;
            string ip;
            if (!a.TryGetValue(s.Value.Value, out ip)) kaynak.TryGetValue(ornek, out ip);
            if (string.IsNullOrEmpty(ip)) continue;
            var m = Regex.Match(ornek, @"^adb-(.+)-[^-.]+\._adb", RegexOptions.IgnoreCase);
            var kayit = new MdnsKayit { Ip = ip, Kapi = s.Value.Key, Esleme = esleme, Ornek = ornek, Seri = m.Success ? m.Groups[1].Value : "" };
            if (!sonuc.Any(x => x.Adres == kayit.Adres && x.Esleme == kayit.Esleme)) sonuc.Add(kayit);
        }
        Iz("mdns: " + string.Join(", ", sonuc.Select(x => (x.Esleme ? "esle " : "bag ") + x.Adres + " " + x.Seri).ToArray()));
        return sonuc;
    }

    static byte[] MdnsSorgu(IEnumerable<KeyValuePair<string, ushort>> sorular)
    {
        var ms = new MemoryStream();
        var liste = sorular.ToList();
        ms.Write(new byte[] { 0, 0, 0, 0, 0, (byte)liste.Count, 0, 0, 0, 0, 0, 0 }, 0, 12);
        foreach (var q in liste)
        {
            foreach (var parca in q.Key.TrimEnd('.').Split('.'))
            {
                var b = Encoding.UTF8.GetBytes(parca);
                ms.WriteByte((byte)b.Length); ms.Write(b, 0, b.Length);
            }
            ms.WriteByte(0);
            ms.WriteByte((byte)(q.Value >> 8)); ms.WriteByte((byte)q.Value);
            ms.WriteByte(0x80); ms.WriteByte(0x01);   // IN, cevabı doğrudan bana (QU)
        }
        return ms.ToArray();
    }

    static string MdnsAd(byte[] d, ref int i)
    {
        var parcalar = new List<string>();
        int don = -1, guvenlik = 0;
        while (i < d.Length && guvenlik++ < 64)
        {
            int n = d[i];
            if (n == 0) { i++; break; }
            if ((n & 0xC0) == 0xC0)
            {
                int hedef = ((n & 0x3F) << 8) | d[i + 1];
                if (don < 0) don = i + 2;
                i = hedef;
                continue;
            }
            parcalar.Add(Encoding.UTF8.GetString(d, i + 1, n));
            i += n + 1;
        }
        if (don >= 0) i = don;
        return string.Join(".", parcalar.ToArray());
    }

    static void MdnsCoz(byte[] d, string kaynakIp, HashSet<string> ptr, Dictionary<string, KeyValuePair<int, string>> srv,
                        Dictionary<string, string> a, Dictionary<string, string> kaynak)
    {
        try
        {
            if (d.Length < 12) return;
            int qd = (d[4] << 8) | d[5];
            int kayitSayisi = ((d[6] << 8) | d[7]) + ((d[8] << 8) | d[9]) + ((d[10] << 8) | d[11]);
            int i = 12;
            for (int q = 0; q < qd; q++) { MdnsAd(d, ref i); i += 4; }
            for (int r = 0; r < kayitSayisi && i < d.Length; r++)
            {
                string ad = MdnsAd(d, ref i);
                int tur = (d[i] << 8) | d[i + 1];
                int uzunluk = (d[i + 8] << 8) | d[i + 9];
                int veri = i + 10;
                if (tur == 12)
                {
                    int j = veri; string ornek = MdnsAd(d, ref j);
                    if (ornek.IndexOf("._tcp.", StringComparison.OrdinalIgnoreCase) >= 0 && !ad.StartsWith("_services."))
                    { ptr.Add(ornek); kaynak[ornek] = kaynakIp; }
                }
                else if (tur == 33)
                {
                    int port = (d[veri + 4] << 8) | d[veri + 5];
                    int j = veri + 6; string hedef = MdnsAd(d, ref j);
                    srv[ad] = new KeyValuePair<int, string>(port, hedef);
                    kaynak[ad] = kaynakIp;
                }
                else if (tur == 1 && uzunluk == 4)
                    a[ad] = d[veri] + "." + d[veri + 1] + "." + d[veri + 2] + "." + d[veri + 3];
                i = veri + uzunluk;
            }
        }
        catch { }
    }

    class KurulumFormu : Form
    {
        readonly string scr;
        readonly TextBox ipKutu = new TextBox();
        readonly Label durum = new Label();
        readonly Button dugme = new Button();
        readonly ListBox liste = new ListBox();
        readonly Button tara = new Button();
        readonly Button eslestir = new Button();
        Cihaz sonuc;
        string Adb { get { return AdbYolu(scr); } }

        public KurulumFormu(string scr)
        {
            this.scr = scr;
            Text = UygulamaAdi + " " + Application.ProductVersion.Substring(0, 3) + " - Cihaz ekle";
            Font = new Font("Segoe UI", 10f);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(620, 610);
            Icon = UygulamaSimgesi();

            var bilgi = new Label();
            bilgi.SetBounds(16, 12, 588, 200);
            bilgi.Text =
                "TV, tablet ya da telefonda bir kez yapılacaklar:\n\n" +
                "1. Geliştirici modu: Ayarlar > Hakkında (TV'de: Cihaz Tercihleri > Hakkında) >\n" +
                "    \"Yapı numarası\" satırına 7 kez basın.\n" +
                "2. Geliştirici seçenekleri içinde açın:\n" +
                "    • USB hata ayıklama\n" +
                "    • Kablosuz hata ayıklama  (TV'lerde: Ağ üzerinden hata ayıklama)\n" +
                "3. Cihaz bu bilgisayarla aynı ağda (aynı modemde) olsun.\n\n" +
                "Cihazlar aşağıda kendiliğinden listelenir. Seçip \"Bağlan\"a basın.";
            Controls.Add(bilgi);

            tara.Text = "Ağı yeniden tara"; tara.SetBounds(16, 214, 160, 32);
            tara.Click += (s, e) => Tara();
            Controls.Add(tara);
            var listeEtiket = new Label(); listeEtiket.Text = "Bulunan cihazlar:"; listeEtiket.SetBounds(190, 214, 300, 32);
            listeEtiket.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(listeEtiket);
            liste.SetBounds(16, 252, 588, 130);
            liste.SelectedIndexChanged += (s, e) =>
            {
                var b = liste.SelectedItem as Bulunan;
                if (b != null) ipKutu.Text = b.Adres;
            };
            liste.DoubleClick += (s, e) => { if (liste.SelectedItem is Bulunan) Baglan(); };
            Controls.Add(liste);

            var ipEtiket = new Label(); ipEtiket.Text = "Cihazın adresi:"; ipEtiket.SetBounds(16, 394, 140, 28);
            ipEtiket.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(ipEtiket);
            ipKutu.SetBounds(160, 394, 280, 28);
            Controls.Add(ipKutu);
            dugme.Text = "Bağlan"; dugme.SetBounds(452, 392, 152, 32);
            dugme.Click += (s, e) => Baglan();
            Controls.Add(dugme);
            AcceptButton = dugme;

            eslestir.Text = "Listede yok mu? Eşleştirme kodu ile eşleştir...";
            eslestir.SetBounds(16, 432, 360, 30);
            eslestir.Click += (s, e) => Eslestir(null);
            Controls.Add(eslestir);

            var agBilgi = new Button(); agBilgi.Text = "Ağ bilgisi (kopyala)..."; agBilgi.SetBounds(388, 432, 216, 30);
            agBilgi.Click += (s, e) => AgBilgisiGoster();
            Controls.Add(agBilgi);

            durum.SetBounds(16, 472, 470, 128);
            Controls.Add(durum);

            var yardim = new Button(); yardim.Text = "Yardım"; yardim.SetBounds(496, 568, 108, 30);
            yardim.Click += (s, e) => YardimGoster();
            Controls.Add(yardim);

            Shown += (s, e) => Tara();   // açılır açılmaz ağı tara
        }

        public Cihaz Goster() { ShowDialog(); return sonuc; }

        void Durum(string m)
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke((MethodInvoker)(() => durum.Text = m)); else durum.Text = m;
        }

        // Ağ bilgisini bir pencerede gösterir ve panoya kopyalar (sorun olursa yardım isteyene göndermek için).
        void AgBilgisiGoster()
        {
            Cursor = Cursors.WaitCursor;
            string metin = AgBilgisi(Adb);
            Cursor = Cursors.Default;
            var f = new Form();
            f.Text = UygulamaAdi + " - Ağ bilgisi"; f.Font = Font; f.Icon = Icon;
            f.StartPosition = FormStartPosition.CenterParent; f.ClientSize = new Size(640, 420);
            f.MinimizeBox = false;
            var l = new Label(); l.SetBounds(12, 8, 616, 44);
            l.Text = "Telefon/tabletteki \"Kablosuz hata ayıklama\" ekranında yazan adres, aşağıdaki bu bilgisayar adresiyle " +
                     "aynı başlangıca sahip olmalı (ör. ikisi de " + OnEk() + "...). Bu bilgi panoya kopyalandı.";
            f.Controls.Add(l);
            var k = new TextBox(); k.Multiline = true; k.ReadOnly = true; k.ScrollBars = ScrollBars.Both; k.WordWrap = false;
            k.Font = new Font("Consolas", 9.5f); k.SetBounds(12, 56, 616, 312); k.Text = metin.Replace("\n", "\r\n").Replace("\r\r", "\r");
            k.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            f.Controls.Add(k);
            var kop = new Button(); kop.Text = "Yeniden kopyala"; kop.SetBounds(400, 378, 130, 32);
            kop.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            kop.Click += (s, e) => { try { Clipboard.SetText(metin); } catch { } };
            f.Controls.Add(kop);
            var kapat = new Button(); kapat.Text = "Kapat"; kapat.DialogResult = DialogResult.OK; kapat.SetBounds(538, 378, 90, 32);
            kapat.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            f.Controls.Add(kapat); f.AcceptButton = kapat; f.CancelButton = kapat;
            try { Clipboard.SetText(metin); } catch { }
            f.ShowDialog(this);
        }

        // Bu bilgisayarın ağ başlangıcı, ör. "192.168.1." (birden fazla ağ varsa " ya da " ile).
        static string OnEk()
        {
            var l = YerelAdresler().Select(a => { var b = a.GetAddressBytes(); return b[0] + "." + b[1] + "." + b[2] + "."; }).Distinct().ToArray();
            return l.Length == 0 ? "?" : string.Join(" ya da ", l);
        }

        void Tara()
        {
            tara.Enabled = false; dugme.Enabled = false;
            liste.Items.Clear();
            Durum("Ağ taranıyor...");
            var t = new Thread(() =>
            {
                var bulunan = CihazlariBul(Adb, Durum);
                if (IsDisposed) return;
                BeginInvoke((MethodInvoker)(() =>
                {
                    foreach (var b in bulunan) liste.Items.Add(b);
                    tara.Enabled = true; dugme.Enabled = true;
                    if (bulunan.Count == 0)
                        Durum("Ağda cihaz bulunamadı. Cihaz açık mı, aynı ağda mı? Geliştirici seçeneklerinde\n\"USB hata ayıklama\" ve \"Kablosuz / Ağ üzerinden hata ayıklama\" açık mı?\n" +
                              "Cihazın Kablosuz hata ayıklama ekranındaki adres " + OnEk() + " ile başlamıyorsa cihaz başka ağda.\n" +
                              "Telefon ve tabletlerde önce \"eşleştirme kodu ile eşleştir\" gerekir.\nAdresi biliyorsanız elle yazıp \"Bağlan\"a basın.");
                    else
                    {
                        liste.SelectedIndex = 0;
                        Durum(bulunan.Count + " cihaz bulundu. Cihazınızı seçip \"Bağlan\"a basın.\n" +
                              "Cihaz ekranında izin sorusu çıkarsa \"Her zaman izin ver\"i işaretleyip Tamam deyin.\n" +
                              "\"Eşleştirme gerekiyor\" yazan cihazda program 6 haneli eşleme kodunu sorar.");
                    }
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        // Ağdaki Android cihazları bulur: 5555 kapısı açık olanlar (TV'ler, "Ağ üzerinden hata ayıklama")
        // ve adb mdns ile duyurulanlar (telefon/tablet "Kablosuz hata ayıklama", eşleştirilmiş).
        public static List<Bulunan> CihazlariBul(string adb, Action<string> durum)
        {
            Iz("cihazlari bul");
            var adresler = new List<string>();
            int kapi = 5555;   // sorun giderme: TVYIAC_KAPI ile başka kapı denenebilir
            int.TryParse(Environment.GetEnvironmentVariable("TVYIAC_KAPI") ?? "", out kapi);
            if (kapi <= 0) kapi = 5555;
            // 5555 taraması ile kablosuz hata ayıklama duyurularını (mDNS) aynı anda topla.
            List<string> acik = null; List<MdnsKayit> mdns = null;
            var t1 = new Thread(() => { acik = AgTara(kapi); });
            var t2 = new Thread(() => { mdns = MdnsAra(3000); });
            t1.Start(); t2.Start(); t1.Join(); t2.Join();
            foreach (var ip in acik) adresler.Add(ip + ":" + kapi);
            var mdnsSeri = new Dictionary<string, string>();   // bağlanma adresi -> seri
            foreach (var k in mdns.Where(x => !x.Esleme))
                if (!adresler.Any(x => x.Split(':')[0] == k.Ip)) { adresler.Add(k.Adres); mdnsSeri[k.Adres] = k.Seri; }
            string o;
            Calistir(adb, "mdns services", 8000, out o);   // adb'nin kendi dinleyicisi (izni varsa)
            foreach (Match m in Regex.Matches(o, @"adb-(\S+?)-\S+\s+_adb-tls-connect\._tcp\.?\s+(\d+\.\d+\.\d+\.\d+:\d+)"))
            {
                string a = m.Groups[2].Value;
                if (!adresler.Any(x => x.Split(':')[0] == a.Split(':')[0])) { adresler.Add(a); mdnsSeri[a] = m.Groups[1].Value; }
            }
            SonTaramaOzet = DateTime.Now.ToString("HH:mm") + ", " + kapi + " kapısı açık: " + acik.Count +
                (acik.Count > 0 ? " (" + string.Join(", ", acik.ToArray()) + ")" : "") +
                ", aday adresler: " + string.Join(", ", adresler.ToArray());
            durum(adresler.Count + " cihaz bulundu, adları okunuyor...");
            var sonuc = new Bulunan[adresler.Count];
            var isler = adresler.Select((a, i) => new Thread(() =>
            {
                var b = Tani(adb, a);
                string seri;
                if (b == null && mdnsSeri.TryGetValue(a, out seri))
                    // Kablosuz hata ayıklama açık ama bu bilgisayarla henüz eşleşmemiş (telefon/tablet ilk sefer).
                    b = new Bulunan { Adres = a, Seri = seri, Eslesmeli = true, Tur = "Cihaz",
                                      Ad = "Telefon / tablet / TV - eşleştirme gerekiyor" };
                sonuc[i] = b;
            })).ToList();
            foreach (var t in isler) { t.IsBackground = true; t.Start(); }
            foreach (var t in isler) t.Join(30000);
            return sonuc.Where(x => x != null).ToList();
        }

        // Cihaza bağlanıp türünü (TV / tablet / telefon), markasını, modelini ve seri numarasını okur.
        static Bulunan Tani(string adb, string adres)
        {
            string o;
            Calistir(adb, "connect " + adres, 8000, out o);
            // Yalnız gerçekten Android hata ayıklama cevabı verenler: adb listesinde "device" ya da "unauthorized".
            Calistir(adb, "devices", 8000, out o);
            var satir = o.Replace("\r", "").Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith(adres + "\t") || x.StartsWith(adres + " "));
            if (satir == null || !(satir.EndsWith("device") || satir.EndsWith("unauthorized")))
            {
                Calistir(adb, "disconnect " + adres, 5000, out o);
                return null;
            }
            Calistir(adb, "-s " + adres + " shell \"getprop ro.product.manufacturer; getprop ro.product.model; getprop ro.build.characteristics; getprop ro.serialno\"", 8000, out o);
            var s = o.Replace("\r", "").Split('\n').Select(x => x.Trim()).ToArray();
            var b = new Bulunan { Adres = adres, Seri = "" };
            if (s.Length < 4 || o.Contains("unauthorized") || o.Contains("error:") || o.Contains("offline"))
            {
                b.Ad = "Android cihaz - cihazda izin bekliyor"; b.Tur = "Cihaz";
                return b;
            }
            string marka = s[0], model = s[1], ozellik = s[2].ToLowerInvariant();
            b.Seri = s[3]; b.Izinli = true;
            b.Tur = ozellik.Contains("tv") ? "TV" : ozellik.Contains("tablet") ? "Tablet" : "Telefon";
            string ad = model;
            if (marka != "" && !model.ToLower().Contains(marka.ToLower())) ad = marka + " " + model;
            b.Ad = b.Tur + " - " + ad;
            return b;
        }

        // Bilgisayarın bağlı olduğu gerçek ağlarda (her biri en çok /24) kapısı açık cihazları bulur.
        // Tüm bağlantı denemeleri aynı anda başlatılır, ~1,5 sn sonra açık olanlar alınır.
        static List<string> AgTara(int kapi)
        {
            var hedefler = new HashSet<string>();
            var kendim = new HashSet<string>();
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback ||
                    ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Tunnel) continue;
                string tanim = (ni.Description + " " + ni.Name).ToLowerInvariant();
                Iz("kart: " + tanim);
                if (tanim.Contains("hyper-v") || tanim.Contains("vethernet") || tanim.Contains("virtual") ||
                    tanim.Contains("vmware") || tanim.Contains("virtualbox") || tanim.Contains("wsl") ||
                    tanim.Contains("tailscale") || tanim.Contains("zerotier") || tanim.Contains("vpn")) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    var b = ua.Address.GetAddressBytes();
                    if (b[0] == 169 && b[1] == 254) continue;   // adres alamamış bağdaştırıcı
                    kendim.Add(ua.Address.ToString());
                    for (int i = 1; i < 255; i++) hedefler.Add(b[0] + "." + b[1] + "." + b[2] + "." + i);
                }
            }
            Iz("tarama: " + hedefler.Count + " adres");
            var denemeler = new List<KeyValuePair<string, System.Net.Sockets.TcpClient>>();
            var sonuclar = new List<IAsyncResult>();
            foreach (var ip in hedefler.Where(h => !kendim.Contains(h)))
            {
                try
                {
                    var c = new System.Net.Sockets.TcpClient();
                    sonuclar.Add(c.BeginConnect(ip, kapi, null, null));
                    denemeler.Add(new KeyValuePair<string, System.Net.Sockets.TcpClient>(ip, c));
                }
                catch { }
            }
            Thread.Sleep(1500);
            var acik = new List<string>();
            for (int i = 0; i < denemeler.Count; i++)
            {
                try
                {   // EndConnect çağrılmadan TcpClient.Connected false kalır; hata varsa istisna atar.
                    if (sonuclar[i].IsCompleted) { denemeler[i].Value.EndConnect(sonuclar[i]); acik.Add(denemeler[i].Key); }
                }
                catch { }
                try { denemeler[i].Value.Close(); } catch { }
            }
            Iz("tarama bitti, acik: " + string.Join(", ", acik.ToArray()));
            return acik.OrderBy(x => new Version(x)).ToList();
        }

        // Android 11+ "Kablosuz hata ayıklama": cihazda "Cihazı eşleme koduyla eşle"de görünen adres ve kod.
        // Android 11+ "Kablosuz hata ayıklama" eşleştirmesi. Kullanıcı yalnız 6 haneli kodu yazar;
        // eşleme adresi/kapısı cihazın mDNS duyurusundan bulunur (bulunamazsa elle sorulur).
        // b: listeden seçilen cihaz (null ise ağdaki ilk eşleme ekranı açık cihaz).
        void Eslestir(Bulunan b = null)
        {
            string kod = Sor("Cihazda: Ayarlar > Geliştirici seçenekleri > Kablosuz hata ayıklama >\n" +
                             "\"Cihazı eşleme koduyla eşle\"ye dokunun.\n\nEkranda çıkan 6 haneli kodu buraya yazın:");
            if (string.IsNullOrEmpty(kod)) return;
            eslestir.Enabled = false; dugme.Enabled = false; tara.Enabled = false;
            Durum("Cihazın eşleme ekranı ağda aranıyor...");
            string hedefIp = b != null ? b.Ip : null;
            var t = new Thread(() =>
            {
                MdnsKayit e = null;
                for (int i = 0; i < 4 && e == null; i++)
                    e = MdnsAra(2500).FirstOrDefault(x => x.Esleme && (hedefIp == null || x.Ip == hedefIp));
                string esleAdres = e != null ? e.Adres : null;
                if (esleAdres == null)
                {   // Duyuru gelmedi: adresi kullanıcıya sor (eşleme ekranında, kodun altında yazar).
                    // Sık hata: ana ekrandaki bağlanma adresini yazmak -> "protocol fault". Onu kabul etme.
                    string uyari = "";
                    while (true)
                    {
                        string onceki = esleAdres;
                        Invoke((MethodInvoker)(() =>
                        {
                            esleAdres = Sor(uyari + "Telefondaki \"Cihazı eşleme koduyla eşle\" penceresinde, 6 haneli KODUN ALTINDA\n" +
                                            "yazan IP adresi ve bağlantı noktasını yazın (örnek 192.168.1.50:37215).\n" +
                                            "Kablosuz hata ayıklama ana ekranındaki adres DEĞİL; o pencereyi kapatmayın.",
                                            onceki ?? (hedefIp != null ? hedefIp + ":" : ""));
                        }));
                        if (string.IsNullOrEmpty(esleAdres)) { Bitti(false, "Eşleştirme iptal edildi.", null); return; }
                        esleAdres = esleAdres.Replace(" ", "");
                        if (!Regex.IsMatch(esleAdres, @"^\d+\.\d+\.\d+\.\d+:\d+$"))
                        { uyari = "Adres 192.168.1.50:37215 biçiminde olmalı (iki noktadan sonra sayı).\n\n"; continue; }
                        if (b != null && esleAdres == b.Adres)
                        { uyari = "Bu, cihazın BAĞLANMA adresi; eşleştirme adresi farklıdır (son sayılar başka).\n\n"; continue; }
                        break;
                    }
                }
                string o;
                Durum("Eşleştiriliyor (" + esleAdres + ")...");
                Calistir(Adb, "pair " + esleAdres + " " + kod, 20000, out o);
                if (!o.Contains("Successfully paired"))
                {
                    Bitti(false, "Eşleştirilemedi (" + esleAdres + "): " + Son(o, 160).Trim() + "\n" +
                              (o.Contains("protocol fault")
                                ? "Bu adres eşleştirme adresi değil ya da eşleme penceresi kapanmış. Telefonda \"Cihazı eşleme koduyla eşle\"yi\n" +
                                  "yeniden açın; YENİ kodu ve kodun altındaki adresi kullanın."
                                : "Kod cihazda göründüğü gibi mi? Kod, eşleme penceresi kapanınca geçersiz olur."), null);
                    return;
                }
                // Bağlanma kapısı eşleme kapısından farklıdır: duyurudan bul.
                Durum("Eşleştirildi. Bağlanma adresi aranıyor...");
                string ip = esleAdres.Split(':')[0];
                string baglanti = b != null && b.Ip == ip ? b.Adres : null;
                for (int i = 0; i < 4 && baglanti == null; i++)
                {
                    var k = MdnsAra(2500).FirstOrDefault(x => !x.Esleme && x.Ip == ip);
                    if (k != null) baglanti = k.Adres;
                }
                if (baglanti == null)
                    Invoke((MethodInvoker)(() =>
                    {
                        baglanti = Sor("Eşleştirildi. Cihazın Kablosuz hata ayıklama ekranındaki\n\"IP adresi ve bağlantı noktası\"nı yazın (örnek " + ip + ":41235):", ip + ":");
                    }));
                Bitti(true, null, baglanti);
            });
            t.IsBackground = true;
            t.Start();
        }

        void Bitti(bool ok, string mesaj, string baglanti)
        {
            BeginInvoke((MethodInvoker)(() =>
            {
                eslestir.Enabled = true; dugme.Enabled = true; tara.Enabled = true;
                if (!ok) { Durum(mesaj); return; }
                if (!string.IsNullOrEmpty(baglanti)) { ipKutu.Text = baglanti; Baglan(); }
                else Tara();
            }));
        }

        string Sor(string soru, string varsayilan = "")
        {
            var f = new Form();
            f.Text = UygulamaAdi; f.Font = Font; f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false; f.MinimizeBox = false; f.StartPosition = FormStartPosition.CenterParent;
            // Metnin satır sayısına göre yükseklik (uzun açıklamalar kesilmesin).
            int y = Math.Max(100, TextRenderer.MeasureText(soru, Font, new Size(556, 0), TextFormatFlags.WordBreak).Height + 12);
            f.ClientSize = new Size(580, y + 90);
            var l = new Label(); l.Text = soru; l.SetBounds(12, 10, 556, y); f.Controls.Add(l);
            var k = new TextBox(); k.Text = varsayilan; k.SetBounds(12, y + 14, 556, 28); f.Controls.Add(k);
            var tm = new Button(); tm.Text = "Tamam"; tm.DialogResult = DialogResult.OK; tm.SetBounds(376, y + 50, 92, 30); f.Controls.Add(tm);
            var ip = new Button(); ip.Text = "Vazgeç"; ip.DialogResult = DialogResult.Cancel; ip.SetBounds(476, y + 50, 92, 30); f.Controls.Add(ip);
            f.Shown += (s, e) => { k.Focus(); k.SelectionStart = k.Text.Length; };
            f.AcceptButton = tm; f.CancelButton = ip;
            return f.ShowDialog(this) == DialogResult.OK ? k.Text.Trim() : null;
        }

        void Baglan()
        {
            var secili = liste.SelectedItem as Bulunan;
            if (secili != null && secili.Eslesmeli && secili.Adres == ipKutu.Text.Trim()) { Eslestir(secili); return; }
            string ip = ipKutu.Text.Trim();
            System.Net.IPAddress tmp;
            if (ip == "" || !System.Net.IPAddress.TryParse(ip.Split(':')[0], out tmp))
            { Durum("Geçerli bir IP adresi yazın, örneğin 192.168.1.50"); return; }
            string hedef = ip.Contains(":") ? ip : ip + ":5555";
            dugme.Enabled = false; ipKutu.Enabled = false; tara.Enabled = false;
            Durum("Bağlanılıyor...");
            var t = new Thread(() =>
            {
                string o;
                Calistir(Adb, "connect " + hedef, 20000, out o);
                string son = "";
                for (int i = 0; i < 45; i++)   // izin için en çok ~90 sn bekle
                {
                    Calistir(Adb, "devices", 10000, out o);
                    var satir = o.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith(hedef));
                    son = satir ?? "";
                    if (son.EndsWith("\tdevice") || son.EndsWith(" device")) break;
                    if (son.Contains("unauthorized"))
                        Durum("Cihazın ekranına bakın: \"USB hata ayıklamaya izin verilsin mi?\" sorusunda\n\"Her zaman izin ver\"i işaretleyip Tamam'a basın. Bekleniyor...");
                    else if (son == "")
                    { Calistir(Adb, "connect " + hedef, 20000, out o); Durum("Cihaz bulunamadı, yeniden deneniyor... (" + Son(o, 120) + ")"); }
                    Thread.Sleep(2000);
                }
                Bulunan bilgi = son.EndsWith("device") ? Tani(Adb, hedef) : null;
                BeginInvoke((MethodInvoker)(() =>
                {
                    if (bilgi != null && bilgi.Izinli)
                    {
                        // Ad öner: TV / Tablet / Telefon; aynı türden ikincisi varsa sayı ekle.
                        var mevcut = CihazlariOku();
                        var ayni = mevcut.FirstOrDefault(c => bilgi.Seri != "" && c.Seri == bilgi.Seri);
                        string oneri = ayni != null ? ayni.Ad : bilgi.Tur;
                        for (int n = 2; ayni == null && mevcut.Any(c => c.Ad.Equals(oneri, StringComparison.OrdinalIgnoreCase)); n++)
                            oneri = bilgi.Tur + " " + n;
                        string ad = Sor("Bağlandı: " + bilgi.Ad.Substring(bilgi.Ad.IndexOf(" - ") + 3) +
                                        "\n\nBu cihazın adı ne olsun? (Masaüstündeki simgenin adı olur.)", oneri);
                        if (string.IsNullOrEmpty(ad)) ad = oneri;
                        sonuc = new Cihaz { Ad = ad, Adres = hedef, Seri = bilgi.Seri };
                        CihazKaydet(sonuc);
                        KisayollariKur(sonuc);
                        MessageBox.Show(this, "Hazır. Masaüstüne \"" + ad + " - Aç\" simgesi kondu.\n\n" +
                            "• Pencerenin içine tıklayınca fare cihaza geçer.\n" +
                            "• Fareyi Windows'a geri almak için sol Alt tuşuna bir kez basın.\n" +
                            "• Pencereyi aşağı indirince saatin yanına iner.\n" +
                            "• Başka cihaz eklemek için: Başlat > \"" + UygulamaAdi + " - Cihaz ekle\".",
                            UygulamaAdi, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        Close();
                    }
                    else
                    {
                        Durum("Bağlanılamadı. Cihaz açık mı, aynı ağda mı, hata ayıklama ayarları açık mı?\nTelefon/tablette önce \"eşleştirme kodu ile eşleştir\"i deneyin.");
                        dugme.Enabled = true; ipKutu.Enabled = true; tara.Enabled = true;
                    }
                }));
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}

// TV'yi Aç — Android TV'yi Windows bilgisayardan yönetme.
// Tek dosya: ilk açılışta kurulum (scrcpy, TV adresi, kısayollar), sonra TV ekranını açar.
// Pencere aşağı indirilince sistem tepsisine iner. Hiçbir konsol penceresi açmaz.
// Derleme: windows\derle.ps1 (Windows'un kendi C# derleyicisiyle, ek kurulum gerekmez).
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("TV'yi Aç")]
[assembly: AssemblyProduct("Android TV'yi PC'den yönetme")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

static class Program
{
    const string PencereBasligi = "Android TV";
    const string Ayarlar = "--no-audio --max-size=1024 --video-bit-rate=3M --max-fps=30 --mouse=uhid";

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

    // scrcpy'nin TV penceresini bulur (gizliyken de). pid verilirse yalnız o süreçte arar.
    // FindWindow bazı oturumlarda pencereyi göremiyor; EnumWindows görüyor.
    static IntPtr TvPenceresi(int pid)
    {
        var pidler = pid > 0 ? new[] { pid } : Process.GetProcessesByName("scrcpy").Select(x => x.Id).ToArray();
        IntPtr bulunan = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            uint wp; GetWindowThreadProcessId(h, out wp);
            if (!pidler.Contains((int)wp)) return true;
            var sb = new StringBuilder(64); GetWindowText(h, sb, 64);
            if (sb.ToString() != PencereBasligi) return true;
            bulunan = h; return false;
        }, IntPtr.Zero);
        return bulunan;
    }

    static readonly string AyarKlasoru = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TVyiAc");
    static string TvDosyasi { get { return Path.Combine(AyarKlasoru, "tv.txt"); } }

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool ilk;
        using (var kilit = new Mutex(true, "Local\\TVyiAc-Uygulama", out ilk))
        {
            if (!ilk)
            {   // Zaten açık: gizli pencereyi geri getir.
                IntPtr h = TvPenceresi(0);
                if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); }
                return;
            }
            if (!args.Contains("--guncelleme-yok") && Guncelle(kilit)) return;
            string scr = ScrcpyBul() ?? ScrcpyKur();
            if (scr == null) return;
            bool kurulum = args.Contains("--kur") || IpOku() == "";
            if (kurulum && !new KurulumFormu(scr, IpOku()).Goster()) return;
            while (true)
            {
                var sonuc = new TvOturumu(scr, IpOku()).Calistir();
                if (sonuc) return;
                // Bağlanamadı: adresi değiştirmeyi öner.
                if (!new KurulumFormu(scr, IpOku()).Goster()) return;
            }
        }
    }

    // ---------- kendini güncelleme ----------
    const string Depo = "mehmet44yuce-png/android-tv-pc-kontrol";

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
            var etiket = System.Text.RegularExpressions.Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)\"");
            var adres = System.Text.RegularExpressions.Regex.Match(json,
                "\"browser_download_url\"\\s*:\\s*\"(https://[^\"]+/TVyiAc\\.exe)\"");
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

    // ---------- ayar ----------
    public static string IpOku()
    {
        try { return File.Exists(TvDosyasi) ? (File.ReadAllLines(TvDosyasi).Select(x => x.Trim()).FirstOrDefault(x => x != "") ?? "") : ""; }
        catch { return ""; }
    }
    public static void IpYaz(string ip)
    {
        Directory.CreateDirectory(AyarKlasoru);
        File.WriteAllText(TvDosyasi, ip.Trim() + Environment.NewLine);
    }
    public static string Hedef(string ip) { return ip.Contains(":") ? ip : ip + ":5555"; }

    // ---------- scrcpy ----------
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
            "TV'ye bağlanmak için ücretsiz ve açık kaynak \"scrcpy\" programı gerekiyor.\n\nŞimdi kurulsun mu? (İnternet gerekir, 1-2 dakika sürer.)",
            "TV'yi Aç", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (cevap != DialogResult.Yes) return null;
        string winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                     "Microsoft", "WindowsApps", "winget.exe");
        if (!File.Exists(winget)) winget = "winget.exe";
        string cikti = "";
        int kod = -1;
        Bekle("scrcpy kuruluyor, lütfen bekleyin...", delegate
        {
            kod = Calistir(winget, "install --id Genymobile.scrcpy -e --silent --accept-source-agreements --accept-package-agreements --disable-interactivity", 600000, out cikti);
        });
        string scr = ScrcpyBul();
        if (scr == null)
            MessageBox.Show("scrcpy kurulamadı.\n\nElle kurmak için: https://github.com/Genymobile/scrcpy/releases\n" +
                            "İndirdiğiniz ZIP'i bu programın yanında \"scrcpy\" adlı klasöre açın.\n\n" + Son(cikti, 600),
                            "TV'yi Aç", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return scr;
    }

    // Konsol programını gizli çalıştırır, çıktısını toplar.
    public static int Calistir(string dosya, string arg, int zamanAsimiMs, out string cikti)
    {
        var sb = new StringBuilder();
        try
        {
            var psi = new ProcessStartInfo(dosya, arg);
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            using (var p = Process.Start(psi))
            {
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                p.BeginOutputReadLine(); p.BeginErrorReadLine();
                if (!p.WaitForExit(zamanAsimiMs)) { try { p.Kill(); } catch { } cikti = sb.ToString(); return -1; }
                p.WaitForExit();
                cikti = sb.ToString();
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
        f.Text = "TV'yi Aç"; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.ControlBox = false;
        f.StartPosition = FormStartPosition.CenterScreen; f.ClientSize = new Size(360, 80); f.Font = new Font("Segoe UI", 10f);
        var l = new Label(); l.Text = mesaj; l.Dock = DockStyle.Fill; l.TextAlign = ContentAlignment.MiddleCenter;
        f.Controls.Add(l);
        var t = new Thread(() => { try { is_(); } finally { f.BeginInvoke((MethodInvoker)f.Close); } });
        f.Shown += (s, e) => t.Start();
        Application.Run(f);
    }

    // ---------- kısayollar ----------
    public static void KisayollariKur(string scr)
    {
        string exe = Application.ExecutablePath;
        string ikon = exe + ",0";
        Kisayol(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "TV'yi Aç.lnk"), exe, "", ikon);
        string programlar = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        Kisayol(Path.Combine(programlar, "TV'yi Aç.lnk"), exe, "", ikon);
        Kisayol(Path.Combine(programlar, "TV'yi Aç - Ayarlar.lnk"), exe, "--kur", ikon);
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
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, l, new object[] { "Android TV ekranını bu bilgisayarda açar" });
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        }
        catch { }
    }

    // ---------- TV penceresi + sistem tepsisi ----------
    class TvOturumu
    {
        readonly string scr, ip;
        Process p;
        IntPtr hwnd = IntPtr.Zero;
        NotifyIcon ikon;
        System.Windows.Forms.Timer zaman;
        readonly StringBuilder cikti = new StringBuilder();
        bool basarili, uyarildi;
        DateTime baslangic;

        public TvOturumu(string scr, string ip) { this.scr = scr; this.ip = ip; }

        // true: pencere açıldı ve kullanıcı kapattı. false: bağlanamadı.
        public bool Calistir()
        {
            var psi = new ProcessStartInfo(scr, "--tcpip=" + Hedef(ip) + " " + Ayarlar + " --window-title=\"" + PencereBasligi + "\"");
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            psi.WorkingDirectory = Path.GetDirectoryName(scr);
            p = Process.Start(psi);
            p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (cikti) cikti.AppendLine(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (cikti) cikti.AppendLine(e.Data); };
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            baslangic = DateTime.Now;

            ikon = new NotifyIcon();
            try { ikon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { ikon.Icon = SystemIcons.Application; }
            ikon.Text = "TV'yi Aç - bağlanıyor...";
            ikon.Visible = true;
            var menu = new ContextMenuStrip();
            menu.Items.Add("TV'yi göster", null, (s, e) => Goster());
            menu.Items.Add("TV'yi kapat", null, (s, e) => Kapat());
            ikon.ContextMenuStrip = menu;
            ikon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Goster(); };

            zaman = new System.Windows.Forms.Timer();
            zaman.Interval = 300;
            zaman.Tick += Tik;
            zaman.Start();
            Application.Run();

            zaman.Stop(); ikon.Visible = false; ikon.Dispose();
            if (!basarili)
            {
                string metin;
                lock (cikti) metin = cikti.ToString();
                var c = MessageBox.Show("TV'ye bağlanılamadı (" + Hedef(ip) + ").\n\n" +
                    "• TV açık ve bu bilgisayarla aynı ağda mı?\n" +
                    "• TV'de \"Ağ üzerinden hata ayıklama\" açık mı?\n" +
                    "• TV ekranında izin sorusu çıktıysa \"Her zaman izin ver\" deyin.\n\n" +
                    "TV adresini değiştirmek ister misiniz?\n\n" + Son(metin, 400),
                    "TV'yi Aç", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                return c != DialogResult.Yes;   // Hayır: çık (true = döngüyü bitir)
            }
            return true;
        }

        void Tik(object s, EventArgs e)
        {
            if (hwnd == IntPtr.Zero)
            {
                IntPtr h = p.HasExited ? IntPtr.Zero : TvPenceresi(p.Id);
                if (h != IntPtr.Zero && IsWindowVisible(h))
                {
                    hwnd = h; basarili = true;
                    ikon.Text = "TV'yi Aç - tıklayınca açılır";
                    // Fare geçişini hatırlat, sonra simgeyi gizle (yalnız tepsiye inince görünür).
                    ikon.ShowBalloonTip(6000, "TV'yi Aç",
                        "TV penceresine tıklayınca fare TV'ye geçer.\nFareyi Windows'a geri almak için sol Alt tuşuna bir kez basın.",
                        ToolTipIcon.Info);
                    var gizle = new System.Windows.Forms.Timer();
                    gizle.Interval = 7000;
                    gizle.Tick += (s2, e2) => { gizle.Stop(); gizle.Dispose(); if (IsWindowVisible(hwnd)) ikon.Visible = false; };
                    gizle.Start();
                }
                else if (p.HasExited || (DateTime.Now - baslangic).TotalSeconds > 60)
                {
                    if (!p.HasExited) try { p.Kill(); } catch { }
                    Application.ExitThread();
                }
                return;
            }
            if (p.HasExited || !IsWindow(hwnd)) { Application.ExitThread(); return; }
            bool gorunur = IsWindowVisible(hwnd);
            if (gorunur && IsIconic(hwnd))
            {
                ShowWindow(hwnd, 0);   // görev çubuğundan kalkar
                ikon.Visible = true;
                if (!uyarildi)
                {
                    uyarildi = true;
                    ikon.ShowBalloonTip(2500, "TV", "TV burada. Açmak için simgeye tıklayın.", ToolTipIcon.None);
                }
            }
        }

        void Goster()
        {
            if (hwnd == IntPtr.Zero) return;
            ShowWindow(hwnd, 9); SetForegroundWindow(hwnd);
            ikon.Visible = false;
        }

        void Kapat()
        {
            if (hwnd != IntPtr.Zero) PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);   // WM_CLOSE
            else if (!p.HasExited) try { p.Kill(); } catch { }
        }
    }

    // ---------- ilk kurulum penceresi ----------
    class KurulumFormu : Form
    {
        readonly string scr;
        readonly TextBox ipKutu = new TextBox();
        readonly Label durum = new Label();
        readonly Button dugme = new Button();
        bool tamam;

        public KurulumFormu(string scr, string eskiIp)
        {
            this.scr = scr;
            Text = "TV'yi Aç " + Application.ProductVersion.Substring(0, 3) + " - Kurulum";
            Font = new Font("Segoe UI", 10f);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 400);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var bilgi = new Label();
            bilgi.SetBounds(16, 12, 528, 210);
            bilgi.Text =
                "TV'de bir kez yapılacaklar:\n\n" +
                "1. Ayarlar > Cihaz Tercihleri > Hakkında > \"Yapı\" satırına 7 kez basın.\n" +
                "2. Ayarlar > Cihaz Tercihleri > Geliştirici seçenekleri:\n" +
                "    \"USB hata ayıklama\" ve \"Ağ üzerinden hata ayıklama\" açık olsun.\n" +
                "3. TV'nin IP adresini bulun: Ayarlar > Ağ ve İnternet > bağlı ağ.\n\n" +
                "Sonra adresi aşağıya yazıp \"Bağlan\"a basın. TV ekranında izin sorusu\n" +
                "çıkınca \"Her zaman izin ver\"i işaretleyip Tamam deyin.";
            Controls.Add(bilgi);

            var ipEtiket = new Label(); ipEtiket.Text = "TV'nin IP adresi:"; ipEtiket.SetBounds(16, 236, 140, 28);
            ipEtiket.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(ipEtiket);
            ipKutu.SetBounds(160, 236, 220, 28); ipKutu.Text = eskiIp ?? "";
            Controls.Add(ipKutu);
            dugme.Text = "Bağlan"; dugme.SetBounds(392, 234, 152, 32);
            dugme.Click += (s, e) => Baglan();
            Controls.Add(dugme);
            AcceptButton = dugme;

            durum.SetBounds(16, 280, 528, 108);
            Controls.Add(durum);
        }

        public bool Goster() { ShowDialog(); return tamam; }

        void Durum(string m) { if (InvokeRequired) BeginInvoke((MethodInvoker)(() => durum.Text = m)); else durum.Text = m; }

        void Baglan()
        {
            string ip = ipKutu.Text.Trim();
            System.Net.IPAddress tmp;
            if (ip == "" || !System.Net.IPAddress.TryParse(ip.Split(':')[0], out tmp))
            { Durum("Geçerli bir IP adresi yazın, örneğin 192.168.1.50"); return; }
            dugme.Enabled = false; ipKutu.Enabled = false;
            Durum("TV'ye bağlanılıyor...");
            string adb = Path.Combine(Path.GetDirectoryName(scr), "adb.exe");
            if (!File.Exists(adb)) adb = "adb.exe";
            string hedef = Hedef(ip);
            var t = new Thread(() =>
            {
                string o;
                Calistir(adb, "connect " + hedef, 20000, out o);
                string son = "";
                for (int i = 0; i < 45; i++)   // izin için en çok ~90 sn bekle
                {
                    Calistir(adb, "devices", 10000, out o);
                    var satir = o.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith(hedef));
                    son = satir ?? "";
                    if (son.EndsWith("\tdevice") || son.EndsWith(" device")) break;
                    if (son.Contains("unauthorized"))
                        Durum("TV ekranına bakın: \"USB hata ayıklamaya izin verilsin mi?\" sorusunda\n\"Her zaman izin ver\"i işaretleyip Tamam'a basın. Bekleniyor...");
                    else if (son == "")
                    { Calistir(adb, "connect " + hedef, 20000, out o); Durum("TV bulunamadı, yeniden deneniyor... (" + Son(o, 120) + ")"); }
                    Thread.Sleep(2000);
                }
                BeginInvoke((MethodInvoker)(() =>
                {
                    if (son.EndsWith("device"))
                    {
                        IpYaz(ip);
                        KisayollariKur(scr);
                        tamam = true;
                        MessageBox.Show(this, "Bağlandı. Masaüstüne \"TV'yi Aç\" simgesi kondu.\n\n" +
                            "• Pencerenin içine tıklayınca fare TV'ye geçer.\n" +
                            "• Fareyi bilgisayara geri almak için sol Alt tuşuna bir kez basın.\n" +
                            "• Pencereyi aşağı indirince saatin yanına iner.",
                            "TV'yi Aç", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        Close();
                    }
                    else
                    {
                        Durum("Bağlanılamadı. TV açık mı, aynı ağda mı, \"Ağ üzerinden hata ayıklama\" açık mı?\nAdresi kontrol edip yeniden \"Bağlan\"a basın.");
                        dugme.Enabled = true; ipKutu.Enabled = true;
                    }
                }));
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}

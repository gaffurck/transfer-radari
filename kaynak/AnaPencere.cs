using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace TransferRadari
{
    class AnaPencere : Form
    {
        // Gerçek bir siteye ait olamayacak ayrılmış bir ad; arayüz dosyaları buradan açılır.
        const string YerelSunucu = "radar.example";

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr pencere, int ozellik, ref int deger, int boyut);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr pencere, int komut);

        readonly string arayuzKlasoru;
        string tema;
        WebView2 goruntu;
        bool hazir;

        public bool GercektenKapat { get; set; }
        public event Action<Dictionary<string, object>> MesajGeldi;
        public event Action Gizlendi;
        public event Action TarayiciKapandi;

        public WebView2 Goruntu { get { return goruntu; } }

#if DENEME
        public bool SessizAc;
        protected override bool ShowWithoutActivation { get { return SessizAc; } }
#endif

        public AnaPencere(string arayuzKlasoru, Icon simge, PencereYeri yer, string tema)
        {
            this.arayuzKlasoru = arayuzKlasoru;
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Transfer Radarı";
            Icon = simge;
            MinimumSize = new Size(400, 520);
            GoruntuKur();
            TemaAyarla(tema);
            Yerlestir(yer);
        }

        void GoruntuKur()
        {
            goruntu = new WebView2();
            goruntu.DefaultBackgroundColor = BackColor;
            goruntu.Dock = DockStyle.Fill;
            Controls.Add(goruntu);
        }

        // "acik", "koyu" ya da boş: Windows'un ayarı neyse o. Renkler stil.css'te, prefers-color-scheme'e bağlı.
        public void TemaAyarla(string yeni)
        {
            tema = yeni;
            bool koyu = tema == "koyu" || (tema != "acik" && WindowsKoyu());
            BackColor = koyu ? Color.FromArgb(15, 21, 18) : Color.FromArgb(245, 247, 243);     // sayfa çizilene kadar görünen renk
            goruntu.DefaultBackgroundColor = BackColor;
            if (goruntu.CoreWebView2 == null) return;
            goruntu.CoreWebView2.Profile.PreferredColorScheme = tema == "koyu" ? CoreWebView2PreferredColorScheme.Dark
                : tema == "acik" ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Auto;
        }

        static bool WindowsKoyu()
        {
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return v is int && (int)v == 0;
        }

        void Yerlestir(PencereYeri yer)
        {
            if (yer != null)
            {
                var alan = new Rectangle(yer.x, yer.y, yer.en, yer.boy);
                bool ekranda = Screen.AllScreens.Any(e =>
                {
                    Rectangle kesisim = Rectangle.Intersect(e.WorkingArea, alan);
                    return kesisim.Width > 200 && kesisim.Height > 100;
                });
                if (ekranda)
                {
                    StartPosition = FormStartPosition.Manual;
                    Bounds = alan;
                    if (yer.buyuk) WindowState = FormWindowState.Maximized;
                    return;
                }
            }
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1120, 820);
        }

        public PencereYeri Yer()
        {
            Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            return new PencereYeri { x = r.X, y = r.Y, en = r.Width, boy = r.Height, buyuk = WindowState == FormWindowState.Maximized };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Başlık çubuğu arayüzdeki saha yeşiliyle birleşsin (Windows 11; eskiler yok sayar).
            int koyu = 1, renk = 0x26350F, yazi = 0xF2F7F4;
            DwmSetWindowAttribute(Handle, 20, ref koyu, 4);
            DwmSetWindowAttribute(Handle, 35, ref renk, 4);
            DwmSetWindowAttribute(Handle, 36, ref yazi, 4);
        }

        public async Task HazirlaAsync(CoreWebView2Environment ortam)
        {
            if (hazir) return;
            hazir = true;
            WebView2 bu = goruntu;
            try
            {
                CoreWebView2ControllerOptions secenek = ortam.CreateCoreWebView2ControllerOptions();
                secenek.ProfileName = "arayuz";
                await bu.EnsureCoreWebView2Async(ortam, secenek);
            }
            catch
            {
                hazir = false;      // pencere bir daha açılınca yeniden denensin
                throw;
            }

            CoreWebView2 c = bu.CoreWebView2;
            c.ProcessFailed += (s, e) =>
            {
                Gunluk.Yaz("Arayüz durdu (" + e.ProcessFailedKind + ")");
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) c.Reload();
                if (e.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited) return;
                BeginInvoke(new Action(() =>
                {
                    bu.Dispose();
                    GoruntuKur();
                    hazir = false;
                    if (TarayiciKapandi != null) TarayiciKapandi();
                }));
            };
            TemaAyarla(tema);
            c.Settings.AreDevToolsEnabled = false;
            c.Settings.AreDefaultContextMenusEnabled = false;
            c.Settings.IsStatusBarEnabled = false;
            c.Settings.IsZoomControlEnabled = true;
            c.Settings.AreHostObjectsAllowed = false;
            c.SetVirtualHostNameToFolderMapping(YerelSunucu, arayuzKlasoru, CoreWebView2HostResourceAccessKind.DenyCors);
            c.NavigationStarting += (s, e) =>
            {
                if (!e.Uri.StartsWith("https://" + YerelSunucu + "/", StringComparison.Ordinal)) e.Cancel = true;
            };
            c.NewWindowRequested += (s, e) =>
            {
                // Orta tuşla ya da Ctrl ile tıklanan bağlantı da normal tarayıcıda açılsın.
                e.Handled = true;
                if (MesajGeldi != null) MesajGeldi(new Dictionary<string, object> { { "tip", "ac" }, { "adres", e.Uri } });
            };
            c.DocumentTitleChanged += (s, e) => { Text = c.DocumentTitle; };    // görev çubuğunda "(3) Transfer Radarı"
            c.WebMessageReceived += (s, e) =>
            {
                // WebView2 bu olaydaki hataları sessizce yutuyor; en azından günlüğe düşsün.
                try
                {
                    var mesaj = Json.Coz(e.WebMessageAsJson) as Dictionary<string, object>;
                    if (mesaj != null && MesajGeldi != null) MesajGeldi(mesaj);
                }
                catch (Exception ex)
                {
                    Gunluk.Hata("arayüz mesajı " + Yazi.Kisalt(e.WebMessageAsJson, 200), ex);
                }
            };
            c.Navigate("https://" + YerelSunucu + "/index.html");
        }

        public void Gonder(object mesaj)
        {
            if (goruntu.CoreWebView2 != null) goruntu.CoreWebView2.PostWebMessageAsJson(Json.Yaz(mesaj));
        }

        public void OneGetir()
        {
            const int EskiHaline = 9;       // küçültülmeden önce tam ekransa yine tam ekran olur
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, EskiHaline);
#if DENEME
            if (SessizAc) return;
#endif
            // Windows öndeki programın odağını almaya izin vermezse pencere yine de en üstte görünsün.
            TopMost = true;
            TopMost = false;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Çarpıya basınca haberler gelmeye devam etsin; tamamen kapatmak için saatin yanındaki simge var.
            if (!GercektenKapat && e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
                Hide();
                if (Gizlendi != null) Gizlendi();
                return;
            }
            base.OnFormClosing(e);
        }
    }
}

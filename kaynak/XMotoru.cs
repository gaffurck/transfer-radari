using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace TransferRadari
{
    class GirisGerekliException : Exception
    {
        public GirisGerekliException() : base("X giriş istiyor") { }
    }

    class SinirException : Exception
    {
        public SinirException() : base("istek sınırı") { }
    }

    // Ekranın dışında duran, görev çubuğunda ve Alt+Tab'da görünmeyen tarayıcı penceresi.
    class MotorPenceresi : Form
    {
        public readonly WebView2 Goruntu = new WebView2();

        public MotorPenceresi()
        {
            Text = "Transfer Radarı - X okuyucu";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-12000, -12000);
            Size = new Size(1100, 1000);
            Goruntu.Dock = DockStyle.Fill;
            Controls.Add(Goruntu);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                const int AracPenceresi = 0x80, Etkinlesmez = 0x08000000;
                CreateParams p = base.CreateParams;
                p.ExStyle |= AracPenceresi | Etkinlesmez;
                return p;
            }
        }
    }

    // Muhabirlerin X'teki herkese açık profil sayfalarını bir ziyaretçi gibi, hesaba girmeden sırayla açar;
    // sayfanın indirdiği son tweetleri okur ve işi bitince sayfayı kapatır.
    // X girişsiz göstermeyi keserse durum "giris" olur ve kullanıcıdan X'e girmesi istenir; okuma biçimi değişmez.
    class XMotoru
    {
        public const string Profil = "x";
        const string BosSayfa = "about:blank";
        const int SayfaBekleme = 15000;
        const int SinirKodu = 429;

        static readonly Regex Sorgu = new Regex(@"/graphql/[^/]+/(\w+)", RegexOptions.Compiled);
        static readonly Regex ZamanTuneli = new Regex(@"/graphql/[^/]+/\w*(?:Timeline|Tweets)", RegexOptions.Compiled);
        static readonly Regex GirisSayfasi = new Regex(@"^https://(?:x|twitter)\.com/(?:login|i/flow/|i/jf/onboarding|account/access)", RegexOptions.Compiled);

        readonly Func<Task<CoreWebView2Environment>> ortamAl;
        readonly XPayi pay = new XPayi();
        MotorPenceresi pencere;
        XSonuc yakalanan = new XSonuc();
        TaskCompletionSource<bool> ilkYanit = new TaskCompletionSource<bool>();
        int sonKod;
        int ustUsteHata;
        bool sayfaAcildi;       // bu turda X'in sayfası açılabildi; açılamadıysa sorun internette

        public string Durum { get; private set; }     // baglaniyor, calisiyor, hata, giris
        public string Mesaj { get; private set; }
        public long SonKontrol { get; private set; }
        public long SonrakiTur { get; private set; }
        public bool Mesgul { get; private set; }
        public List<string> Okunamayan { get; private set; }     // son turda yalnız kendi sayfası okunamayan muhabirler
        public event Action TarayiciKapandi;

        public XMotoru(Func<Task<CoreWebView2Environment>> ortamAl)
        {
            this.ortamAl = ortamAl;
            Durum = "baglaniyor";
            Okunamayan = new List<string>();
        }

        // X'in payı dolana kadar "Şimdi yenile" de bekler.
        bool sinirda;
        public void HemenBak() { if (!sinirda) SonrakiTur = 0; }

        // Süren tur yeni eklenen muhabiri görmez; o bitince hemen bir tur daha atılır.
        bool birTurDaha;
        public void ListeDegisti()
        {
            birTurDaha = Mesgul;
            HemenBak();
        }

        public void YenidenBaglan()
        {
            Durum = "baglaniyor";
            Mesaj = null;
            sinirda = false;
            ustUsteHata = 0;
            SonrakiTur = 0;
        }

        public static async Task<bool> OturumVarAsync(CoreWebView2 tarayici)
        {
            List<CoreWebView2Cookie> cerezler = await tarayici.CookieManager.GetCookiesAsync("https://x.com");
            return cerezler.Any(c => c.Name == "auth_token");
        }

        public async Task TurAsync(List<Muhabir> muhabirler, int aralikDakika, bool girisli, Action<Muhabir, XSonuc> geldi)
        {
            if (Mesgul) return;
            Mesgul = true;
            int basarili = 0, girisIsteyen = 0;
            var okunamayan = new List<string>();
            sinirda = false;
            sayfaAcildi = false;
            pay.TurBasladi();
            try
            {
                await HazirlaAsync();
                foreach (Muhabir m in muhabirler.ToList())
                {
                    XSonuc sonuc = null;
                    try
                    {
                        sonuc = await OkuAsync("https://x.com/" + m.kullanici);
                    }
                    catch (GirisGerekliException)
                    {
                        girisIsteyen++;
                    }
                    catch (SinirException)
                    {
                        sinirda = true;
                    }
                    catch (Exception ex)
                    {
                        // Süren bir kesinti her turda günlüğü doldurmasın.
                        if (ustUsteHata == 0 && !Okunamayan.Contains(m.Anahtar())) Gunluk.Hata("X profili (" + m.kullanici + ")", ex);
                    }
                    if (sonuc != null)
                    {
                        basarili++;
                        geldi(m, sonuc);
                        continue;
                    }
                    okunamayan.Add(m.Anahtar());
                    // İnternet yoksa ya da X giriş istiyorsa kalanları deneme. Yalnız o hesap kapandıysa sıradakine geç.
                    bool hepsiKapali = !sayfaAcildi || girisIsteyen >= 2;
                    if (sinirda || (basarili == 0 && okunamayan.Count >= 2 && hepsiKapali)) break;
                }
            }
            catch (Exception ex)
            {
                Gunluk.Hata("X tarayıcısı", ex);
            }
            finally
            {
                // İki tur arasında sayfa açık kalıp işlemciyi ve belleği yormasın.
                if (pencere != null && !pencere.IsDisposed) pencere.Goruntu.CoreWebView2.Navigate(BosSayfa);
                // Sayfalar açılıyor ama tur tur hiç tweet gelmiyorsa da X girişsiz göstermeyi kesmiş demektir.
                bool girisGerek = girisIsteyen > 0 || (sayfaAcildi && !girisli && ustUsteHata >= 2);
                DurumuBelirle(basarili, okunamayan, girisGerek, aralikDakika);
                Mesgul = false;
#if DENEME
                BitenTur++;
#endif
            }
        }

        void DurumuBelirle(int basarili, List<string> okunamayan, bool girisGerek, int aralikDakika)
        {
            Mesaj = null;
            Okunamayan = basarili > 0 && !sinirda ? okunamayan : new List<string>();
            long simdi = Zaman.Simdi;
            long payaGore = pay.SonrakiTur(simdi);
            if (basarili > 0)
            {
                ustUsteHata = 0;
                SonKontrol = simdi;
            }
            else if (!sinirda) ustUsteHata++;

            if (sinirda)
            {
                birTurDaha = false;
                SonrakiTur = payaGore > simdi ? payaGore : simdi + 15 * Zaman.Dakika;
                Durum = "hata";
                Mesaj = "X kısa süreliğine sınır koydu, saat " + DateTime.Now.AddMilliseconds(SonrakiTur - simdi).ToString("HH:mm") + " gibi yeniden bakılacak";
                return;
            }

            int bekle;
            if (basarili > 0)
            {
                Durum = "calisiyor";
                bekle = aralikDakika;
            }
            else if (girisGerek)
            {
                Durum = "giris";
                bekle = 30;
            }
            else if (sayfaAcildi)
            {
                Durum = "hata";
                Mesaj = "Tweetler okunamadı, birazdan yeniden denenecek";
                bekle = Math.Min(30, 1 << Math.Min(ustUsteHata, 5));
            }
            else
            {
                Durum = "hata";
                Mesaj = "X'e ulaşılamadı, internet gelince yeniden bakılacak";
                bekle = 1;
            }
            SonrakiTur = birTurDaha ? simdi : Math.Max(simdi + bekle * Zaman.Dakika, payaGore);
            birTurDaha = false;
        }

        public async Task CikisAsync()
        {
            await HazirlaAsync();
            await pencere.Goruntu.CoreWebView2.Profile.ClearBrowsingDataAsync();
            YenidenBaglan();
        }

        // Tarayıcı çökmüşse bir sonraki profilde yenisi burada kurulur.
        async Task HazirlaAsync()
        {
            if (pencere != null) return;
            var yeni = new MotorPenceresi();
            CoreWebView2Environment ortam;
            try
            {
                yeni.Show();
                ortam = await ortamAl();
                CoreWebView2ControllerOptions secenek = ortam.CreateCoreWebView2ControllerOptions();
                secenek.ProfileName = Profil;
                await yeni.Goruntu.EnsureCoreWebView2Async(ortam, secenek);
            }
            catch
            {
                yeni.Dispose();
                throw;
            }

            CoreWebView2 c = yeni.Goruntu.CoreWebView2;
            c.IsMuted = true;
            c.Settings.IsWebMessageEnabled = false;
            c.Settings.AreHostObjectsAllowed = false;
            c.Settings.AreDefaultScriptDialogsEnabled = false;
            c.NewWindowRequested += (s, e) => { e.Handled = true; };
            c.DownloadStarting += (s, e) => { e.Cancel = true; };
            c.PermissionRequested += (s, e) => { e.State = CoreWebView2PermissionState.Deny; };
            c.WebResourceResponseReceived += YanitGeldi;
            c.NavigationCompleted += (s, e) =>
            {
                if (e.HttpStatusCode == SinirKodu) sonKod = SinirKodu;
                if (e.IsSuccess)
                {
                    if (c.Source != BosSayfa) sayfaAcildi = true;
                    return;
                }
                // İnternet yoksa süre dolana kadar bekleme. İptaller, sıradaki profile geçişin kendisidir.
                if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled
                    && e.WebErrorStatus != CoreWebView2WebErrorStatus.ConnectionAborted) ilkYanit.TrySetResult(false);
            };

            // Bu pencereyi kimse görmüyor: resim, video ve yazı tipi boşuna inmesin.
            foreach (var tur in new[] { CoreWebView2WebResourceContext.Image, CoreWebView2WebResourceContext.Media, CoreWebView2WebResourceContext.Font })
            {
                c.AddWebResourceRequestedFilter("*", tur);
            }
#if DENEME
            if (Sahte != null) c.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
#endif
            c.WebResourceRequested += (s, e) =>
            {
#if DENEME
                if (Sahte != null)
                {
                    e.Response = Sahte.Cevapla(ortam, e.Request.Uri);
                    return;
                }
#endif
                e.Response = ortam.CreateWebResourceResponse(null, 403, "Gerekmiyor", "");
            };

            c.ProcessFailed += (s, e) =>
            {
                Gunluk.Yaz("X tarayıcısı kapandı (" + e.ProcessFailedKind + "), yeniden kurulacak");
                if (pencere == yeni) pencere = null;
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited && TarayiciKapandi != null) TarayiciKapandi();
                ilkYanit.TrySetResult(false);
                if (!yeni.IsDisposed) yeni.BeginInvoke(new Action(yeni.Dispose));
            };
            pencere = yeni;
        }

#if DENEME
        public bool YalnizSayfadan;     // yedek yolu sınamak için veri yanıtlarını yok sayar
        public int BitenTur;
        public SahteX Sahte;

        public async Task<CoreWebView2> TarayiciAsync()
        {
            await HazirlaAsync();
            return pencere.Goruntu.CoreWebView2;
        }
#endif

        async void YanitGeldi(object gonderen, CoreWebView2WebResourceResponseReceivedEventArgs e)
        {
            try
            {
                Match sorgu = Sorgu.Match(e.Request.Uri);
                if (!sorgu.Success || e.Request.Method == "OPTIONS") return;
                PayiYaz(sorgu.Groups[1].Value, e.Response.Headers);

                // Payı dolan istek zaman tüneli olmayabilir: X kişi bilgisini vermezse sayfa tweetleri hiç istemez.
                XSonuc hedef = yakalanan;
                TaskCompletionSource<bool> bekleyen = ilkYanit;
                bool tunel = ZamanTuneli.IsMatch(e.Request.Uri);
                if (e.Response.StatusCode == SinirKodu || (tunel && e.Response.StatusCode != 200))
                {
                    if (sonKod != e.Response.StatusCode) Gunluk.Yaz("X yanıt kodu " + e.Response.StatusCode + " (" + sorgu.Groups[1].Value + ")");
                    sonKod = e.Response.StatusCode;
                    bekleyen.TrySetResult(false);
                    return;
                }
                if (!tunel) return;
#if DENEME
                if (YalnizSayfadan) return;
#endif

                string metin;
                using (Stream akis = await e.Response.GetContentAsync())
                using (var okuyucu = new StreamReader(akis, Encoding.UTF8))
                {
                    metin = await okuyucu.ReadToEndAsync();
                }
                XSonuc bu = await Task.Run(() => XAyristirici.JsonCoz(metin));
                hedef.Ekle(bu);
                if (bu.Haberler.Count > 0) bekleyen.TrySetResult(true);
            }
            catch (Exception ex)
            {
                Gunluk.Hata("X yanıtı okunamadı", ex);
            }
        }

        // Dolum anı X'in saatiyle gelir; bilgisayarın saati yanlış olabileceği için ikisinin farkı da hesaba katılır.
        void PayiYaz(string istek, CoreWebView2HttpResponseHeaders b)
        {
            int kalan;
            long dolum;     // saniye
            DateTimeOffset xSaati;
            if (!b.Contains("x-rate-limit-remaining") || !b.Contains("x-rate-limit-reset") || !b.Contains("date")) return;
            if (!int.TryParse(b.GetHeader("x-rate-limit-remaining"), out kalan) || !long.TryParse(b.GetHeader("x-rate-limit-reset"), out dolum)
                || !DateTimeOffset.TryParse(b.GetHeader("date"), CultureInfo.InvariantCulture, DateTimeStyles.None, out xSaati)) return;
            pay.Harcandi(istek, kalan, dolum * 1000 - Zaman.Ms(xSaati.UtcDateTime) + Zaman.Simdi);
#if DENEME
            Gunluk.Yaz("pay: " + istek + " " + kalan);
#endif
        }

        public async Task<XSonuc> OkuAsync(string adres)
        {
            await HazirlaAsync();
            CoreWebView2 c = pencere.Goruntu.CoreWebView2;
            var sonuc = new XSonuc();
            yakalanan = sonuc;
            sonKod = 0;
            ilkYanit = new TaskCompletionSource<bool>();

            c.Navigate(adres);
            await Task.WhenAny(ilkYanit.Task, Task.Delay(SayfaBekleme));
            if (pencere == null) throw new InvalidOperationException("X tarayıcısı kapandı");
            if (sonuc.Haberler.Count > 0) return sonuc;

            if (sonKod == SinirKodu) throw new SinirException();
            if (GirisSayfasi.IsMatch(c.Source)) throw new GirisGerekliException();
            sonuc.Ekle(XAyristirici.SayfaCoz(await c.ExecuteScriptAsync(SayfaBetigi)));
            if (sonuc.Haberler.Count == 0) throw new TimeoutException("sayfada tweet bulunamadı (kod " + sonKod + ")");
            Gunluk.Yaz("X verisi sayfadan okundu (yedek yol)");
            return sonuc;
        }

        // Yedek yol: veri yanıtı yakalanamaz ya da biçimi değişirse ekrandaki tweetlerin yazısı okunur.
        const string SayfaBetigi = @"
(function () {
  function duz(n) {
    var s = '';
    n.childNodes.forEach(function (c) {
      if (c.nodeType === 3) s += c.nodeValue;
      else if (c.nodeName === 'IMG') s += c.alt || '';
      else if (c.nodeName === 'BR') s += '\n';
      else s += duz(c);
    });
    return s;
  }
  var cikti = [];
  document.querySelectorAll('article').forEach(function (a) {
    var bag = a.querySelector('a[href*=""/status/""]');
    var yol = bag && bag.getAttribute('href').match(/^\/([^\/]+)\/status\/(\d+)/);
    if (!yol) return;
    var metin = a.querySelector('[lang]');
    cikti.push({ no: yol[2], kullanici: yol[1], metin: metin ? duz(metin) : '' });
  });
  return cikti;
})()";
    }

    // X'in kendi giriş sayfasını gösteren pencere; yalnızca X girişsiz okumayı keserse gerekir.
    // Uygulama burada sayfaya betik eklemez, yazılanı okumaz; yalnızca oturumun açılıp açılmadığına bakar.
    class XGirisPenceresi : Form
    {
        readonly WebView2 goruntu = new WebView2();
        readonly Label adres = new Label();
        readonly Timer yokla = new Timer();
        bool bakiliyor;

        public bool Girildi { get; private set; }

        public XGirisPenceresi(Icon simge)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "X'e giriş yap";
            Icon = simge;
            BackColor = Color.FromArgb(15, 53, 38);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.75f);

            var ust = new TableLayoutPanel();
            ust.Dock = DockStyle.Top;
            ust.AutoSize = true;
            ust.Padding = new Padding(16, 10, 16, 12);
            ust.ColumnCount = 1;

            var aciklama = new Label();
            aciklama.AutoSize = true;
            aciklama.ForeColor = Color.FromArgb(244, 247, 242);
            aciklama.Text = "Burası X'in kendi giriş sayfası. Uygulama şifreni okumaz ve kaydetmez.";
            adres.AutoSize = true;
            adres.ForeColor = Color.FromArgb(185, 207, 195);
            adres.Text = "Sayfa açılıyor…";
            ust.Controls.Add(aciklama);
            ust.Controls.Add(adres);

            goruntu.Dock = DockStyle.Fill;
            Controls.Add(goruntu);
            Controls.Add(ust);
            ClientSize = new Size(620, 780);

            yokla.Interval = 1200;
            yokla.Tick += Yokla;
        }

#if DENEME
        public static bool EkranDisinda;
        public WebView2 Goruntu { get { return goruntu; } }
        protected override bool ShowWithoutActivation { get { return EkranDisinda; } }
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (EkranDisinda) Location = new Point(-9000, 0);
        }
#endif

        public async Task AcAsync(CoreWebView2Environment ortam)
        {
            Show();
#if DENEME
            if (!EkranDisinda)
#endif
            Activate();
            CoreWebView2ControllerOptions secenek = ortam.CreateCoreWebView2ControllerOptions();
            secenek.ProfileName = XMotoru.Profil;
            await goruntu.EnsureCoreWebView2Async(ortam, secenek);
            if (IsDisposed) return;

            CoreWebView2 c = goruntu.CoreWebView2;
            c.Settings.IsWebMessageEnabled = false;
            c.Settings.AreHostObjectsAllowed = false;
            c.Settings.IsPasswordAutosaveEnabled = false;
            c.Settings.IsGeneralAutofillEnabled = false;
            c.SourceChanged += (s, e) =>
            {
                Uri u;
                if (Uri.TryCreate(c.Source, UriKind.Absolute, out u)) adres.Text = u.GetLeftPart(UriPartial.Path);
            };
            c.Navigate("https://x.com/i/flow/login");
            yokla.Start();
        }

        async void Yokla(object gonderen, EventArgs e)
        {
            if (bakiliyor || IsDisposed) return;
            bakiliyor = true;
            try
            {
                if (await XMotoru.OturumVarAsync(goruntu.CoreWebView2))
                {
                    yokla.Stop();
                    Girildi = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed) Gunluk.Hata("X oturum kontrolü", ex);
            }
            finally
            {
                bakiliyor = false;
            }
        }

        protected override void Dispose(bool elle)
        {
            if (elle) yokla.Dispose();
            base.Dispose(elle);
        }
    }
}

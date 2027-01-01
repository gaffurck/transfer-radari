#if DENEME
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace TransferRadari
{
    // Yalnızca "derle.ps1 -Deneme" ile derlenir: senaryo dosyasındaki adımları ekran dışında çalıştırır.
    static class Deneme
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr pencere, int mesaj, IntPtr w, IntPtr l);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr pencere, int mesaj, IntPtr w, IntPtr l);

        static string Deger(string[] args, string ad)
        {
            int i = Array.IndexOf(args, ad);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void Hazirla(Secenekler s, string[] args)
        {
            string veri = Deger(args, "--veri");
            if (veri != null)
            {
                Directory.CreateDirectory(veri);
                s.VeriKlasoru = veri;
                s.TarayiciKlasoru = Path.Combine(veri, "tarayici");
                s.TekKopyaAdi = "TransferRadari-" + veri.ToLowerInvariant().Replace('\\', '/');
                Baslangic.Masaustu = veri;      // deneme, gerçek masaüstüne kısayol bırakmasın
            }
            if (Deger(args, "--senaryo") == null) return;
            s.Tepside = true;
            s.Sessiz = true;
        }

        public static void Baslat(Uygulama u, string[] args)
        {
            string senaryo = Deger(args, "--senaryo");
            if (senaryo == null) return;
            string cikti = Deger(args, "--cikti");
            u.Bildirimler.YalnizYaz = true;
            XGirisPenceresi.EkranDisinda = true;
            u.Pencere.SessizAc = true;
            u.Pencere.StartPosition = FormStartPosition.Manual;
            u.Pencere.Location = new Point(-9000, 0);
            u.Pencere.BeginInvoke(new Action(async () =>
            {
                try
                {
                    foreach (string satir in File.ReadAllLines(senaryo, Encoding.UTF8))
                    {
                        if (satir.Trim().Length == 0) continue;
                        await Adim(u, satir.Trim(), s => File.AppendAllText(cikti, s + Environment.NewLine, Encoding.UTF8));
                    }
                }
                catch (Exception ex)
                {
                    File.AppendAllText(cikti, "HATA " + ex + Environment.NewLine, Encoding.UTF8);
                }
                Environment.Exit(0);
            }));
        }

        static async Task ArayuzuBekle(AnaPencere p)
        {
            while (p.Goruntu.CoreWebView2 == null
                || await p.Goruntu.CoreWebView2.ExecuteScriptAsync("typeof d === 'object' && d.hazir") != "true") await Task.Delay(50);
        }

        static async Task Adim(Uygulama u, string satir, Action<string> yaz)
        {
            int bosluk = satir.IndexOf(' ');
            string komut = bosluk < 0 ? satir : satir.Substring(0, bosluk);
            string arg = bosluk < 0 ? "" : satir.Substring(bosluk + 1);
            AnaPencere p = u.Pencere;
            switch (komut)
            {
                case "ac":
                    p.Show();
                    await p.HazirlaAsync(await u.OrtamAl());
                    await ArayuzuBekle(p);
                    break;
                case "bekle":
                    await Task.Delay(int.Parse(arg));
                    break;
                case "turbekle":    // turbekle <n>: X'in n. turu bitene kadar bekler
                    while (u.X.BitenTur < int.Parse(arg)) await Task.Delay(100);
                    await Task.Delay(1500);     // arayüz ve resimler yetişsin
                    break;
                case "oldur":       // gömülü tarayıcının çökmesini taklit eder (yalnız bu denemenin kendi süreci)
                    uint surec = p.Goruntu.CoreWebView2.BrowserProcessId;
                    System.Diagnostics.Process.GetProcessById((int)surec).Kill();
                    yaz("oldur> " + surec);
                    break;
                case "pencere":     // pencere carpi | kapat | cikis | windowskapan | bak
                    const int SistemKomutu = 0x112, Kapat = 0x10, OturumSoru = 0x11, OturumBitti = 0x16, KapatKomutu = 0xF060;
                    if (arg == "carpi") SendMessage(p.Handle, SistemKomutu, (IntPtr)KapatKomutu, IntPtr.Zero);
                    if (arg == "kapat") PostMessage(p.Handle, Kapat, IntPtr.Zero, IntPtr.Zero);
                    if (arg == "cikis") u.CikisSec();
                    if (arg == "windowskapan")
                    {
                        SendMessage(p.Handle, OturumSoru, IntPtr.Zero, IntPtr.Zero);
                        PostMessage(p.Handle, OturumBitti, (IntPtr)1, IntPtr.Zero);
                    }
                    await Task.Delay(800);
                    yaz("pencere " + arg + "> gorunur=" + p.Visible);
                    break;
                case "girispenceresi":      // girispenceresi <ms> <png>: arayüzdeki "X'e giriş yap" düğmesinin açtığı pencere
                    string[] g = arg.Split(' ');
                    await Task.Delay(int.Parse(g[0]));
                    XGirisPenceresi gp = u.GirisPenceresi;
                    yaz("giris penceresi> gorunur=" + gp.Visible + " boyut=" + gp.ClientSize + " adres=" + gp.Goruntu.CoreWebView2.Source);
                    using (var resim = new Bitmap(gp.Width, gp.Height))
                    {
                        gp.DrawToBitmap(resim, new Rectangle(Point.Empty, resim.Size));
                        resim.Save(g[1] + ".cerceve.png");
                    }
                    using (var dosya = File.Create(g[1])) await gp.Goruntu.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, dosya);
                    gp.Close();
                    yaz("giris penceresi kapatildi> girildi=" + gp.Girildi);
                    break;
                case "bildir":      // Windows'a gerçek bir bildirim gönderir ve bildirim merkezine düştü mü bakar
                    u.Bildirimler.YalnizYaz = false;
                    yaz("bildir> Windows kapatmis=" + u.Bildirimler.WindowsKapatmis);
                    u.Bildirimler.Goster(null, "Transfer Radarı denemesi", "Yeni bir transfer haberi düştüğünde böyle görünecek.", arg.Length > 0 ? arg : null, false);
                    await Task.Delay(4000);
                    yaz("bildir> merkezdeki bildirim=" + Windows.UI.Notifications.ToastNotificationManager.History.GetHistory(Bildirimci.UygulamaKimligi).Count);
                    u.Bildirimler.YalnizYaz = true;
                    break;
                case "bildirtik":   // haber şimdi düşmüş gibi gerçek bildirim gösterir; dışarıdan tıklanınca haber açılıyor mu
                case "tikla":
                    if (komut == "tikla") u.TiklaVeGoster(arg);
                    else
                    {
                        u.Bildirimler.YalnizYaz = false;
                        u.SimdiDustu(arg);
                        for (int n = 0; n < 200 && !p.Visible; n++) await Task.Delay(100);
                        u.Bildirimler.YalnizYaz = true;
                        if (!p.Visible)
                        {
                            yaz("bildirtik> tiklama gelmedi");
                            break;
                        }
                    }
                    await ArayuzuBekle(p);
                    await Task.Delay(600);
                    yaz(komut + "> gorunur=" + p.Visible + " vurgulanan=" + await p.Goruntu.CoreWebView2.ExecuteScriptAsync(
                        "(document.querySelector('.vurgula') || { dataset: {} }).dataset.anahtar || null"));
                    break;
                case "boyut":
                    string[] b = arg.Split(' ');
                    p.ClientSize = new Size(int.Parse(b[0]), int.Parse(b[1]));
                    await Task.Delay(400);
                    break;
                case "tema":
                    p.Goruntu.CoreWebView2.Profile.PreferredColorScheme = arg == "acik" ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Dark;
                    await Task.Delay(300);
                    break;
                case "js":
                    yaz("js> " + await p.Goruntu.CoreWebView2.ExecuteScriptAsync(arg));
                    break;
                case "cek":
                    using (var dosya = File.Create(arg)) await p.Goruntu.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, dosya);
                    break;
                case "xbak":    // xbak <adres> <ms> <png>: sayfanın ne gösterdiğine bakar
                    string[] a = arg.Split(' ');
                    CoreWebView2 t = await u.X.TarayiciAsync();
                    var istekler = new System.Collections.Generic.List<string>();
                    EventHandler<CoreWebView2WebResourceResponseReceivedEventArgs> dinle = async (s, e) =>
                    {
                        var ad = System.Text.RegularExpressions.Regex.Match(e.Request.Uri, @"/graphql/[^/]+/(\w+)");
                        if (ad.Success && e.Request.Method != "OPTIONS" && e.Response.StatusCode == 200)
                        {
                            try
                            {
                                using (Stream akis = await e.Response.GetContentAsync())
                                using (var f = File.Create(a[2] + "." + ad.Groups[1].Value + ".json")) akis.CopyTo(f);
                            }
                            catch (Exception ex) { yaz("   govde alinamadi " + ad.Groups[1].Value + ": " + ex.Message); }
                        }
                        if (e.Request.Uri.Contains("graphql") || e.Response.StatusCode >= 400)
                            istekler.Add(e.Response.StatusCode + " " + e.Request.Method + " " + Yazi.Kisalt(e.Request.Uri, 110));
                    };
                    t.WebResourceResponseReceived += dinle;
                    t.Navigate(a[0]);
                    await Task.Delay(int.Parse(a[1]));
                    t.WebResourceResponseReceived -= dinle;
                    yaz("xbak> " + a[0] + " -> " + t.Source + " | " + t.DocumentTitle);
                    foreach (string i in istekler.Distinct().Take(25)) yaz("   " + i);
                    yaz("   tweet dugumu: " + await t.ExecuteScriptAsync("document.querySelectorAll('article').length")
                        + " | metin: " + Yazi.Kisalt(await t.ExecuteScriptAsync("document.body ? document.body.innerText : ''"), 400));
                    File.WriteAllText(a[2] + ".article.html", Json.Coz(await t.ExecuteScriptAsync(
                        "[...document.querySelectorAll('article')].slice(0,3).map(function(n){return n.outerHTML}).join('\\n\\n=====\\n\\n')")) as string, Encoding.UTF8);
                    using (var dosya = File.Create(a[2])) await t.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, dosya);
                    break;
                case "x":
                    string[] x = arg.Split(' ');
                    u.X.YalnizSayfadan = x.Length > 1 && x[1] == "sayfadan";
                    try
                    {
                        XSonuc s = await u.X.OkuAsync(x[0]);
                        yaz("x> " + x[0] + " : " + s.Haberler.Count + " tweet, " + s.Resimler.Count + " profil");
                        foreach (Haber h in s.Haberler.OrderByDescending(h => h.zaman).Take(8))
                        {
                            yaz("   " + new DateTime(1970, 1, 1).AddMilliseconds(h.zaman).ToString("yyyy-MM-dd HH:mm") + " " + h.muhabirler[0]
                                + (h.rtAd != null ? " [RT " + h.rtAd + "]" : "") + (h.alinti != null ? " [alıntı " + h.alinti.ad + "]" : "")
                                + " gorsel=" + h.gorseller.Count + " bag=" + h.baglar.Count + " | " + Yazi.Kisalt(h.metin, 140));
                        }
                        foreach (var r in s.Resimler.Take(8)) yaz("   resim " + r.Key + " " + r.Value);
                    }
                    catch (Exception ex)
                    {
                        yaz("x> " + x[0] + " : " + ex.GetType().Name + ": " + ex.Message);
                    }
                    break;
                default:
                    throw new ArgumentException("bilinmeyen adım: " + komut);
            }
        }
    }
}
#endif

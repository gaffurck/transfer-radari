#if DENEME
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace TransferRadari
{
    // Ağa çıkmayan sahte X. Profil sayfası, gerçeği gibi iki kişi sorgusu ve bir zaman tüneli isteği yapar;
    // her istek türünün 15 dakikalık payı vardır. X'in saati de bu bilgisayarınkinden 7 dakika ileridedir.
    class SahteX
    {
        const string Sayfa = @"<!doctype html><title>Sahte X</title><body><script>(async () => {
            const iste = (ad) => fetch('/i/api/graphql/sahte/' + ad + '?kim=' + location.pathname.slice(1));
            const kisi = await Promise.all([iste('UserByScreenName'), iste('UserByScreenName')]);
            if (kisi.every((y) => y.ok)) await iste('UserOriginalsTimeline');
            else document.body.append('Bir sorun oluştu');
        })()</script>";
        const long SaatFarki = 7 * Zaman.Dakika;

        readonly Dictionary<string, long[]> paylar = new Dictionary<string, long[]>();      // istek türü -> dolum anı, harcanan
        readonly int ilkHarcanan;
        public int Reddedilen;
        public readonly Dictionary<string, List<long>> Okunanlar = new Dictionary<string, List<long>>();

        public SahteX(int ilkHarcanan)
        {
            this.ilkHarcanan = ilkHarcanan;
        }

        public CoreWebView2WebResourceResponse Cevapla(CoreWebView2Environment ortam, string adres)
        {
            var u = new Uri(adres);
            if (u.Host != "x.com" || u.AbsolutePath == "/favicon.ico") return ortam.CreateWebResourceResponse(null, 404, "Yok", "");
            if (!u.AbsolutePath.Contains("/graphql/"))
            {
                Zaman.Kayma += 2500;        // gerçek bir profilin açılması bu kadar sürüyor
                return Yanit(ortam, 200, "text/html; charset=utf-8", Sayfa);
            }

            string istek = u.AbsolutePath.Split('/').Last(), kim = u.Query.Substring("?kim=".Length);
            long[] p;
            if (!paylar.TryGetValue(istek, out p)) paylar[istek] = p = new[] { Zaman.Simdi + 15 * Zaman.Dakika, ilkHarcanan };
            if (Zaman.Simdi >= p[0]) paylar[istek] = p = new[] { Zaman.Simdi + 15 * Zaman.Dakika, 0 };
            int pay = istek == "UserByScreenName" ? 150 : 250;
            bool red = p[1] >= pay;
            if (red) Reddedilen++;
            else p[1]++;
            string sinir = "\r\nx-rate-limit-limit: " + pay + "\r\nx-rate-limit-remaining: " + (pay - p[1]) + "\r\nx-rate-limit-reset: " + ((p[0] + SaatFarki) / 1000)
                + "\r\nDate: " + new DateTime(1970, 1, 1).AddMilliseconds(Zaman.Simdi + SaatFarki).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            if (red) return Yanit(ortam, 429, "text/plain" + sinir, "Rate limit exceeded");
            if (istek != "UserOriginalsTimeline") return Yanit(ortam, 200, "application/json" + sinir, "{}");

            if (!Okunanlar.ContainsKey(kim)) Okunanlar[kim] = new List<long>();
            Okunanlar[kim].Add(Zaman.Simdi);
            return Yanit(ortam, 200, "application/json" + sinir, "{\"tweet_results\":{\"result\":{\"rest_id\":\"2138936989544611841\","
                + "\"core\":{\"user_results\":{\"result\":{\"core\":{\"name\":\"" + kim + "\",\"screen_name\":\"" + kim + "\"}}}},"
                + "\"details\":{\"created_at_ms\":" + Zaman.Simdi + ",\"full_text\":\"Deneme\"}}}}");
        }

        static CoreWebView2WebResourceResponse Yanit(CoreWebView2Environment ortam, int kod, string tur, string govde)
        {
            return ortam.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(govde)), kod, kod == 200 ? "OK" : "Too Many Requests", "Content-Type: " + tur);
        }
    }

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
            s.XKapali = Array.IndexOf(args, "--x-kapali") >= 0;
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
            if (Deger(args, "--saat") != null) u.SaatAraligi = int.Parse(Deger(args, "--saat"));
            if (Deger(args, "--sahte-x") != null) u.X.Sahte = new SahteX(int.Parse(Deger(args, "--sahte-x")));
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
                case "sar":         // sar <dakika>: programın saatini ileri alır
                    Zaman.Kayma += long.Parse(arg) * Zaman.Dakika;
                    break;
                case "dustu":       // dustu <tweet no> <hesap> <metin>: X'ten yeni bir tweet gelmiş gibi
                    string[] t3 = arg.Split(new[] { ' ' }, 3);
                    u.Dustu(new Haber
                    {
                        kimlik = "x:" + t3[0], tur = "x", metin = t3[2], zaman = Zaman.Simdi, baglanti = "https://x.com/" + t3[1] + "/status/" + t3[0],
                        muhabirler = new System.Collections.Generic.List<string> { t3[1].ToLowerInvariant() }
                    });
                    break;
                case "turbekle":    // turbekle <n>: X'in n. turu bitene kadar bekler
                    while (u.X.BitenTur < int.Parse(arg)) await Task.Delay(100);
                    await Task.Delay(1500);     // arayüz ve resimler yetişsin
                    break;
                case "xyasa":       // xyasa <dakika>: o kadar süreyi sahte X'e karşı hızla yaşar (--sahte-x <önceden harcanmış pay>)
                    long bitis = Zaman.Simdi + long.Parse(arg) * Zaman.Dakika;
                    var durumlar = new List<string>();
                    while (Zaman.Simdi < bitis)
                    {
                        int biten = u.X.BitenTur;
                        while (u.X.BitenTur == biten) await Task.Delay(10);
                        string durum = u.X.Durum + (u.X.Mesaj == null ? "" : " (" + u.X.Mesaj + ")");
                        if (durumlar.LastOrDefault() != durum) durumlar.Add(durum);
                        Zaman.Kayma += Math.Max(0, u.X.SonrakiTur - Zaman.Simdi);
                    }
                    double enUzun = u.X.Sahte.Okunanlar.Values.Max(l => l.Zip(l.Skip(1), (onceki, sonraki) => sonraki - onceki).Max()) / (double)Zaman.Dakika;
                    yaz(string.Format(System.Globalization.CultureInfo.InvariantCulture, "xyasa> {0} muhabir, {1} tur, geri çevrilen {2}, aynı muhabire en uzun ara {3:0.0} dk, durumlar: {4}",
                        u.X.Sahte.Okunanlar.Count, u.X.BitenTur, u.X.Sahte.Reddedilen, enUzun, string.Join(" > ", durumlar)));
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
                    p.TemaAyarla(arg);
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

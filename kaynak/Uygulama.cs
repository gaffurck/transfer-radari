using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace TransferRadari
{
    class Uygulama : ApplicationContext
    {
        readonly Secenekler secenekler;
        readonly Depo depo;
        readonly AnaPencere pencere;
        readonly NotifyIcon tepsi;
        readonly ToolStripMenuItem bildirimMenusu;
        readonly Bildirimci bildirimci;
        readonly HaberMotoru siteler = new HaberMotoru();
        readonly XMotoru x;
        readonly HttpClient resimIstemcisi = new HttpClient();
        readonly System.Windows.Forms.Timer saat = new System.Windows.Forms.Timer();
        readonly RegisteredWaitHandle gosterBeklemesi;

        Task<CoreWebView2Environment> ortam;
        XGirisPenceresi girisPenceresi;
        bool arayuzHazir;
        string acilacakHaber;
        bool siteIlkTur;        // ilk dolduruşta bildirim yağmasın
        bool girisUyarildi;
        int sonOkunan;
        int tik;

        Ayarlar Ayar { get { return depo.Ayarlar; } }

#if DENEME
        internal AnaPencere Pencere { get { return pencere; } }
        internal XMotoru X { get { return x; } }
        internal Bildirimci Bildirimler { get { return bildirimci; } }
        internal void TiklaVeGoster(string kimlik) { HaberiGoster(kimlik); }
        internal void SimdiDustu(string kimlik)
        {
            Haber h = depo.Haberler.First(a => a.kimlik == kimlik);
            h.zaman = Zaman.Simdi;
            Bildir(new List<Haber> { h });
        }
        internal void Dustu(Haber h) { Bildir(IceriAl(new List<Haber> { h }, false)); }
        internal int SaatAraligi { set { saat.Interval = value; } }
        internal void CikisSec() { Cik(); }
        internal XGirisPenceresi GirisPenceresi { get { return girisPenceresi; } }
#endif

        public Uygulama(Secenekler secenekler, WaitHandle gosterIstegi)
        {
            this.secenekler = secenekler;
            CoreWebView2Environment.SetLoaderDllFolderPath(secenekler.Bilesenler);     // yalnız bir kez, ilk kullanımdan önce çağrılabilir
            depo = new Depo(secenekler.VeriKlasoru);
            siteIlkTur = !depo.Haberler.Any(h => h.tur == "haber");

            var simge = new Icon(secenekler.Simge);
            pencere = new AnaPencere(Path.Combine(secenekler.Bilesenler, "arayuz"), simge, Ayar.pencere, Ayar.tema);
            pencere.MesajGeldi += ArayuzMesaji;
            pencere.Gizlendi += PencereGizlendi;
            pencere.Activated += (s, e) => pencere.Gonder(new { tip = "odak", etkin = true });
            pencere.Deactivate += (s, e) => Goruldu();
            pencere.FormClosing += (s, e) => { YeriSakla(); depo.Kaydet(); };     // Windows kapanırken son gelenler kaybolmasın
            pencere.FormClosed += (s, e) => Bitir();
            pencere.TarayiciKapandi += () =>
            {
                ortam = null;
                arayuzHazir = false;
                if (pencere.Visible) ArayuzuHazirla();
            };
            IntPtr tutamac = pencere.Handle;    // başka iş parçacıklarından BeginInvoke için pencere hazır olmalı

            bildirimMenusu = new ToolStripMenuItem("Bildirimler", null, (s, e) => AyarDegistir("bildirim", !Ayar.bildirim));
            var menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripMenuItem("Transfer Radarı'nı aç", null, (s, e) => PencereyiGoster()));
            menu.Items.Add(new ToolStripMenuItem("Şimdi yenile", null, (s, e) => Yenile()));
            menu.Items.Add(bildirimMenusu);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Çıkış", null, (s, e) => Cik()));
            menu.Opening += (s, e) => { bildirimMenusu.Checked = Ayar.bildirim; };

            tepsi = new NotifyIcon();
            tepsi.Icon = new Icon(simge, SystemInformation.SmallIconSize);
            tepsi.Text = "Transfer Radarı";
            tepsi.ContextMenuStrip = menu;
            tepsi.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) PencereyiGoster(); };
            tepsi.Visible = !secenekler.Sessiz;

            bildirimci = new Bildirimci(tepsi, SynchronizationContext.Current, secenekler.Simge);
            bildirimci.Tiklandi += HaberiGoster;
            bildirimci.Temizle();

            x = new XMotoru(OrtamAl);
            x.TarayiciKapandi += () => { ortam = null; };
            // Klasör taşındıysa başlangıç kaydı ve masaüstü kısayolu yeni yeri göstersin.
            if (Ayar.baslangictaAc) Baslangic.Ayarla(true, secenekler.Exe);
            if (!secenekler.Sessiz) Baslangic.KisayoluTazele(secenekler.Exe);

            gosterBeklemesi = ThreadPool.RegisterWaitForSingleObject(gosterIstegi,
                (d, zamanAsimi) => pencere.BeginInvoke(new Action(PencereyiGoster)), null, Timeout.Infinite, false);

            saat.Interval = 3000;
            saat.Tick += (s, e) => Tik();
            saat.Start();

            Gunluk.Yaz("Başladı. Muhabir: " + Ayar.muhabirler.Count + ", kayıtlı haber: " + depo.Haberler.Count);
            if (!secenekler.Tepside) PencereyiGoster();
            pencere.BeginInvoke(new Action(Tik));
        }

        internal Task<CoreWebView2Environment> OrtamAl()
        {
            if (ortam == null || ortam.IsFaulted || ortam.IsCanceled)
            {
                // Ekran dışındaki X penceresi "görünmüyor" diye uyutulmasın.
                var o = new CoreWebView2EnvironmentOptions("--disable-features=CalculateNativeWinOcclusion", "tr");
                ortam = CoreWebView2Environment.CreateAsync(null, secenekler.TarayiciKlasoru, o);
            }
            return ortam;
        }

        // ---------------------------------------------------------------- Pencere

        void PencereyiGoster()
        {
            pencere.OneGetir();
            ArayuzuHazirla();
        }

        async void ArayuzuHazirla()
        {
            try
            {
                await pencere.HazirlaAsync(await OrtamAl());
            }
            catch (Exception ex)
            {
                Gunluk.Hata("arayüz açılamadı", ex);
                MessageBox.Show("Transfer Radarı'nın arayüzü açılamadı.\n\nBunun için Windows'taki \"Microsoft Edge WebView2\" gerekiyor. " +
                    "Windows Update'i çalıştırıp yeniden dene.\n\nAyrıntı: " + ex.Message, "Transfer Radarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void YeriSakla()
        {
            if (!arayuzHazir) return;       // pencere hiç açılmadıysa yeri de belli değil
            Ayar.pencere = pencere.Yer();
            depo.AyarDegisti();
        }

        void PencereGizlendi()
        {
            YeriSakla();
            Goruldu();
            depo.Kaydet();
            if (Ayar.tepsiAnlatildi) return;
            Ayar.tepsiAnlatildi = true;
            depo.AyarDegisti();
            bildirimci.Goster(null, "Haberler gelmeye devam edecek",
                "Transfer Radarı arkada çalışıyor. Tamamen kapatmak için saatin yanındaki ^ okuna bas, simgesine sağ tıkla, Çıkış'ı seç.", null, false);
        }

        void Goruldu()
        {
            Ayar.sonGorulme = Zaman.Simdi;
            depo.AyarDegisti();
            pencere.Gonder(new { tip = "odak", etkin = false, sonGorulme = Ayar.sonGorulme });
        }

        void HaberiGoster(string kimlik)
        {
            acilacakHaber = kimlik;
            PencereyiGoster();
            if (arayuzHazir) AcilacagiGonder();
        }

        void AcilacagiGonder()
        {
            if (acilacakHaber != null) pencere.Gonder(new { tip = "goster", kimlik = acilacakHaber });
            acilacakHaber = null;
        }

        void Cik()
        {
            pencere.GercektenKapat = true;
            pencere.Close();
        }

        // Çıkış seçildi ya da Windows kapanıyor: pencere gerçekten kapandıysa program da biter.
        void Bitir()
        {
            saat.Stop();
            gosterBeklemesi.Unregister(null);
            bildirimci.Temizle();
            tepsi.Visible = false;
            Gunluk.Yaz("Kapandı");
            ExitThread();
        }

        // ---------------------------------------------------------------- Turlar

        void Tik()
        {
            if (Ayar.haberSiteleri && !siteler.Mesgul && Zaman.Simdi >= siteler.SonrakiTur) SiteTuru();
            if (!secenekler.XKapali && !x.Mesgul && Zaman.Simdi >= x.SonrakiTur) XTuru();
            if (++tik % 20 == 0)
            {
                depo.Temizle();
                depo.Kaydet();
            }
        }

        void Yenile()
        {
            siteler.HemenBak();
            x.HemenBak();
            Tik();
        }

        async void SiteTuru()
        {
            try
            {
                var yeniler = new List<Haber>();
                Task tur = siteler.TurAsync(Ayar.muhabirler, liste => yeniler.AddRange(IceriAl(liste, siteIlkTur)));
                KaynakDurumuGonder();
                await tur;
                if (yeniler.Count > 0) Gunluk.Yaz("Haber siteleri: " + yeniler.Count + " yeni");
                if (!siteIlkTur) Bildir(yeniler);
                if (siteler.Hata == null) siteIlkTur = false;
                depo.Kaydet();
            }
            catch (Exception ex)
            {
                Gunluk.Hata("haber turu", ex);
            }
            KaynakDurumuGonder();
        }

        async void XTuru()
        {
            try
            {
                // Uygulama düzenli çalışıyorsa yeni tweet bulunduğu an bildirilir. Uzun bir aradan sonraki
                // ilk turda ise biriken tweetler turun sonunda tek bildirimde toplanır.
                bool duzenli = Zaman.Simdi - x.SonKontrol < 20 * Zaman.Dakika;
                var birikenler = new List<Haber>();
                int okunan = 0, yeni = 0;

                Task tur = x.TurAsync(Ayar.muhabirler, Ayar.xAraligi, Ayar.xGirisli, (m, sonuc) =>
                {
                    okunan++;
                    ResimleriGuncelle(sonuc.Resimler);
                    List<Haber> bunlar = IceriAl(sonuc.Haberler.OrderBy(h => h.zaman).ToList(), !m.tanindi);
                    yeni += bunlar.Count;
                    if (!m.tanindi)
                    {
                        m.tanindi = true;
                        depo.AyarDegisti();
                    }
                    else if (duzenli) Bildir(bunlar);
                    else birikenler.AddRange(bunlar);
                });
                KaynakDurumuGonder();
                await tur;

                if (yeni > 0 || okunan != sonOkunan)
                {
                    Gunluk.Yaz("X: " + okunan + "/" + Ayar.muhabirler.Count + " profil okundu, " + yeni + " yeni tweet");
                }
                sonOkunan = okunan;
                Bildir(birikenler);
                depo.Kaydet();

                if (x.Durum != "giris") girisUyarildi = false;
                else if (!girisUyarildi)
                {
                    girisUyarildi = true;
                    bildirimci.Goster(null, "X artık giriş istiyor", "Tweetlerin gelmeye devam etmesi için uygulamadan X'e giriş yap.", null, false);
                }
            }
            catch (Exception ex)
            {
                Gunluk.Hata("X turu", ex);
            }
            KaynakDurumuGonder();
        }

        // ilkDolum: listeyi ilk kez doldururken gelenler arayüzde "yeni" diye işaretlenmez.
        List<Haber> IceriAl(List<Haber> gelen, bool ilkDolum)
        {
            var takip = new HashSet<string>(Ayar.muhabirler.Select(m => m.Anahtar()));
            var yeniler = new List<Haber>();
            var duzeltilenler = new List<Haber>();
            foreach (Haber h in gelen)
            {
                if (h.muhabirler.All(m => !takip.Contains(m))) continue;
                Haber duzeltilen = depo.Duzelt(h);
                if (duzeltilen != null) duzeltilenler.Add(duzeltilen);
                else if (depo.Ekle(h))
                {
                    if (ilkDolum) h.gelis = 0;
                    yeniler.Add(h);
                }
            }
            if (yeniler.Count + duzeltilenler.Count > 0) duzeltilenler = duzeltilenler.Union(depo.KulupleriTamamla()).Except(yeniler).ToList();
            if (duzeltilenler.Count > 0) pencere.Gonder(new { tip = "duzeltilen", haberler = duzeltilenler });
            if (yeniler.Count > 0) pencere.Gonder(new { tip = "yeni", haberler = yeniler });
            return yeniler;
        }

        void Bildir(List<Haber> yeniler)
        {
            if (!Ayar.bildirim || Form.ActiveForm == pencere) return;

            // Haber siteleri aynı tweetleri dakikalar sonra yazdığı için, tweetler gelirken onlardan bildirim gelmez.
            bool xCalisiyor = x.Durum == "calisiyor";
            List<Haber> uygun = yeniler
                .Where(h => h.tur == "x" || (!xCalisiyor && h.grup == h.kimlik))
                .Where(h => h.transfer || !Ayar.yalnizTransferBildir)
                .Where(h => Zaman.Simdi - h.zaman < 3 * Zaman.Saat)
                .OrderBy(h => h.zaman).ToList();
            if (uygun.Count == 0) return;

            if (uygun.Count > 3)
            {
                List<string> adlar = uygun.SelectMany(h => h.muhabirler).Distinct().Select(AdiBul).ToList();
                bildirimci.Goster(uygun.Last().kimlik, uygun.Count + " yeni haber", string.Join(", ", adlar), null, Ayar.bildirimSesi);
                return;
            }
            foreach (Haber h in uygun)
            {
                string kim = AdiBul(h.muhabirler[0]);
                bildirimci.Goster(h.kimlik, h.tur == "x" ? kim : kim + " · " + h.kaynak, Yazi.Kisalt(h.metin, 220),
                    ResimDosyasi(h.muhabirler[0]), Ayar.bildirimSesi && h == uygun[0]);
            }
        }

        string AdiBul(string anahtar)
        {
            Muhabir m = Ayar.muhabirler.FirstOrDefault(a => a.Anahtar() == anahtar);
            return m == null ? "@" + anahtar : m.ad;
        }

        // ---------------------------------------------------------------- Profil resimleri

        string ResimYolu(string anahtar)
        {
            return Path.Combine(secenekler.VeriKlasoru, "resimler", anahtar + ".jpg");
        }

        string ResimDosyasi(string anahtar)
        {
            string yol = ResimYolu(anahtar);
            return File.Exists(yol) ? yol : null;
        }

        internal async void ResimleriGuncelle(Dictionary<string, string> gelen)
        {
            bool degisti = false;
            foreach (Muhabir m in Ayar.muhabirler.ToList())
            {
                string adres;
                if (!gelen.TryGetValue(m.Anahtar(), out adres) || !adres.StartsWith("https://pbs.twimg.com/", StringComparison.Ordinal)) continue;
                adres = Regex.Replace(adres, @"_(?:normal|bigger|mini|x96|400x400)(?=\.\w+$)", "_200x200");
                if (adres == m.resim && ResimDosyasi(m.Anahtar()) != null) continue;
                m.resim = adres;
                degisti = true;
                try
                {
                    byte[] veri = await resimIstemcisi.GetByteArrayAsync(adres);
                    Directory.CreateDirectory(Path.GetDirectoryName(ResimYolu(m.Anahtar())));
                    File.WriteAllBytes(ResimYolu(m.Anahtar()), veri);
                }
                catch (Exception ex)
                {
                    Gunluk.Hata("profil resmi", ex);
                }
            }
            if (!degisti) return;
            depo.AyarDegisti();
            pencere.Gonder(new { tip = "muhabirler", muhabirler = Ayar.muhabirler });
        }

        // ---------------------------------------------------------------- Arayüzle konuşma

        object KaynakX()
        {
            return new { durum = x.Durum, mesaj = x.Mesaj, son = x.SonKontrol, mesgul = x.Mesgul, girisli = Ayar.xGirisli, okunamayan = x.Okunamayan };
        }

        object KaynakSite()
        {
            string durum = !Ayar.haberSiteleri ? "kapali" : siteler.Hata != null ? "hata" : siteler.SonKontrol == 0 ? "baglaniyor" : "calisiyor";
            return new { durum = durum, mesaj = siteler.Hata, son = siteler.SonKontrol, mesgul = siteler.Mesgul };
        }

        void KaynakDurumuGonder()
        {
            pencere.Gonder(new { tip = "kaynak", x = KaynakX(), site = KaynakSite() });
        }

        void HepsiniGonder()
        {
            pencere.Gonder(new
            {
                tip = "durum",
                haberler = depo.Haberler,
                muhabirler = Ayar.muhabirler,
                ayar = Ayar,
                kisayolVar = Baslangic.KisayolVar,
                sonGorulme = Ayar.sonGorulme,
                x = KaynakX(),
                site = KaynakSite()
            });
        }

        void Bilgi(string metin) { pencere.Gonder(new { tip = "bilgi", metin = metin }); }

        void ArayuzMesaji(Dictionary<string, object> m)
        {
            Func<string, object> deger = ad => m.ContainsKey(ad) ? m[ad] : null;
            Func<string, string> yazi = ad => deger(ad) as string;
            switch (yazi("tip"))
            {
                case "hazir":
                    arayuzHazir = true;
                    HepsiniGonder();
                    AcilacagiGonder();
                    break;
                case "ac":
                    Ac(yazi("adres"));
                    break;
                case "yenile":
                    Yenile();
                    break;
                case "xGiris":
                    XGirisiAc();
                    break;
                case "xCikis":
                    XCikisi();
                    break;
                case "ayar":
                    AyarDegistir(yazi("ad"), deger("deger"));
                    break;
                case "muhabirEkle":
                    MuhabirEkle(yazi("ad"), yazi("kullanici"));
                    break;
                case "muhabirSil":
                    MuhabirSil(yazi("kullanici"));
                    break;
                case "kisayol":
                    KisayolKoy();
                    break;
                case "bildirimDene":
                    if (bildirimci.WindowsKapatmis)
                    {
                        Bilgi("Windows'ta bildirimler kapalı. Windows ayarlarında Sistem > Bildirimler'den açabilirsin.");
                        break;
                    }
                    bildirimci.Goster(null, "Bildirimler çalışıyor", "Yeni bir transfer haberi düştüğünde böyle görünecek.", null, Ayar.bildirimSesi);
                    break;
            }
        }

        static void Ac(string adres)
        {
            Uri u;
            if (!Uri.TryCreate(adres, UriKind.Absolute, out u) || (u.Scheme != Uri.UriSchemeHttps && u.Scheme != Uri.UriSchemeHttp)) return;
            try
            {
                Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Gunluk.Hata("bağlantı açılamadı", ex);
            }
        }

        void AyarDegistir(string ad, object deger)
        {
            bool acik = deger is bool && (bool)deger;
            switch (ad)
            {
                case "bildirim": Ayar.bildirim = acik; break;
                case "yalnizTransferBildir": Ayar.yalnizTransferBildir = acik; break;
                case "bildirimSesi": Ayar.bildirimSesi = acik; break;
                case "haberSiteleri":
                    Ayar.haberSiteleri = acik;
                    if (acik) siteler.HemenBak();
                    break;
                case "tema":
                    Ayar.tema = deger as string ?? "";
                    pencere.TemaAyarla(Ayar.tema);
                    break;
                case "baslangictaAc":
                    if (Baslangic.Ayarla(acik, secenekler.Exe)) Ayar.baslangictaAc = acik;
                    else Bilgi("Windows bu ayarı değiştirmeye izin vermedi.");
                    break;
                case "xAraligi":
                    if (deger is int) Ayar.xAraligi = Math.Max(1, Math.Min(30, (int)deger));
                    x.HemenBak();
                    break;
                case "kurulumGoruldu": Ayar.kurulumGoruldu = acik; break;
                default: return;
            }
            depo.AyarDegisti();
            depo.Kaydet();
            AyarGonder();
            KaynakDurumuGonder();
        }

        void AyarGonder() { pencere.Gonder(new { tip = "ayar", ayar = Ayar, kisayolVar = Baslangic.KisayolVar }); }

        void MuhabirEkle(string ad, string kullanici)
        {
            ad = (ad ?? "").Trim();
            // "@ad", "ad" ya da profil sayfasının adresi yapıştırılabilir.
            kullanici = Regex.Replace((kullanici ?? "").Trim(), @"^(?:(?:https?://)?(?:www\.|mobile\.)?(?:x|twitter)\.com/)?@?|[/?].*$", "", RegexOptions.IgnoreCase);
            if (ad.Length < 3 || !Regex.IsMatch(kullanici, @"^[A-Za-z0-9_]{1,15}$"))
            {
                Bilgi("Adı ve X kullanıcı adını kontrol et. Kullanıcı adında yalnızca harf, rakam ve alt çizgi olur.");
                return;
            }
            if (Ayar.muhabirler.Any(m => m.Anahtar() == kullanici.ToLowerInvariant()))
            {
                Bilgi("@" + kullanici + " zaten listede.");
                return;
            }
            Ayar.muhabirler.Add(new Muhabir { ad = ad, kullanici = kullanici, karisik = true, yazimlar = new List<string> { ad } });
            depo.AyarDegisti();
            depo.Kaydet();
            HepsiniGonder();
            Bilgi(ad + " eklendi.");
            siteler.ListeDegisti();
            x.ListeDegisti();
            Tik();
        }

        void MuhabirSil(string kullanici)
        {
            if (kullanici == null || Ayar.muhabirler.Count <= 1) return;
            string anahtar = kullanici.ToLowerInvariant();
            if (Ayar.muhabirler.RemoveAll(m => m.Anahtar() == anahtar) == 0) return;
            depo.MuhabirHaberleriniSil(anahtar);
            depo.AyarDegisti();
            depo.Kaydet();
            HepsiniGonder();
        }

        void KisayolKoy()
        {
            try
            {
                Baslangic.MasaustuKisayolu(secenekler.Exe);
                Bilgi("Masaüstüne kısayol kondu.");
                AyarGonder();
            }
            catch (Exception ex)
            {
                Gunluk.Hata("kısayol", ex);
                Bilgi("Kısayol oluşturulamadı.");
            }
        }

        // ---------------------------------------------------------------- X oturumu

        async void XGirisiAc()
        {
            if (girisPenceresi != null && !girisPenceresi.IsDisposed)
            {
                girisPenceresi.Activate();
                return;
            }
            var g = new XGirisPenceresi(pencere.Icon);
            girisPenceresi = g;
            g.FormClosed += (s, e) =>
            {
                if (!g.Girildi) return;
                Gunluk.Yaz("X'e giriş yapıldı");
                Ayar.xGirisli = true;
                depo.AyarDegisti();
                depo.Kaydet();
                x.YenidenBaglan();
                KaynakDurumuGonder();
                pencere.OneGetir();
                Tik();
            };
            try
            {
                await g.AcAsync(await OrtamAl());
            }
            catch (Exception ex)
            {
                if (g.IsDisposed) return;
                Gunluk.Hata("X giriş penceresi", ex);
                g.Close();
                Bilgi("X'in giriş sayfası açılamadı. İnternet bağlantını kontrol edip yeniden dene.");
            }
        }

        async void XCikisi()
        {
            try
            {
                await x.CikisAsync();
                Ayar.xGirisli = false;
                depo.AyarDegisti();
                depo.Kaydet();
                Gunluk.Yaz("X oturumu bu bilgisayardan silindi");
                Bilgi("X oturumu bu bilgisayardan silindi.");
            }
            catch (Exception ex)
            {
                Gunluk.Hata("X çıkışı", ex);
                Bilgi("X oturumu silinemedi, yeniden dene.");
            }
            KaynakDurumuGonder();
        }

        protected override void Dispose(bool elle)
        {
            if (elle)
            {
                saat.Dispose();
                tepsi.Dispose();
            }
            base.Dispose(elle);
        }
    }
}

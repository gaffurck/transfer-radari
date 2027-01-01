using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace TransferRadari
{
    // Google Haberler'in herkese açık RSS akışından, muhabirlerin adının geçtiği futbol haberlerini getirir.
    // Akış kişisel okuyucuda, ticari olmayan kullanım için sunuluyor.
    class HaberMotoru
    {
        const string FutbolSarti = " (transfer OR futbol OR Beşiktaş OR Galatasaray OR Fenerbahçe OR Trabzonspor) when:3d";
        const int AralikDakika = 10;     // haber siteleri yedek kaynak; tweetler çok daha sık bakılıyor
        const int SinirDakika = 30;
#if DENEME
        static readonly string Sunucu = Environment.GetEnvironmentVariable("RADAR_HABER_SUNUCU") ?? "https://news.google.com";
#else
        const string Sunucu = "https://news.google.com";
#endif

        readonly HttpClient istemci;

        public bool Mesgul { get; private set; }
        public long SonKontrol { get; private set; }
        public long SonrakiTur { get; private set; }
        public string Hata { get; private set; }

        public HaberMotoru()
        {
            istemci = new HttpClient();
            istemci.Timeout = TimeSpan.FromSeconds(20);
            istemci.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TransferRadari/1.0");
        }

        // Google'ın koyduğu sınır sürerken "Şimdi yenile" de bekler.
        bool sinirda;
        public void HemenBak() { if (!sinirda) SonrakiTur = 0; }

        // Süren tur yeni eklenen muhabiri görmez; o bitince hemen bir tur daha atılır.
        bool birTurDaha;
        public void ListeDegisti()
        {
            birTurDaha = Mesgul;
            HemenBak();
        }

        public async Task TurAsync(List<Muhabir> muhabirler, Action<List<Haber>> geldi)
        {
            if (Mesgul) return;
            Mesgul = true;
            sinirda = false;
            int basarili = 0, hatali = 0;
            try
            {
                foreach (Muhabir m in muhabirler.ToList())
                {
                    List<Haber> liste = null;
                    try
                    {
                        liste = await GetirAsync(m);
                        basarili++;
                    }
                    catch (SinirException)
                    {
                        sinirda = true;
                    }
                    catch (Exception ex)
                    {
                        hatali++;
                        if (Hata == null) Gunluk.Hata("haber sitesi araması (" + m.kullanici + ")", ex);
                    }
                    if (sinirda || (basarili == 0 && hatali >= 2)) break;       // sınır ya da internet yok; ısrar etme
                    if (liste != null) geldi(liste);
                    await Task.Delay(1000);
                }
            }
            finally
            {
                Mesgul = false;
                int bekle = AralikDakika;
                if (basarili > 0) SonKontrol = Zaman.Simdi;
                if (sinirda)
                {
                    if (Hata == null) Gunluk.Yaz("Google Haberler sınır koydu, " + SinirDakika + " dakika beklenecek");
                    Hata = "Google kısa süreliğine sınır koydu, yarım saat içinde yeniden bakılacak";
                    bekle = SinirDakika;
                }
                else if (basarili > 0)
                {
                    Hata = null;
                    if (birTurDaha) bekle = 0;
                }
                else
                {
                    Hata = "Haber sitelerine ulaşılamadı, birazdan yeniden denenecek";
                    bekle = 2;
                }
                birTurDaha = false;
                SonrakiTur = Zaman.Simdi + bekle * Zaman.Dakika;
            }
        }

        async Task<List<Haber>> GetirAsync(Muhabir m)
        {
            string adlar = string.Join(" OR ", m.yazimlar.Select(y => "\"" + y.Replace("\"", "") + "\""));
            if (m.yazimlar.Count > 1) adlar = "(" + adlar + ")";
            string adres = Sunucu + "/rss/search?q=" +Uri.EscapeDataString(adlar + FutbolSarti) + "&hl=tr&gl=TR&ceid=TR:tr";

            XDocument belge;
            using (HttpResponseMessage yanit = await istemci.GetAsync(adres))
            {
                if ((int)yanit.StatusCode == 429 || (int)yanit.StatusCode == 503) throw new SinirException();
                yanit.EnsureSuccessStatusCode();
                using (Stream akis = await yanit.Content.ReadAsStreamAsync()) belge = XDocument.Load(akis);
            }

            var sonuc = new List<Haber>();
            foreach (XElement oge in belge.Descendants("item"))
            {
                Haber h = Oku(oge, m);
                if (h != null) sonuc.Add(h);
            }
            return sonuc.OrderBy(h => h.zaman).ToList();
        }

        static Haber Oku(XElement oge, Muhabir m)
        {
            string baslik = Deger(oge, "title");
            string baglanti = Deger(oge, "link");
            string no = Deger(oge, "guid") ?? baglanti;
            DateTimeOffset tarih;
            if (baslik == null || baglanti == null) return null;
            if (!DateTimeOffset.TryParse(Deger(oge, "pubDate"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out tarih)) return null;

            // Google başlığın sonuna " - Site adı" ekler; bazen iki kez.
            string kaynak = Deger(oge, "source") ?? "";
            while (kaynak.Length > 0 && baslik.EndsWith(" - " + kaynak, StringComparison.Ordinal))
            {
                baslik = baslik.Substring(0, baslik.Length - kaynak.Length - 3).Trim();
            }
            if (baslik.Length == 0) return null;
            if (m.karisik && !Siniflandirici.FutbolHaberi(baslik)) return null;

            var h = new Haber();
            h.kimlik = "g:" + no;
            h.tur = "haber";
            h.metin = baslik;
            h.baglanti = baglanti;
            h.kaynak = kaynak;
            h.zaman = Zaman.Ms(tarih.UtcDateTime);
            h.muhabirler.Add(m.Anahtar());
            return h;
        }

        static string Deger(XElement oge, string ad)
        {
            XElement e = oge.Element(ad);
            if (e == null) return null;
            string v = e.Value.Trim();
            return v.Length == 0 ? null : v;
        }
    }
}

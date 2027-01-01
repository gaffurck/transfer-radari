using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace TransferRadari
{
    static class Json
    {
        static JavaScriptSerializer Yeni()
        {
            var s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 1000;
            return s;
        }

        public static string Yaz(object nesne) { return Yeni().Serialize(nesne); }
        public static T Oku<T>(string metin) { return Yeni().Deserialize<T>(metin); }
        public static object Coz(string metin) { return Yeni().DeserializeObject(metin); }
    }

    static class Gunluk
    {
        static readonly object Kilit = new object();
        static string dosya;

        public static void Baslat(string klasor)
        {
            dosya = Path.Combine(klasor, "gunluk.txt");
            try
            {
                var bilgi = new FileInfo(dosya);
                if (bilgi.Exists && bilgi.Length > 400 * 1024)
                {
                    string[] satirlar = File.ReadAllLines(dosya, Encoding.UTF8);
                    File.WriteAllLines(dosya, satirlar.Skip(satirlar.Length - 800).ToArray(), Encoding.UTF8);
                }
            }
            catch (IOException) { }
        }

        public static void Yaz(string olay)
        {
            if (dosya == null) return;
            lock (Kilit)
            {
                try
                {
                    File.AppendAllText(dosya, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + olay + Environment.NewLine, Encoding.UTF8);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        public static void Hata(string yer, Exception ex)
        {
            Yaz("HATA " + yer + ": " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    class Depo
    {
        const int GunSiniri = 7;
        const int AdetSiniri = 1500;

        readonly string haberDosyasi;
        readonly string ayarDosyasi;
        readonly Dictionary<string, Haber> haberler = new Dictionary<string, Haber>();
        readonly Dictionary<string, List<string>> anahtarlar = new Dictionary<string, List<string>>();
        bool haberKirli;
        bool ayarKirli;

        public Ayarlar Ayarlar { get; private set; }
        public ICollection<Haber> Haberler { get { return haberler.Values; } }

        public Depo(string klasor)
        {
            haberDosyasi = Path.Combine(klasor, "haberler.json");
            ayarDosyasi = Path.Combine(klasor, "ayarlar.json");

            Ayarlar = Yukle<Ayarlar>(ayarDosyasi) ?? new Ayarlar();
            if (Ayarlar.muhabirler == null || Ayarlar.muhabirler.Count == 0)
            {
                Ayarlar.muhabirler = Ayarlar.Baslangictakiler();
                AyarDegisti();
            }

            foreach (Haber h in Yukle<List<Haber>>(haberDosyasi) ?? new List<Haber>())
            {
                if (h == null || string.IsNullOrEmpty(h.kimlik)) continue;
                Siniflandirici.Isaretle(h);      // kayıtlı haberler de güncel kurallarla etiketlensin
                haberler[h.kimlik] = h;
            }
            Temizle();
            KulupleriTamamla();
        }

        public static long EnEski { get { return Zaman.Simdi - GunSiniri * Zaman.Gun; } }

        // Yeni bir haberse ekler ve true döner. Zaten varsa yalnızca eksik muhabiri tamamlar.
        public bool Ekle(Haber h)
        {
            Haber eski;
            if (haberler.TryGetValue(h.kimlik, out eski))
            {
                foreach (string m in h.muhabirler)
                {
                    if (eski.muhabirler.Contains(m)) continue;
                    eski.muhabirler.Add(m);
                    haberKirli = true;
                }
                return false;
            }
            if (h.zaman < EnEski) return false;

            h.gelis = Zaman.Simdi;
            Siniflandirici.Isaretle(h);
            if (h.tur == "haber") h.grup = GrupBul(h);
            haberler[h.kimlik] = h;
            haberKirli = true;
            return true;
        }

        // Muhabir tweetini düzenlediyse kayıtlı haberi yeni haliyle değiştirir ve onu döner; değişiklik yoksa null.
        // Yedek yoldan gelen (resimsiz, bağlantısız) kayıtlar tam kaydın üstüne yazmasın diye yalnız yeni numara sayılır.
        public Haber Duzelt(Haber h)
        {
            Haber eski;
            if (h.tur != "x" || !haberler.TryGetValue(h.kimlik, out eski) || eski.baglanti == h.baglanti) return null;
            if (string.CompareOrdinal(eski.baglanti, h.baglanti) > 0 && eski.baglanti.Length >= h.baglanti.Length) return null;
            h.gelis = eski.gelis;
            h.zaman = eski.zaman;
            Siniflandirici.Isaretle(h);
            haberler[h.kimlik] = h;
            haberKirli = true;
            return h;
        }

        // Kulübü yazmayan haberleri, aynı kişiyi kulübüyle anan haberlere bakarak etiketler. Etiketi değişenleri döner.
        public List<Haber> KulupleriTamamla()
        {
            var tahmin = new KulupTahmini(MuhabirAdlari());
            var yazan = new Dictionary<Haber, List<string>>();
            foreach (Haber h in haberler.Values)
            {
                List<string> k = Siniflandirici.KulupBul(h);
                yazan[h] = k;
                if (k.Count > 0) tahmin.Ogren(h, k);
            }
            var degisen = new List<Haber>();
            foreach (KeyValuePair<Haber, List<string>> y in yazan)
            {
                List<string> k = y.Value.Count > 0 ? y.Value : tahmin.Bul(y.Key);
                if (k.SequenceEqual(y.Key.kulupler)) continue;
                y.Key.kulupler = k;
                degisen.Add(y.Key);
                haberKirli = true;
            }
            return degisen;
        }

        string GrupBul(Haber h)
        {
            HashSet<string> muhabirAdlari = MuhabirAdlari();
            List<string> benim = AnahtarlariAl(h).Where(s => !muhabirAdlari.Contains(s)).ToList();
            if (benim.Count == 0) return h.kimlik;

            Haber en = null;
            foreach (Haber e in haberler.Values)
            {
                if (e.tur != "haber" || Math.Abs(e.zaman - h.zaman) > 12 * Zaman.Saat) continue;
                if (!Hikaye.Ayni(benim, AnahtarlariAl(e))) continue;
                if (en == null || Math.Abs(e.zaman - h.zaman) < Math.Abs(en.zaman - h.zaman)) en = e;
            }
            return en == null ? h.kimlik : en.grup;
        }

        // Muhabirin adı da hikâyeyi anlatmaz; sayılırsa onu anan bütün haberler tek grupta toplanır.
        HashSet<string> MuhabirAdlari()
        {
            return new HashSet<string>(Ayarlar.muhabirler.SelectMany(m => m.yazimlar).SelectMany(y => Hikaye.Anahtarlar(y)));
        }

        List<string> AnahtarlariAl(Haber h)
        {
            List<string> a;
            if (!anahtarlar.TryGetValue(h.kimlik, out a))
            {
                a = Hikaye.Anahtarlar(h.metin);
                anahtarlar[h.kimlik] = a;
            }
            return a;
        }

        public void Temizle()
        {
            long sinir = EnEski;
            List<string> gidecek = haberler.Values.Where(h => h.zaman < sinir).Select(h => h.kimlik).ToList();
            if (haberler.Count - gidecek.Count > AdetSiniri)
            {
                gidecek = haberler.Values.OrderByDescending(h => h.zaman).Skip(AdetSiniri).Select(h => h.kimlik).ToList();
            }
            foreach (string k in gidecek)
            {
                haberler.Remove(k);
                anahtarlar.Remove(k);
                haberKirli = true;
            }
        }

        public void MuhabirHaberleriniSil(string anahtar)
        {
            foreach (Haber h in haberler.Values.Where(h => h.muhabirler.Contains(anahtar)).ToList())
            {
                h.muhabirler.Remove(anahtar);
                if (h.muhabirler.Count == 0) haberler.Remove(h.kimlik);
                haberKirli = true;
            }
        }

        public void AyarDegisti() { ayarKirli = true; }

        public void Kaydet()
        {
            if (haberKirli && Sakla(haberDosyasi, haberler.Values.OrderByDescending(h => h.zaman).ToList())) haberKirli = false;
            if (ayarKirli && Sakla(ayarDosyasi, Ayarlar)) ayarKirli = false;
        }

        static T Yukle<T>(string dosya) where T : class
        {
            if (!File.Exists(dosya)) return null;
            try
            {
                return Json.Oku<T>(File.ReadAllText(dosya, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                Gunluk.Hata(Path.GetFileName(dosya) + " okunamadı", ex);
                try { File.Copy(dosya, dosya + ".bozuk", true); } catch (IOException) { }
                return null;
            }
        }

        // Yarım kalmış dosya bırakmamak için önce yanına yazılır, sonra yerine konur.
        static bool Sakla(string dosya, object icerik)
        {
            string gecici = dosya + ".yeni";
            try
            {
                File.WriteAllText(gecici, Json.Yaz(icerik), new UTF8Encoding(false));
                if (File.Exists(dosya)) File.Replace(gecici, dosya, null);
                else File.Move(gecici, dosya);
                return true;
            }
            catch (Exception ex)
            {
                Gunluk.Hata(Path.GetFileName(dosya) + " kaydedilemedi", ex);
                return false;
            }
        }
    }
}

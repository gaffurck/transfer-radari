using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace TransferRadari
{
    class XSonuc
    {
        public readonly List<Haber> Haberler = new List<Haber>();
        public readonly Dictionary<string, string> Resimler = new Dictionary<string, string>();   // kullanıcı adı -> profil resmi

        public void Ekle(XSonuc ek)
        {
            foreach (Haber h in ek.Haberler)
            {
                if (Haberler.All(v => v.kimlik != h.kimlik)) Haberler.Add(h);
            }
            foreach (KeyValuePair<string, string> r in ek.Resimler) Resimler[r.Key] = r.Value;
        }
    }

    // X sayfasının kendi indirdiği zaman tüneli verisini haber kayıtlarına çevirir.
    // X'in iki veri biçimi de okunur: 2026 sonundaki yeni site (details, media_entities2, quoted_tweet_results)
    // ve önceki site (legacy, extended_entities, quoted_status_result).
    static class XAyristirici
    {
        static readonly Regex KisaBaglanti = new Regex(@"\s*https://t\.co/\w+", RegexOptions.Compiled);

        class Kisi
        {
            public string Ad;
            public string Kullanici;
            public string Resim;
        }

        public static XSonuc JsonCoz(string metin)
        {
            var sonuc = new XSonuc();
            Gez(Json.Coz(metin), sonuc);
            return sonuc;
        }

        // Zaman tünelinin sarmalı sık değişiyor; bu yüzden yola değil, "tweet_results" düğümlerine bakılır.
        static void Gez(object dugum, XSonuc sonuc)
        {
            var sozluk = dugum as Dictionary<string, object>;
            if (sozluk != null)
            {
                object tweet;
                if (sozluk.TryGetValue("tweet_results", out tweet))
                {
                    Kisi yazan;
                    Haber h = TweetOku(Al(tweet, "result"), sonuc, out yazan);
                    if (h != null) sonuc.Haberler.Add(h);
                    return;
                }
                foreach (object v in sozluk.Values) Gez(v, sonuc);
                return;
            }
            var dizi = dugum as object[];
            if (dizi != null)
            {
                foreach (object v in dizi) Gez(v, sonuc);
            }
        }

        static Haber TweetOku(object ham, XSonuc sonuc, out Kisi yazan)
        {
            yazan = null;
            if (Metin(ham, "__typename") == "TweetWithVisibilityResults") ham = Al(ham, "tweet");
            object ayrinti = Al(ham, "details");
            object eski = Al(ham, "legacy");

            yazan = KisiOku(Al(Al(Al(ham, "core"), "user_results"), "result"));
            string no = Metin(ham, "rest_id") ?? Metin(eski, "id_str");
            if (yazan == null || no == null) return null;
            long zaman = Uzun(ayrinti, "created_at_ms");
            if (zaman == 0) zaman = Tarih(Metin(eski, "created_at"));
            if (zaman == 0) zaman = KimliktenZaman(no);
            if (yazan.Resim != null) sonuc.Resimler[yazan.Kullanici.ToLowerInvariant()] = yazan.Resim;

            // Başkasına verilen yanıtlar haber değil; muhabirin kendi zinciri kalsın.
            string yanit = Metin(eski, "in_reply_to_screen_name");
            if (yanit != null && !string.Equals(yanit, yazan.Kullanici, StringComparison.OrdinalIgnoreCase)) return null;

            // Düzenlenen tweet yeni numara alır; ilk numara kimlik olunca aynı haber iki kez görünmez.
            object duzen = Al(ham, "edit_control");
            object ilkHali = Al(duzen, "edit_control_initial") ?? duzen;
            string ilkNo = Metin(duzen, "initial_tweet_id") ?? Dizi(Al(ilkHali, "edit_tweet_ids")).FirstOrDefault() as string ?? no;

            var h = new Haber();
            h.tur = "x";
            h.kimlik = "x:" + ilkNo;
            h.zaman = zaman;
            h.muhabirler.Add(yazan.Kullanici.ToLowerInvariant());
            h.baglanti = "https://x.com/" + yazan.Kullanici + "/status/" + no;

            object paylasilan = Al(Al(eski, "retweeted_status_result"), "result");
            if (paylasilan != null)
            {
                Kisi asilYazan;
                Haber asil = TweetOku(paylasilan, sonuc, out asilYazan);
                if (asil != null)
                {
                    h.rtAd = asilYazan.Ad;
                    h.rtKullanici = asilYazan.Kullanici;
                    h.metin = asil.metin;
                    h.baglar = asil.baglar;
                    h.gorseller = asil.gorseller;
                    h.alinti = asil.alinti;
                    return h;
                }
            }

            MetniIsle(ham, ayrinti, eski, h);
            h.gorseller = GorselleriOku(ham, eski);

            object alintilanan = Al(Al(ham, "quoted_tweet_results") ?? Al(ham, "quoted_status_result"), "result");
            if (alintilanan != null)
            {
                Kisi alintiYazan;
                Haber a = TweetOku(alintilanan, sonuc, out alintiYazan);
                if (a != null)
                {
                    h.alinti = new Alinti();
                    h.alinti.ad = alintiYazan.Ad;
                    h.alinti.kullanici = alintiYazan.Kullanici;
                    h.alinti.metin = a.metin;
                    h.alinti.baglanti = a.baglanti;
                    h.alinti.gorseller = a.gorseller;
                }
            }
            return h;
        }

        static Kisi KisiOku(object ham)
        {
            object eski = Al(ham, "legacy");
            object cekirdek = Al(ham, "core");
            var k = new Kisi();
            k.Kullanici = Metin(cekirdek, "screen_name") ?? Metin(eski, "screen_name");
            k.Ad = Metin(cekirdek, "name") ?? Metin(eski, "name") ?? k.Kullanici;
            k.Resim = Metin(Al(ham, "avatar"), "image_url") ?? Metin(eski, "profile_image_url_https");
            return k.Kullanici == null ? null : k;
        }

        static void MetniIsle(object ham, object ayrinti, object eski, Haber h)
        {
            object uzun = Al(Al(Al(ham, "note_tweet"), "note_tweet_results"), "result");
            string metin = Metin(uzun, "text") ?? Metin(ayrinti, "full_text") ?? Metin(eski, "full_text") ?? "";

            IEnumerable<object> adresler = Dizi(Al(Al(uzun, "entity_set"), "urls"))
                .Concat(Dizi(Al(ham, "url_entities")))
                .Concat(Dizi(Al(Al(eski, "entities"), "urls")));
            foreach (object u in adresler)
            {
                string kisa = Metin(u, "url");
                string tam = Metin(u, "expanded_url");
                string gorunen = Metin(u, "display_url") ?? tam;
                if (kisa == null || tam == null || metin.IndexOf(kisa, StringComparison.Ordinal) < 0) continue;

                // Alıntılanan tweetin kendi bağlantısı zaten alıntı kutusunda görünüyor.
                bool alintiBaglantisi = Regex.IsMatch(tam, @"^https://(?:x|twitter)\.com/\w+/status/\d+")
                    && (Al(ham, "quoted_tweet_results") != null || Al(ham, "quoted_status_result") != null);
                metin = metin.Replace(kisa, alintiBaglantisi ? "" : gorunen);
                if (alintiBaglantisi || h.baglar.Any(b => b.gorunen == gorunen)) continue;
                h.baglar.Add(new Bag { gorunen = gorunen, adres = tam });
            }
            // Geriye kalan kısa bağlantılar tweete ekli fotoğraf ve videoların kendisi.
            h.metin = WebUtility.HtmlDecode(KisaBaglanti.Replace(metin, "")).Trim();
        }

        static List<Gorsel> GorselleriOku(object ham, object eski)
        {
            var sonuc = new List<Gorsel>();
            object[] liste = Dizi(Al(ham, "media_entities2")).ToArray();
            if (liste.Length == 0) liste = Dizi(Al(Al(eski, "extended_entities"), "media")).ToArray();
            foreach (object g in liste)
            {
                string adres = Metin(g, "media_url_https");
                if (adres == null) continue;
                object olcu = Al(g, "original_info");
                sonuc.Add(new Gorsel
                {
                    tur = Metin(g, "type") == "photo" ? "foto" : "video",
                    adres = adres,
                    en = (int)Uzun(olcu, "width"),
                    boy = (int)Uzun(olcu, "height")
                });
            }
            return sonuc;
        }

        // Sayfadan okunan yedek kayıtlar (bkz. XMotoru.SayfaBetigi).
        public static XSonuc SayfaCoz(string metin)
        {
            var sonuc = new XSonuc();
            foreach (object t in Dizi(Json.Coz(metin)))
            {
                string no = Metin(t, "no");
                string kullanici = Metin(t, "kullanici");
                long zaman = KimliktenZaman(no);
                if (kullanici == null || zaman == 0 || sonuc.Haberler.Any(v => v.kimlik == "x:" + no)) continue;

                var h = new Haber();
                h.tur = "x";
                h.kimlik = "x:" + no;
                h.zaman = zaman;
                h.metin = (Metin(t, "metin") ?? "").Trim();
                h.baglanti = "https://x.com/" + kullanici + "/status/" + no;
                h.muhabirler.Add(kullanici.ToLowerInvariant());
                sonuc.Haberler.Add(h);
            }
            return sonuc;
        }

        // Tweet numarasının üst bitleri atıldığı anı taşır.
        static long KimliktenZaman(string no)
        {
            long n;
            return long.TryParse(no, out n) && n > 0 ? (n >> 22) + 1288834974657L : 0;
        }

        static long Tarih(string s)
        {
            DateTimeOffset t;
            bool oldu = DateTimeOffset.TryParseExact(s, "ddd MMM dd HH:mm:ss zzz yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
            return oldu ? Zaman.Ms(t.UtcDateTime) : 0;
        }

        static object Al(object dugum, string ad)
        {
            var s = dugum as Dictionary<string, object>;
            object v;
            return s != null && s.TryGetValue(ad, out v) ? v : null;
        }

        static string Metin(object dugum, string ad)
        {
            var s = Al(dugum, ad) as string;
            return string.IsNullOrEmpty(s) ? null : s;
        }

        static long Uzun(object dugum, string ad)
        {
            object v = Al(dugum, ad);
            return v is int || v is long || v is decimal ? Convert.ToInt64(v) : 0;
        }

        static IEnumerable<object> Dizi(object dugum)
        {
            return dugum as object[] ?? new object[0];
        }
    }
}

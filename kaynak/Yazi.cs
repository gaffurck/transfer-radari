using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TransferRadari
{
    static class Yazi
    {
        static readonly CultureInfo Turkce = new CultureInfo("tr-TR");

        // Karşılaştırma için: küçük harf, noktasız ve şapkasız sade harfler.
        public static string Sade(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string ayrik = s.ToLower(Turkce);
            try { ayrik = ayrik.Normalize(NormalizationForm.FormD); }
            catch (ArgumentException) { }   // bozuk emoji parçası; olduğu gibi devam

            var sb = new StringBuilder(ayrik.Length);
            foreach (char c in ayrik)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                switch (c)
                {
                    case 'ı': sb.Append('i'); break;
                    case 'ø': sb.Append('o'); break;
                    case 'ł': sb.Append('l'); break;
                    case 'đ': sb.Append('d'); break;
                    case 'ß': sb.Append("ss"); break;
                    case 'æ': sb.Append("ae"); break;
                    case '’':
                    case '‘':
                    case '´':
                    case '`': sb.Append('\''); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        public static string Kisalt(string s, int uzunluk)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (s.Length <= uzunluk) return s;
            int son = s.LastIndexOf(' ', uzunluk);
            if (son < uzunluk / 2) son = uzunluk;
            if (char.IsHighSurrogate(s[son - 1])) son--;
            return s.Substring(0, son).TrimEnd() + "…";
        }
    }

    // Bir gönderi transferle ilgili mi, hangi kulüpleri anıyor? Kararsız kalınca "ilgili" der:
    // fazladan bir haber göstermek, bir transferi kaçırmaktan iyidir.
    static class Siniflandirici
    {
        static readonly Regex TransferSozu = new Regex(
            @"(?<![a-z0-9])(?:transfer|bonservis|kirali|imza|sozlesme|teklif|anlas(?:ma|ti|mis|iyor|il|acak)|gorusme|gorustu|gorusuyor|" +
            @"goruse(?:cek|rek)|temas|opsiyon|talip|talibi|ayril|kadrosuna kat|kadroya kat|liste(?:sin|ye|sine|de)|gundemin|ilgilen|ilgisi|" +
            @"istiyor|istedi|istemiyor|saglik kontrol|yolcu|geliyor|gelecek|gidiyor|menajer|temsilci|kap'a|kap'tan|kap bildirim|fesih|feshet|" +
            @"feshed|serbest kal|takas|scout|hamle|operasyon|pazarlik|satis|satin al|satacak|satiyor|veda|renklerine|devreye|devrede|ikna|" +
            @"harcama limit|yeni takim|havaliman|ucag|resmen|takviye|alternatif|radarin|rotasi|kanca|bitirdi|bitti|bitiriyor|aday|" +
            @"kontrat|mutabakat|prensip|geri don|hareketli|here we go|hos geldin|hosgeldin|hayirli olsun)" +
            @"|milyon (?:euro|avro|dolar|€)|\d\s?m€|m €|€|\bmn\b" +
            @"|'(?:[dt][ae]|y?[ae])[^a-z0-9\n]*(?:\n|$)",      // "Balogun Fenerbahçe'de!", "Rota İstanbul'a ✈️"
            RegexOptions.Compiled);

        static readonly Regex FutbolSozu = new Regex(
            @"(?<![a-z0-9])(?:besiktas|galatasaray|fenerbahce|trabzonspor|samsunspor|goztepe|[a-z]{3,}spor(?!t)|basaksehir|kasimpasa|genclerbirligi|gaziantep fk|corum fk|" +
            @"super lig|futbol|derbi|teknik direktor|golcu|" +
            @"forvet|stoper|kaleci|orta saha|kanat|sampiyonlar ligi|avrupa ligi|bonservis|transfer|milli takim|siyah.beyaz|sari.kirmizi|" +
            @"sari.lacivert|bordo.mavi|kulup|kulub|mac(?:i|in|ta|lik)?(?![a-z])|gol(?![a-z]))",
            RegexOptions.Compiled);

        static readonly Regex FutbolDisi = new Regex(
            @"(?<![a-z0-9])(?:mekke|kudus|ilahiyat|din gorevli|hutbe|vaaz|cami|ramazan|konferans|kultur sanat|kultur|siir|tiyatro|belediye|" +
            @"koronavirus|hastane|profesor|prof\.|cinayet|trafik|mahkeme|universite)",
            RegexOptions.Compiled);

        // Tweetin başında büyük harfle "ÖZEL": muhabirin kendi haberini işaretleme biçimi ("ÖZEL | ...", "SPOR DEPOR ÖZEL | ...").
        static readonly Regex OzelIsareti = new Regex(@"^[^\n]{0,24}?(?<!\p{L})ÖZEL(?!\p{L})", RegexOptions.Compiled);

        static readonly KeyValuePair<string, Regex>[] Kulupler =
        {
            Kulup("bjk", @"besiktas|(?<![a-z0-9])bjk(?![a-z0-9])|siyah.beyaz|kara kartal"),
            Kulup("fb", @"fenerbahce|(?<![a-z0-9])fb(?![a-z0-9])|sari.lacivert|kanarya"),
            Kulup("gs", @"galatasaray|(?<![a-z0-9])gs(?![a-z0-9])|(?<!goztepe[\s\S]*)sari.kirmizi(?![\s\S]*goztepe)|cimbom"),      // Göztepe de sarı-kırmızılı
            Kulup("ts", @"trabzonspor|(?<![a-z0-9])ts(?![a-z0-9])|bordo.mavi"),
            // Anadolu kulüpleri
            Kulup("alanyaspor", @"alanyaspor"),
            Kulup("amed", @"(?<![a-z0-9])amed(?:spor|sk|(?![a-z0-9]))|diyarbakir temsilcisi"),
            Kulup("basaksehir", @"basaksehir"),
            Kulup("corum", @"(?<![a-z0-9])corum(?:spor|(?![a-z0-9]))"),
            Kulup("erzurumspor", @"erzurumspor"),
            Kulup("eyupspor", @"eyupspor"),
            Kulup("gaziantep", @"gaziantep(?!spor)"),
            Kulup("genclerbirligi", @"genclerbirli|(?<![a-z0-9])alkara"),
            Kulup("goztepe", @"goztepe"),
            Kulup("kasimpasa", @"kasimpasa"),
            Kulup("kocaelispor", @"kocaelispor"),
            Kulup("konyaspor", @"konyaspor"),
            Kulup("rizespor", @"rizespor"),
            Kulup("samsunspor", @"samsunspor|kirmizi simsek")
        };

        static KeyValuePair<string, Regex> Kulup(string anahtar, string kalip)
        {
            return new KeyValuePair<string, Regex>(anahtar, new Regex(kalip, RegexOptions.Compiled));
        }

        public static void Isaretle(Haber h)
        {
            string ham = h.metin ?? "";
            if (h.alinti != null) ham += "\n" + h.alinti.metin;
            string sade = Yazi.Sade(ham);

            h.ozel = OzelIsareti.IsMatch(h.metin ?? "");
            h.transfer = h.ozel || TransferSozu.IsMatch(sade);
            h.kulupler = KulupBul(h);
        }

        // Alıntılanan ya da paylaşılan hesap kulübün kendisi olabilir (@Kocaelispor, @amedskofficial).
        public static List<string> KulupBul(Haber h)
        {
            string sade = Yazi.Sade(h.metin + "\n" + h.rtKullanici + (h.alinti == null ? "" : "\n" + h.alinti.metin + "\n" + h.alinti.kullanici));
            return Kulupler.Where(k => k.Value.IsMatch(sade)).Select(k => k.Key).ToList();
        }

        public static List<string> Sirala(ICollection<string> kulupler)
        {
            return Kulupler.Select(k => k.Key).Where(kulupler.Contains).ToList();
        }

        // Aynı adı taşıyan başka kişilerin (ör. ilahiyatçı Mustafa Karataş) haberlerini ayıklar.
        public static bool FutbolHaberi(string baslik)
        {
            string s = Yazi.Sade(baslik);
            return FutbolSozu.IsMatch(s) && !FutbolDisi.IsMatch(s);
        }
    }

    // Aynı olayı yazan haber sitelerini tek başlık altında toplar.
    // Ölçüt: sıradan spor sözcükleri atıldıktan sonra geriye kalan bir özel ad (çoğunlukla oyuncu) ortak mı?
    static class Hikaye
    {
        static readonly HashSet<string> Siradan = new HashSet<string>((
            "besiktas galatasaray fenerbahce trabzonspor samsunspor basaksehir goztepe kartal aslan kanarya siyah beyaz sari kirmizi " +
            "lacivert bordo mavi siyahbeyazli yagiz sabuncuoglu ersin albayrak ertan suzgun onur tascioglu dogan gundogdu mustafa karatas " +
            "murat ozen icin resmi resmen teklif teklifi teklifini teklifler anlasti anlasma anlasmaya anlasmak anlasildi gorusme " +
            "gorusmeler gorusmelere gorusmeleri gorusuyor yildiz yildizi yildizina yildizini yildizlar oyuncu oyuncusu oyuncuya oyuncunun " +
            "oyuncular oyuncuyu futbolcu futbolcusu futbolcular futbol milli takim takimi takima takimin kulup kulubu kulubun kulubune " +
            "kulupten kulubunun baskan baskani milyon euro euroluk avro bonservis bonservisi bonus bonuslar aciklama acikladi aciklamasi " +
            "aciklandi iddia iddiasi iddiaya gore haber haberi haberler ozel flas bomba bombasi sicak gelisme gelismeler gelismesi " +
            "gelismeyi gelismeleri gundem gundemi gundeminde gundemine gelen giden sezon sezonu donem donemi doneminde donemde doneminin " +
            "ocak subat mart aralik kasim yeni eski genc tecrubeli dunyaca unlu super ligi ligin avrupa sampiyonlar teknik direktor hoca " +
            "mesaj mesaji cevap yanit kritik karar karari kararini verdi verildi vermedi istiyor istiyoruz istedi isteyen istedigi istegi " +
            "israrla israr talip talipler talibi kanca kancayi takti hamle hamlesi hamlesinde operasyon operasyonu hizlandi basladi " +
            "baslatti baslayan basliyor basladigini bitti biter bitiriyor bitirdi imza imzayi imzaladi imzaliyor atti geliyor geldi " +
            "gelmek gelirse gelsin gelecek gitti gidiyor ayrilik ayriligi ayriliyor ayrilabilir ayrilmak ayrilmaz satis satisi satistan " +
            "satilik kiralik kiralama golcu golcusu golcusunu forvet stoper orta saha kanat kaleci savunma defans numara numarali isim " +
            "ismi isimler isimlere liste listesi listesinde listesine alternatif alternatifi alternatifler harcama limiti belirlendi " +
            "bildirildi duyurdu duyuruldu duyuru paylasti yoneldi yoneldigi radar radari radarina giren girdi ilgisi ilgi ilgiye " +
            "ilgileniyor duydugu dair sozleri sozler carpici dikkat ceken yorum yorumu iste dakika hangi nasil neden niye kimdir kimden " +
            "oldu oluyor olacak olabilir olarak olan kadar daha sonra once ile veya ama tum hepsi kadro kadrosu kadrosuna kadroya " +
            "muhendisligi katti katiyor masada masaya oturdu oturuyor adim adimi yakin yaklasti sona geri donus donuyor video galeri " +
            "canli spor gazeteci muhabir sadece arada surec sureci bekleniyor onemli odeme planina bagli hazir hazirligi hazirliginda " +
            "elestiri elestirisi elestirdi inanilmaz hatasi yapildi yapti yapiyor konuda konu kesin sizce olur yorumlarda bulusalim " +
            "aranan acikca birden bile hala artik cephe cepheli uclu iki ay aylik iddiali derbi puan lider macta gol asist takasi " +
            "istanbul turkiye turkiyede turk italya almanya ingiltere fransa ispanya hollanda belcika portekiz bundesliga premier serie " +
            "devreye devrede ekibi ekibine ekibinden temsilcisi karadeniz anadolu samsun konya rize kocaeli erzurum alanya trabzon izmir ankara " +
            "antalya adana bursa kayseri sivas batman katar arabistan suudi pazartesi carsamba persembe cumartesi kupa kupasi yari final finali " +
            "yonetim yonetimi yonetimin yonetici ozbek dursun serdal adali sadettin saran").Split(' '));

        static readonly Regex Sozcuk = new Regex(@"[a-z0-9]+(?:'[a-z]+)?", RegexOptions.Compiled);

        // Kulüp adı hikâyeyi anlatmaz: "Konyaspor" geçen iki haber ayrı oyuncularla ilgili olabilir.
        static readonly Regex KulupSozu = new Regex(
            @"[a-z]spor|^(?:goztepe|basaksehir|kasimpasa|genclerbirligi|gaziantep|corum|amed(?!eo)|diyarbakir)", RegexOptions.Compiled);

        public static bool OzelAd(string sozcuk) { return !Siradan.Contains(sozcuk) && !KulupSozu.IsMatch(sozcuk); }

        public static List<string> Anahtarlar(string baslik)
        {
            var sonuc = new List<string>();
            foreach (Match m in Sozcuk.Matches(Yazi.Sade(baslik)))
            {
                string s = m.Value;
                int kesme = s.IndexOf('\'');
                if (kesme > 0) s = s.Substring(0, kesme);
                if (s.Length < 4 || Siradan.Contains(s) || s.All(char.IsDigit)) continue;
                if (s.StartsWith("transfer") || KulupSozu.IsMatch(s)) continue;
                if (!sonuc.Contains(s)) sonuc.Add(s);
            }
            return sonuc;
        }

        public static bool Ayni(List<string> a, List<string> b)
        {
            return a.Any(x => b.Any(y => x == y
                || (x.Length >= 5 && y.StartsWith(x, StringComparison.Ordinal) && y.Length - x.Length <= 3)
                || (y.Length >= 5 && x.StartsWith(y, StringComparison.Ordinal) && x.Length - y.Length <= 3)));
        }
    }

    // Kulübü yazmayan haber için ("Hadj Moussa gündemi sıcak"): aynı kişiyi kulübüyle anan öteki haberlere bakar.
    class KulupTahmini
    {
        static readonly Regex AdSoyad = new Regex(@"(?<!\p{L})\p{Lu}\p{Ll}+(?:[ -]\p{Lu}\p{Ll}+)+(?!\p{L})", RegexOptions.Compiled);
        static readonly Regex Sozcuk = new Regex(@"(?<![\p{L}'’])\p{L}{2,}", RegexOptions.Compiled);

        static readonly Regex TekAd = new Regex(@"(?<=[\p{L}\d'’,] )\p{Lu}\p{Ll}{4,}(?!\p{L})", RegexOptions.Compiled);

        readonly Dictionary<string, List<List<string>>> kisiler = new Dictionary<string, List<List<string>>>();     // "hadj moussa" -> onu anan haberlerin kulüpleri
        readonly Dictionary<string, HashSet<string>> soyadlar = new Dictionary<string, HashSet<string>>();          // "moussa" -> "hadj moussa"
        readonly HashSet<string> muhabirAdlari;

        public KulupTahmini(HashSet<string> muhabirAdlari) { this.muhabirAdlari = muhabirAdlari; }

        static string Metin(Haber h) { return h.metin + (h.alinti == null ? "" : "\n" + h.alinti.metin); }

        public void Ogren(Haber h, List<string> kulupler)
        {
            string metin = Metin(h);
            List<string> sozcukler = Sozcuk.Matches(metin).Cast<Match>().Select(m => m.Value).ToList();
            // Her Sözcüğü Büyük Yazılan başlıkta hangisinin özel ad olduğu anlaşılmaz.
            if (sozcukler.Count(s => char.IsUpper(s[0])) > sozcukler.Count * 0.6) return;

            var adlar = new HashSet<string>();
            foreach (Match m in AdSoyad.Matches(metin))
            {
                string[] p = Yazi.Sade(m.Value).Split(' ', '-');
                for (int i = 1; i < p.Length; i++)
                {
                    if (!Hikaye.OzelAd(p[i - 1]) || !Hikaye.OzelAd(p[i]) || (muhabirAdlari.Contains(p[i - 1]) && muhabirAdlari.Contains(p[i]))) continue;
                    adlar.Add(p[i - 1] + " " + p[i]);
                }
            }
            // Çoğu haber yalnız soyadını yazar. Cümle başındaki sözcük zaten büyük harfle başladığı için sayılmaz.
            foreach (Match m in TekAd.Matches(metin))
            {
                string s = Yazi.Sade(m.Value);
                if (Hikaye.OzelAd(s) && !muhabirAdlari.Contains(s)) adlar.Add(s);
            }
            foreach (string ad in adlar)
            {
                if (!kisiler.ContainsKey(ad)) kisiler[ad] = new List<List<string>>();
                kisiler[ad].Add(kulupler);
                if (!ad.Contains(' ')) continue;
                string soyad = ad.Split(' ')[1];
                if (!soyadlar.ContainsKey(soyad)) soyadlar[soyad] = new HashSet<string>();
                soyadlar[soyad].Add(ad);
            }
        }

        public List<string> Bul(Haber h)
        {
            string[] p = Sozcuk.Matches(Metin(h)).Cast<Match>().Where(m => char.IsUpper(m.Value[0])).Select(m => Yazi.Sade(m.Value)).ToArray();
            var sonuc = new HashSet<string>();
            for (int i = 0; i < p.Length; i++)
            {
                HashSet<string> adaylar;
                if (i > 0) KulupleriEkle(p[i - 1] + " " + p[i], sonuc);
                // Yalnız soyadı yazılmışsa, o soyadı taşıyan tek kişi olmalı.
                if (p[i].Length < 5 || muhabirAdlari.Contains(p[i])) continue;
                if (!soyadlar.TryGetValue(p[i], out adaylar) || adaylar.Count == 1) KulupleriEkle(p[i], sonuc);
            }
            return Siniflandirici.Sirala(sonuc);
        }

        // Kulüp, kişiyi anan haberlerin en az ikisinde ve en az yarısında geçmeli.
        void KulupleriEkle(string ad, HashSet<string> sonuc)
        {
            List<List<string>> haberler;
            if (!kisiler.TryGetValue(ad, out haberler)) return;
            foreach (var k in haberler.SelectMany(l => l).GroupBy(k => k))
            {
                if (k.Count() >= 2 && k.Count() * 2 >= haberler.Count) sonuc.Add(k.Key);
            }
        }
    }
}

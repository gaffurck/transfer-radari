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
            @"kontrat|mutabakat|prensip|here we go|hos geldin|hosgeldin|hayirli olsun)" +
            @"|milyon (?:euro|avro|dolar|€)|\d\s?m€|m €|€|\bmn\b" +
            @"|'(?:[dt][ae]|y?[ae])[^a-z0-9\n]*(?:\n|$)",      // "Balogun Fenerbahçe'de!", "Rota İstanbul'a ✈️"
            RegexOptions.Compiled);

        static readonly Regex FutbolSozu = new Regex(
            @"(?<![a-z0-9])(?:besiktas|galatasaray|fenerbahce|trabzonspor|samsunspor|goztepe|super lig|futbol|derbi|teknik direktor|golcu|" +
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
            Kulup("gs", @"galatasaray|(?<![a-z0-9])gs(?![a-z0-9])|sari.kirmizi|cimbom"),
            Kulup("ts", @"trabzonspor|(?<![a-z0-9])ts(?![a-z0-9])|bordo.mavi")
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
            h.kulupler = Kulupler.Where(k => k.Value.IsMatch(sade)).Select(k => k.Key).ToList();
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
            "yonetim yonetimi yonetimin yonetici ozbek dursun serdal adali sadettin saran").Split(' '));

        static readonly Regex Sozcuk = new Regex(@"[a-z0-9]+(?:'[a-z]+)?", RegexOptions.Compiled);

        public static List<string> Anahtarlar(string baslik)
        {
            var sonuc = new List<string>();
            foreach (Match m in Sozcuk.Matches(Yazi.Sade(baslik)))
            {
                string s = m.Value;
                int kesme = s.IndexOf('\'');
                if (kesme > 0) s = s.Substring(0, kesme);
                if (s.Length < 4 || Siradan.Contains(s) || s.All(char.IsDigit)) continue;
                if (s.StartsWith("transfer")) continue;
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
}

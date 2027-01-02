using System;
using System.Collections.Generic;

namespace TransferRadari
{
    // Alan adları, arayüze giden ve diske yazılan JSON ile birebir aynıdır.

    public class Gorsel
    {
        public string tur;      // "foto" ya da "video"
        public string adres;
        public int en;
        public int boy;
    }

    public class Bag
    {
        public string gorunen;
        public string adres;
    }

    public class Alinti
    {
        public string ad;
        public string kullanici;
        public string metin;
        public string baglanti;
        public List<Gorsel> gorseller = new List<Gorsel>();
    }

    public class Haber
    {
        public string kimlik;
        public string tur;              // "x" (tweet) ya da "haber" (haber sitesi)
        public List<string> muhabirler = new List<string>();   // X kullanıcı adları, küçük harf
        public string metin;
        public string baglanti;
        public long zaman;              // yayın anı, Unix ms
        public long gelis;              // bu bilgisayara düştüğü an, Unix ms
        public string kaynak;           // haber sitesinin adı
        public string grup;             // aynı olayı yazan siteler aynı grupta
        public string rtAd;             // yeniden paylaşımsa asıl sahibi
        public string rtKullanici;
        public Alinti alinti;
        public List<Bag> baglar = new List<Bag>();
        public List<Gorsel> gorseller = new List<Gorsel>();
        public bool transfer;
        public bool ozel;
        public List<string> kulupler = new List<string>();     // bjk, fb, gs, ts, samsunspor... (bkz. Siniflandirici.Kulupler)
    }

    public class Muhabir
    {
        public string ad;
        public string kullanici;        // @ olmadan
        public List<string> yazimlar = new List<string>();     // haber sitelerindeki yazılışları
        public bool karisik;            // aynı adı taşıyan başka kişiler haberlere çıkıyor
        public string resim;
        public bool tanindi;            // tweetleri en az bir kez okundu; ilk okuma bildirim yağdırmasın

        public string Anahtar() { return kullanici.ToLowerInvariant(); }
    }

    public class PencereYeri
    {
        public int x;
        public int y;
        public int en;
        public int boy;
        public bool buyuk;
    }

    public class Ayarlar
    {
        public bool bildirim = true;
        public bool yalnizTransferBildir = true;
        public bool bildirimSesi = true;
        public bool haberSiteleri = true;
        public string tema = "";        // "acik" ya da "koyu"; boşsa Windows'un ayarına uyar
        public bool baslangictaAc;
        public int xAraligi = 2;        // dakika
        public bool xGirisli;           // kullanıcı X'e girdi (yalnızca X girişsiz göstermezse gerekir)
        public bool tepsiAnlatildi;
        public bool kurulumGoruldu;     // ilk açılıştaki kısayol önerisi kapatıldı
        public long sonGorulme;
        public PencereYeri pencere;
        public List<Muhabir> muhabirler = new List<Muhabir>();

        public static List<Muhabir> Baslangictakiler()
        {
            return new List<Muhabir>
            {
                Yeni("Yağız Sabuncuoğlu", "yagosabuncuoglu", false),
                Yeni("Ersin Albayrak", "ersinalbayraak", false),
                Yeni("Ertan Süzgün", "ertansuzgun", false),
                Yeni("Onur Taşcıoğlu", "OnurTascioglu", true, "Onur Taşçıoğlu"),
                Yeni("Doğan Gündoğdu", "dogangundogdutv", false),
                Yeni("Mustafa Karataş", "MustafaKratas", true),
                Yeni("Murat Özen", "Muratozen1903", true),
                Yeni("Sercan Dikme", "sercan_dikme", false),
                // Anadolu kulüplerini de yazanlar
                Yeni("Salim Manav", "Salimmanav", false),
                Yeni("Reşat Can Özbudak", "resatcan_ozbdak", false),
                Yeni("Fikret Gül", "FikreetGul", true),
                // Tek kulübü yakından izleyenler
                Yeni("Gürkan Sarıkaya", "gurkansarikaya0", true),       // Samsunspor
                Yeni("Halil Yılmazer", "halilylmzrr", true),            // Konyaspor
                Yeni("Umut Karagöz", "UmutKaragoz_", true),             // Kocaelispor
                Yeni("Mustafa Özzorlar", "MustafaOzzorlar", true),      // Gaziantep FK
                Yeni("Engin Kocabıyık", "Journalist06", true),          // Gençlerbirliği
                Yeni("Murat Kaya", "muratkamed", true)                  // Diyarbakır Temsilcisi
            };
        }

        static Muhabir Yeni(string ad, string kullanici, bool karisik, params string[] baskaYazimlar)
        {
            var m = new Muhabir();
            m.ad = ad;
            m.kullanici = kullanici;
            m.karisik = karisik;
            m.yazimlar.Add(ad);
            m.yazimlar.AddRange(baskaYazimlar);
            return m;
        }
    }

    static class Zaman
    {
        static readonly DateTime Sifir = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public const long Dakika = 60L * 1000;
        public const long Saat = 60L * Dakika;
        public const long Gun = 24L * Saat;

#if DENEME
        public static long Kayma;       // deneme, zamanı ileri sarabilsin
        public static long Simdi { get { return Ms(DateTime.UtcNow) + Kayma; } }
#else
        public static long Simdi { get { return Ms(DateTime.UtcNow); } }
#endif

        public static long Ms(DateTime utc)
        {
            return (long)(utc - Sifir).TotalMilliseconds;
        }
    }
}

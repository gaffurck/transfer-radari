using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TransferRadari
{
    // Kulüp etiketleri, haber gruplaması ve X turlarının arası. Çalıştırmak için: kaynak\test.ps1
    static class Testler
    {
        static int kalan, sira;

        static void Esit(string ad, string beklenen, string gelen)
        {
            bool oldu = beklenen == gelen;
            if (!oldu) kalan++;
            Console.WriteLine((oldu ? "GECTI " : "KALDI ") + ad + (oldu ? "" : " | beklenen: " + beklenen + " | gelen: " + gelen));
        }

        static Haber Yeni(string metin)
        {
            var h = new Haber();
            h.kimlik = "g:" + sira++;
            h.tur = "haber";
            h.metin = metin;
            h.zaman = Zaman.Simdi - 1000;
            h.muhabirler.Add("test");
            return h;
        }

        static void Kulup(string metin, string beklenen)
        {
            Haber h = Yeni(metin);
            Siniflandirici.Isaretle(h);
            Esit("kulup: " + metin, beklenen, string.Join(",", h.kulupler));
        }

        static void Grup(string ad, string eklenenMuhabir, int beklenen, params string[] basliklar)
        {
            string klasor = Path.Combine(Path.GetTempPath(), "radar-test-yok");      // Kaydet çağrılmadığı için diske bir şey yazılmaz
            var depo = new Depo(klasor);
            if (eklenenMuhabir != null)
            {
                depo.Ayarlar.muhabirler.Add(new Muhabir { ad = eklenenMuhabir, kullanici = "test", yazimlar = new List<string> { eklenenMuhabir } });
            }
            foreach (string b in basliklar) depo.Ekle(Yeni(b));
            Esit("grup: " + ad, beklenen.ToString(), depo.Haberler.Select(h => h.grup).Distinct().Count().ToString());
        }

        static void Transfer(string metin, bool beklenen)
        {
            Haber h = Yeni(metin);
            Siniflandirici.Isaretle(h);
            Esit("transfer: " + metin, beklenen.ToString(), h.transfer.ToString());
        }

        // Son metnin kulübü, önceki haberlerden çıkarılabiliyor mu?
        static void Tahmin(string ad, string beklenen, string metin, params string[] oncekiler)
        {
            var depo = new Depo(Path.Combine(Path.GetTempPath(), "radar-test-yok"));
            foreach (string o in oncekiler) depo.Ekle(Yeni(o));
            Haber h = Yeni(metin);
            depo.Ekle(h);
            depo.KulupleriTamamla();
            depo.KulupleriTamamla();      // ikinci geçiş sonucu değiştirmemeli: tahmin, başka tahmine kanıt olmaz
            Esit("tahmin: " + ad, beklenen, string.Join(",", h.kulupler));
        }

        // Bir tur bittikten sonra kaç saniye beklenir? Her satır: istek adı, turda harcanan, kalan pay, dolmasına kalan saniye.
        static void Pay(string ad, int beklenen, params object[][] istekler)
        {
            var pay = new XPayi();
            pay.Harcandi("UserByScreenName", 149, 900000);      // önceki turdan kalan sayım yeni turu etkilememeli
            pay.TurBasladi();
            foreach (object[] i in istekler)
            {
                for (int n = (int)i[1] - 1; n >= 0; n--) pay.Harcandi((string)i[0], (int)i[2] + n, (int)i[3] * 1000L);
            }
            Esit("pay: " + ad, beklenen.ToString(), (pay.SonrakiTur(0) / 1000).ToString());
        }

        static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            Kulup("Beşiktaş, Fenerbahçe, Galatasaray ve Trabzonspor istiyor", "bjk,fb,gs,ts");
            Kulup("Alanyaspor'da ayrılık", "alanyaspor");
            Kulup("Amedspor yeni golcüsünü duyurdu", "amed");
            Kulup("Diyarbakır temsilcisi imzayı attırdı", "amed");
            Kulup("RAMS Başakşehir'den hamle", "basaksehir");
            Kulup("Çorum FK stoper transfer etti", "corum");
            Kulup("Erzurumspor FK kiraladı", "erzurumspor");
            Kulup("Eyüpspor'a yeni kaleci", "eyupspor");
            Kulup("Gaziantep FK teklifi reddetti", "gaziantep");
            Kulup("Gençlerbirliği'nden açıklama", "genclerbirligi");
            Kulup("Göztepe Romulo için teklif aldı", "goztepe");
            Kulup("Kasımpaşa'nın yeni transferi", "kasimpasa");
            Kulup("Kocaelispor bitirdi", "kocaelispor");
            Kulup("KONYASPOR İMZAYI ATTIRDI", "konyaspor");
            Kulup("Çaykur Rizespor'da imza", "rizespor");
            Kulup("Samsunspor Musaba transferi için anlaştı", "samsunspor");

            Kulup("Göztepe'de ayrılık! Sarı-kırmızılılar anlaştı", "goztepe");
            Kulup("Sarı-kırmızılılar imzayı attırdı", "gs");
            Kulup("Galatasaray, Göztepe'den istedi", "gs,goztepe");
            Kulup("Sizce yorumu doğru mu, Amedeo geliyor", "");

            Grup("hazır listedeki muhabir", null, 2, "Yağız Sabuncuoğlu açıkladı: Osimhen için teklif", "Yağız Sabuncuoğlu duyurdu: Rafa Silva ayrılıyor");
            Grup("sonradan eklenen muhabir", "Kerem Örnekoğlu", 2, "Kerem Örnekoğlu açıkladı: Osimhen için teklif", "Kerem Örnekoğlu duyurdu: Rafa Silva ayrılıyor");
            Grup("aynı Anadolu kulübü, ayrı oyuncu", null, 2, "Konyaspor Muleka için teklif yaptı", "Konyaspor Bjorlo ile anlaştı");
            Grup("sporla bitmeyen kulüp, ayrı oyuncu", null, 2, "Gençlerbirliği Niang için teklif yaptı", "Gençlerbirliği Koita ile anlaştı");
            Grup("alt lig kulübü, ayrı oyuncu", null, 2, "Sakaryasporlu Muleka için teklif", "Sakaryaspor Bjorlo ile anlaştı");
            Grup("sıradan söz: devreye girdi", null, 2, "Vaclav Cerny için Schalke 04 devreye girdi", "Fenerbahçe, Balogun için devreye girdi");
            Grup("sıradan söz: bölge ekibi", null, 2, "Karadeniz ekibi Musaba için anlaştı", "Karadeniz ekibi Bjorlo ile görüşüyor");
            Grup("aynı oyuncu yine birleşir", null, 1, "Samsunspor Musaba için anlaştı", "Musaba transferinde Samsunspor'dan hamle");

            Esit("futbol haberi: Anadolu kulübü", "True", Siniflandirici.FutbolHaberi("Konyaspor Bjorlo ile anlaştı").ToString());
            Esit("futbol haberi: Başakşehir", "True", Siniflandirici.FutbolHaberi("Başakşehir Bjorlo ile anlaştı").ToString());
            Esit("futbol haberi: ilgisiz", "False", Siniflandirici.FutbolHaberi("Konya'da konferans verdi").ToString());

            Kulup("Kulübüne destek vermek isteyen Gençlerbirlikliler gereğini yapacaktır", "genclerbirligi");
            Kulup("Mutlu yıllar Alkaralar", "genclerbirligi");
            Haber alintili = Yeni("Bir kulüpten daha fazlası...");
            alintili.alinti = new Alinti { kullanici = "Kocaelispor", metin = "Yeni yıla hastanede giren çocukları ziyaret ettik" };
            Siniflandirici.Isaretle(alintili);
            Esit("kulup: alıntılanan hesap kulübün kendisi", "kocaelispor", string.Join(",", alintili.kulupler));
            Haber paylasilan = Yeni("Hayırlı olsun");
            paylasilan.rtKullanici = "amedskofficial";
            Siniflandirici.Isaretle(paylasilan);
            Esit("kulup: paylaşılan hesap kulübün kendisi", "amed", string.Join(",", paylasilan.kulupler));

            Transfer("Genç futbolcu Kocaelispor’a geri döndü! mavikocaeli.com.tr/genc-futbolcu", true);
            Transfer("Kocaelispor’da hareketli günler başlıyor mavikocaeli.com.tr/kocaelisporda", true);
            Transfer("İyi ki doğdun Eren. İYİ Kİ VARSIN.", false);
            Transfer("Güne çok acı bir haberle uyandık, çok geçmiş olsun", false);

            const string M1 = "Beşiktaş, Hadj Moussa için teklifini yükseltti", M2 = "Hadj Moussa bu hafta Beşiktaş ile masaya oturuyor";
            Tahmin("oyuncunun adı ve soyadı", "bjk", "Hadj Moussa gündemi sıcak, geliyorum", M1, M2);
            Tahmin("yalnız soyadı", "bjk", "Moussa transferinde son durum", M1, M2);
            Tahmin("büyük harfle yazılmış", "bjk", "HADJ MOUSSA GELİYOR", M1, M2);
            Tahmin("haberlerde hep yalnız soyadı geçiyor", "gs", "Sabuncuoğlu'na göre Kislyak transferi ödeme planına bağlı",
                "Galatasaray, Kislyak için temaslarını hızlandıracak", "Süper kupa maçından sonra Galatasaray Kislyak için masaya oturacak");
            Tahmin("şehir adı kişi değil", "", "Antalya kampı pazartesi başlıyor", "Beşiktaş kafilesi Antalya yolunda", "Beşiktaş bu yıl Antalya kampında üç maç yapacak");
            Tahmin("gün adı kişi değil", "", "Toplantı 4 Ocak Pazartesi günü", "Beşiktaş 4 Ocak Pazartesi günü toplanıyor", "Beşiktaş için karar Pazartesi günü");
            Tahmin("tur adı kişi değil", "", "Yarı Final biletleri tükendi", "Konyaspor, Süper Kupa Yarı Final maçına hazır", "Konyaspor için Süper Kupa Yarı Final günü");
            Tahmin("tek habere güvenilmez", "", "Hadj Moussa gündemi sıcak", M1);
            Tahmin("iki kulüp birden istiyor", "gs,amed", "Sefa Gülay için bonservis belli oldu",
                "Sefa Gülay için Galatasaray ve Amedspor devrede", "Amedspor ile Galatasaray, Sefa Gülay için yarışıyor");
            Tahmin("bir kez anılan kulüp sayılmaz", "bjk", "Hadj Moussa gündemi sıcak", M1, M2, "Fenerbahçe de Hadj Moussa ile ilgilendi");
            Tahmin("kulübü yazan haber olduğu gibi kalır", "fb", "Fenerbahçe, Hadj Moussa için devreye girdi", M1, M2);
            Tahmin("lig adı kişi değil", "", "Süper Lig limitleri açıklandı", "Amedspor Süper Lig için hazır", "Süper Lig ekibi Amedspor kampta");
            Tahmin("muhabirin adı kulübü göstermez", "", "Salim Manav canlı yayında", "Beşiktaş haberini Salim Manav verdi", "Salim Manav: bu iş Beşiktaş için bitti");
            Tahmin("aynı soyadlı iki kişi karışmaz", "", "Gökhan Kaplan imzayı attı",
                "Galatasaray, Berkay Kaplan için görüştü", "Berkay Kaplan kararını Galatasaray için verdi", "Rizespor, Gökhan Kaplan ile anlaştı");
            Tahmin("her sözcüğü büyük yazılan başlıktan ad öğrenilmez", "", "Kamp Dönemi Hakkındaki Detaylar",
                "Beşiktaş Kamp Programı Hakkındaki Detaylar Belli", "Beşiktaş İçin Hakkındaki Detaylar Ortaya Çıktı");

            List<Muhabir> hazir = Ayarlar.Baslangictakiler();
            Esit("hazır liste: kullanıcı adları geçerli", "", string.Join(",", hazir.Select(m => m.kullanici).Where(k => !System.Text.RegularExpressions.Regex.IsMatch(k, "^[A-Za-z0-9_]{1,15}$"))));
            Esit("hazır liste: tekrar yok", hazir.Count.ToString(), hazir.Select(m => m.Anahtar()).Distinct().Count().ToString());
            Esit("hazır liste: X'in payıyla 5 dakikada bir bakılabilir (en çok 25)", "True", (hazir.Count <= 25).ToString());

            Pay("istek yoksa beklenmez", 0);
            Pay("on muhabirin payı eşit dağılır", 120, new object[] { "UserByScreenName", 20, 130, 840 });
            Pay("en çabuk bitecek pay belirler", 120, new object[] { "UserByScreenName", 20, 130, 840 }, new object[] { "UserOriginalsTimeline", 10, 240, 840 });
            Pay("bir tura yetmeyen pay dolana kadar beklenir", 300, new object[] { "UserByScreenName", 20, 10, 300 });
            Pay("biten pay dolana kadar beklenir", 300, new object[] { "UserByScreenName", 20, 0, 300 });
            Pay("dolum anı geçmişse beklenmez", 0, new object[] { "UserByScreenName", 20, 0, -5 });

            Console.WriteLine(kalan == 0 ? "Hepsi geçti" : kalan + " test kaldı");
            return kalan == 0 ? 0 : 1;
        }
    }
}

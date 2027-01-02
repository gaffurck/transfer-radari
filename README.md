# Transfer Radarı

Seçtiğin spor muhabirlerinin X'te (eski adıyla Twitter) paylaştığı transfer haberlerini bilgisayarına getiren Windows uygulaması. Yeni haber çıkınca bildirim gösterir. X hesabı gerekmez.

## Yenilikler

- **Anadolu kulüpleri eklendi.** Dört büyüklerin yanına 14 kulüp geldi: Alanyaspor, Başakşehir, Çorum FK, Diyarbakır Temsilcisi, Erzurumspor, Eyüpspor, Gaziantep FK, Gençlerbirliği, Göztepe, Kasımpaşa, Kocaelispor, Konyaspor, Rizespor ve Samsunspor. Haberlerin üstündeki kulüp düğmelerini yana kaydırınca görünürler. Bu kulüpleri yazan muhabirler de hazır listede.
- **Kulüp eşleşmesi eklendi.** Kulübü yazmayan haber, aynı kişiyi kulübüyle anan öteki haberlere bakılarak etiketlenir. Örnek: "Hadj Moussa gündemi sıcak" haberi Beşiktaş etiketi alır.
- **Açık/koyu mod eklendi.** Ayarlar'daki **Görünüm** bölümünden seçilir.

## Kurulum

1. Bu sayfadaki yeşil **Code** düğmesine, sonra **Download ZIP**'e bas.
2. İnen ZIP'i bir klasöre çıkar. Program ZIP'in içinden çalışmaz.
3. Klasördeki `TransferRadari.exe` dosyasını aç.

Windows "kişisel bilgisayarınızı korudu" diye uyarırsa **Ek bilgi**'ye, sonra **Yine de çalıştır**'a bas. Program imzalı olmadığı için Windows onu tanımıyor. İndirilmiş kopyanın açılışı bu denetim yüzünden birkaç saniye uzayabilir.

Windows 10 ya da 11'in 64 bit sürümü gerekir. Windows 11'de gereken her şey hazırdır; Windows 10'da Microsoft Edge WebView2 eksikse program bunu söyler.

## Kullanım

- Muhabirleri programın içinden ekleyip çıkarabilirsin.
- Açık ya da koyu modu Ayarlar'daki **Görünüm** bölümünden seçebilirsin. **Otomatik**, Windows'un ayarına uyar.
- Pencereyi kapatınca program saatin yanında çalışmaya devam eder. Tamamen kapatmak için simgesine sağ tıklayıp **Çıkış**'ı seç.
- Ayarların ve gelen haberler programın yanındaki `veri` klasöründe durur. Programı başkasına verirken bu klasörü verme.

## Klasörler

| Klasör | İçinde ne var |
| --- | --- |
| `kaynak` | Programın C# kaynak kodu |
| `bilesenler` | Arayüz dosyaları, simge ve Microsoft WebView2 |

Kaynaktan derlemek için ek program gerekmez:

```powershell
powershell -ExecutionPolicy Bypass -File kaynak\derle.ps1
```

## Bilmen gerekenler

Tweetler X'in herkese açık profil sayfalarından okunur. X, kullanım koşullarında izinsiz otomatik okumayı yasaklıyor. Bu programın X'le bir bağlantısı yoktur.

`bilesenler` klasöründeki WebView2 dosyaları Microsoft'undur. Lisansı `bilesenler/WebView2-LICENSE.txt` dosyasındadır.

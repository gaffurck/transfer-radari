using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Linq;
using Microsoft.Win32;
using Windows.UI.Notifications;

namespace TransferRadari
{
    // Windows bildirimleri. Windows'un bildirim servisi reddederse saatin yanındaki simgeden balon gösterir.
    class Bildirimci
    {
        public const string UygulamaKimligi = "TransferRadari.Masaustu";

        readonly NotifyIcon tepsi;
        readonly SynchronizationContext arayuz;
        readonly List<ToastNotification> acik = new List<ToastNotification>();
        string balonKimligi;

        public event Action<string> Tiklandi;

        public Bildirimci(NotifyIcon tepsi, SynchronizationContext arayuz, string simgeYolu)
        {
            this.tepsi = tepsi;
            this.arayuz = arayuz;
            tepsi.BalloonTipClicked += (s, e) => Tikla(balonKimligi);
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + UygulamaKimligi))
                {
                    k.SetValue("DisplayName", "Transfer Radarı");
                    k.SetValue("IconUri", simgeYolu);
                }
            }
            catch (Exception ex)
            {
                Gunluk.Hata("bildirim kaydı", ex);
            }
        }

        // Bildirimler Windows ayarlarından kapatılmış mı?
        public bool WindowsKapatmis
        {
            get
            {
                try
                {
                    return ToastNotificationManager.CreateToastNotifier(UygulamaKimligi).Setting != NotificationSetting.Enabled;
                }
                catch (Exception)
                {
                    return false;       // Windows bu programı ancak ilk bildirimden sonra tanıyor
                }
            }
        }

        // Program kapalıyken eski bildirime tıklamak bir şey açmaz; bildirim merkezinde kalmasınlar.
        public void Temizle()
        {
            try
            {
                ToastNotificationManager.History.Clear(UygulamaKimligi);
            }
            catch (Exception) { }       // hiç bildirim gösterilmediyse temizlenecek bir şey de yok
        }

#if DENEME
        public bool YalnizYaz;      // senaryolarda ekrana bildirim çıkmaz, günlüğe yazılır
#endif

        // kimlik: tıklanınca gösterilecek haber; null ise yalnızca pencere açılır.
        public void Goster(string kimlik, string baslik, string metin, string resimYolu, bool sesli)
        {
#if DENEME
            if (YalnizYaz)
            {
                Gunluk.Yaz("BİLDİRİM " + baslik + " | " + metin + " | ses=" + sesli + " resim=" + (resimYolu != null) + " kimlik=" + kimlik);
                return;
            }
#endif
            try
            {
                var bag = new XElement("binding", new XAttribute("template", "ToastGeneric"),
                    new XElement("text", new XAttribute("hint-maxLines", "1"), baslik),
                    new XElement("text", metin));
                if (resimYolu != null)
                {
                    bag.Add(new XElement("image", new XAttribute("placement", "appLogoOverride"), new XAttribute("hint-crop", "circle"),
                        new XAttribute("src", new Uri(resimYolu).AbsoluteUri)));
                }
                var kok = new XElement("toast", new XElement("visual", bag));
                if (!sesli) kok.Add(new XElement("audio", new XAttribute("silent", "true")));

                var belge = new Windows.Data.Xml.Dom.XmlDocument();
                belge.LoadXml(kok.ToString(SaveOptions.DisableFormatting));

                var bildirim = new ToastNotification(belge);
                bildirim.Activated += (s, e) => arayuz.Post(d => Tikla(kimlik), null);
#if DENEME
                bildirim.Dismissed += (s, e) => Gunluk.Yaz("bildirim ekrandan kalktı: " + e.Reason);
                bildirim.Activated += (s, e) => Gunluk.Yaz("bildirime tıklandı");
#endif
                bildirim.Failed += (s, e) =>
                {
                    string neden = e.ErrorCode == null ? "?" : e.ErrorCode.Message;
                    arayuz.Post(d =>
                    {
                        Gunluk.Yaz("Windows bildirimi gösterilemedi (" + neden + "), balon kullanılıyor");
                        Balon(kimlik, baslik, metin);
                    }, null);
                };
                acik.Add(bildirim);     // tıklama olayı çalışsın diye elde tutulur
                if (acik.Count > 30) acik.RemoveAt(0);

                ToastNotificationManager.CreateToastNotifier(UygulamaKimligi).Show(bildirim);
            }
            catch (Exception ex)
            {
                Gunluk.Hata("Windows bildirimi, balon kullanılıyor", ex);
                Balon(kimlik, baslik, metin);
            }
        }

        void Balon(string kimlik, string baslik, string metin)
        {
            balonKimligi = kimlik;
            tepsi.ShowBalloonTip(8000, Yazi.Kisalt(baslik, 60), Yazi.Kisalt(metin, 240), ToolTipIcon.None);
        }

        void Tikla(string kimlik)
        {
            if (Tiklandi != null) Tiklandi(kimlik);
        }
    }
}

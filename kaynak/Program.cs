using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Transfer Radarı")]
[assembly: AssemblyProduct("Transfer Radarı")]
[assembly: AssemblyDescription("Seçili muhabirlerin transfer haberlerini masaüstüne getirir")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace TransferRadari
{
    class Secenekler
    {
        public string Exe;
        public string Bilesenler;
        public string Simge;
        public string VeriKlasoru;
        public string TarayiciKlasoru;      // gömülü tarayıcının önbelleği; kaybolursa yeniden oluşur
        public string TekKopyaAdi = "TransferRadari";
        public bool Tepside;       // --tepsi: pencere açmadan saatin yanında başla
        public bool Sessiz;         // yalnızca deneme sürümünde
        public bool XKapali { get; set; }       // yalnızca deneme sürümünde

        public static Secenekler Coz(string[] args)
        {
            var s = new Secenekler();
            s.Exe = Assembly.GetExecutingAssembly().Location;
            string kok = Path.GetDirectoryName(s.Exe);
            s.Bilesenler = Path.Combine(kok, "bilesenler");
            s.Simge = Path.Combine(s.Bilesenler, "simge.ico");
            s.VeriKlasoru = YazilabilirKlasor(Path.Combine(kok, "veri"));
            s.TarayiciKlasoru = Path.Combine(YerelKlasor(), "tarayici");
            s.Tepside = Array.IndexOf(args, "--tepsi") >= 0;
            s.Sessiz = false;
            return s;
        }

        // Veriler programın yanında durur; orası yazmaya kapalıysa kullanıcının uygulama verileri klasörüne geçer.
        static string YazilabilirKlasor(string istenen)
        {
            try
            {
                Directory.CreateDirectory(istenen);
                string deneme = Path.Combine(istenen, ".yazma-denemesi");
                File.WriteAllText(deneme, "");
                File.Delete(deneme);
                return istenen;
            }
            catch (Exception)
            {
                Directory.CreateDirectory(YerelKlasor());
                return YerelKlasor();
            }
        }

        static string YerelKlasor()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TransferRadari");
        }
    }

    static class Program
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string kimlik);

        [DllImport("user32.dll")]
        static extern bool AllowSetForegroundWindow(int surec);

        [STAThread]
        static void Main(string[] args)
        {
            Secenekler secenekler = Secenekler.Coz(args);
#if DENEME
            Deneme.Hazirla(secenekler, args);
#endif
            Gunluk.Baslat(secenekler.VeriKlasoru);

            // Aynı anda tek kopya: ikinci kez açılırsa çalışan pencere öne gelir.
            string ad = @"Local\" + secenekler.TekKopyaAdi;
            bool ilk;
            using (var kilit = new Mutex(true, ad, out ilk))
            using (var goster = new EventWaitHandle(false, EventResetMode.AutoReset, ad + "-goster"))
            {
                if (!ilk)
                {
                    const int Herkes = -1;
                    AllowSetForegroundWindow(Herkes);
                    goster.Set();
                    return;
                }
                SetCurrentProcessExplicitAppUserModelID(Bildirimci.UygulamaKimligi);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Gunluk.Hata("beklenmeyen", e.Exception);

                using (var uygulama = new Uygulama(secenekler, goster))
                {
#if DENEME
                    Deneme.Baslat(uygulama, args);
#endif
                    Application.Run(uygulama);
                }
            }
        }
    }

    static class Baslangic
    {
        const string CalistirAnahtari = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Ad = "TransferRadari";

        public static bool Ayarla(bool acik, string exe)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(CalistirAnahtari))
                {
                    if (acik) k.SetValue(Ad, "\"" + exe + "\" --tepsi");
                    else k.DeleteValue(Ad, false);
                }
                return true;
            }
            catch (Exception ex)
            {
                Gunluk.Hata("başlangıç ayarı", ex);
                return false;
            }
        }

        internal static string Masaustu = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        static string KisayolYolu { get { return Path.Combine(Masaustu, "Transfer Radarı.lnk"); } }

        public static bool KisayolVar { get { return File.Exists(KisayolYolu); } }

        public static void KisayoluTazele(string exe)
        {
            try
            {
                if (!KisayolVar) return;
                var bag = (IShellLinkW)new ShellLink();
                ((IPersistFile)bag).Load(KisayolYolu, 0);
                var hedef = new StringBuilder(1024);
                bag.GetPath(hedef, hedef.Capacity, IntPtr.Zero, 0);
                if (!string.Equals(hedef.ToString(), exe, StringComparison.OrdinalIgnoreCase)) MasaustuKisayolu(exe);
            }
            catch (Exception ex)
            {
                Gunluk.Hata("kısayol tazeleme", ex);
            }
        }

        public static void MasaustuKisayolu(string exe)
        {
            var bag = (IShellLinkW)new ShellLink();
            bag.SetPath(exe);
            bag.SetWorkingDirectory(Path.GetDirectoryName(exe));
            bag.SetDescription("Muhabirlerden gelen transfer haberleri");
            bag.SetIconLocation(exe, 0);
            ((IPersistFile)bag).Save(KisayolYolu, true);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dosya, int uzunluk, IntPtr veri, uint bayrak);
            void GetIDList(out IntPtr liste);
            void SetIDList(IntPtr liste);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder ad, int uzunluk);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string ad);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder klasor, int uzunluk);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string klasor);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arg, int uzunluk);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arg);
            void GetHotkey(out short tus);
            void SetHotkey(short tus);
            void GetShowCmd(out int komut);
            void SetShowCmd(int komut);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder yol, int uzunluk, out int sira);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string yol, int sira);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string yol, uint ayrilmis);
            void Resolve(IntPtr pencere, uint bayrak);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string dosya);
        }
    }
}

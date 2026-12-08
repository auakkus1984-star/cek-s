using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using Cekus.Data;
using Cekus.Services;
using Cekus.Views;

namespace Cekus
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var tr = new CultureInfo("tr-TR");

            // Kurulum programından çağrılan sessiz sunucu hazırlığı (pencere açmaz)
            if (e.Args.Length >= 2 && e.Args[0] == "--sunucu-kur")
            {
                CultureInfo.DefaultThreadCurrentCulture = tr;
                Thread.CurrentThread.CurrentCulture = tr;
                Shutdown(SunucuKurulum.Calistir(e.Args[1]));
                return;
            }

            CultureInfo.DefaultThreadCurrentCulture = tr;
            CultureInfo.DefaultThreadCurrentUICulture = tr;
            Thread.CurrentThread.CurrentCulture = tr;
            Thread.CurrentThread.CurrentUICulture = tr;
            FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("tr-TR")));

            DispatcherUnhandledException += (s, a) =>
            {
                Arayuz.Hata(a.Exception);
                a.Handled = true;
            };

            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            if (!BaglantiHazirla())
            {
                Shutdown();
                return;
            }

            // Veritabanında daha yeni program sürümü varsa güncelle (program kapanır, güncelleyici yenisini açar)
            try
            {
                if (GuncellemeServisi.KontrolEtVeGuncelle())
                {
                    Shutdown();
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Güncelleme yapılamadı: " + ex.Message, "Güncelleme", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            var giris = new GirisWindow();
            if (giris.ShowDialog() != true)
            {
                Shutdown();
                return;
            }

            AyarServisi.Yukle();
            var ana = new Cekus.MainWindow();
            this.MainWindow = ana;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            ana.Show();
        }

        static bool BaglantiHazirla()
        {
            var b = BaglantiBilgisi.Oku();
            if (b != null)
            {
                try
                {
                    Db.BaglantiCumlesi = b.Cumle();
                    Sema.Olustur();
                    return true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Veritabanına bağlanılamadı:\n\n" + ex.Message + "\n\nBağlantı ayarlarını kontrol edin.",
                        "Bağlantı Hatası", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            var w = new BaglantiWindow();
            return w.ShowDialog() == true;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cekus.Data;
using Cekus.Services;
using Microsoft.Win32;

namespace Cekus.Views
{
    static class Kartlar
    {
        public static Border Kart(string baslik, string deger, string alt, string renk = "#1F3A5F")
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = baslik, Foreground = Brushes.DimGray, FontSize = 12 });
            sp.Children.Add(new TextBlock { Text = deger, FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Gorsel.R(renk), Margin = new Thickness(0, 2, 0, 2) });
            if (!string.IsNullOrEmpty(alt))
                sp.Children.Add(new TextBlock { Text = alt, Foreground = Brushes.DimGray, FontSize = 11, TextWrapping = TextWrapping.Wrap });
            return new Border
            {
                Child = sp, Width = 210, MinHeight = 96, Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 12, 12),
                Background = Gorsel.R("#F5F8FC"), BorderBrush = Gorsel.R("#DDE3EA"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6)
            };
        }

        public static TextBlock Bolum(string s) => new()
        {
            Text = s, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Gorsel.R("#1F3A5F"), Margin = new Thickness(0, 10, 0, 8)
        };

        public static string Para(decimal d) => d.ToString("N2", Gorsel.Tr) + " ₺";
        public static string Saat(decimal d) => d.ToString("#,##0.##", Gorsel.Tr);
    }

    // =====================================================================
    // YEDEKLEME VE GÜNCELLEME (yönetici)
    // =====================================================================
    public class SistemPage : UserControl
    {
        readonly TextBlock _yedekBilgi = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        readonly DataGrid _yedekler = new() { IsReadOnly = true, AutoGenerateColumns = true, MaxHeight = 260 };
        readonly TextBlock _surumBilgi = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };

        public SistemPage()
        {
            var kok = new StackPanel { Margin = new Thickness(0, 0, 10, 10), MaxWidth = 1000, HorizontalAlignment = HorizontalAlignment.Left };
            kok.Children.Add(new TextBlock { Text = "Yedekleme ve Güncelleme", Style = Gorsel.Stil("SayfaBaslik") });

            kok.Children.Add(Kartlar.Bolum("💾 Yedekleme"));
            kok.Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8),
                Text = "Program herhangi bir bilgisayarda açık olduğu sürece veritabanının yedeği günde bir kez otomatik alınır. Yedekler sunucu bilgisayarda " +
                       "saklanır: son 31 günün günlük yedeği ve her ayın arşiv yedeği. Önemli: yedekleri ayda bir USB belleğe veya başka bir diske de kopyalayın."
            });
            kok.Children.Add(_yedekBilgi);
            var yb = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var simdi = new Button { Content = "Şimdi yedekle", Style = Gorsel.Stil("AnaButon") };
            simdi.Click += (s, e) => Is(() => { var y = YedekServisi.Yedekle("Elle"); Arayuz.Bilgi("Yedek alındı:\n" + y); });
            var klasor = new Button { Content = "Yedek klasörünü aç (sunucuda)" };
            klasor.Click += (s, e) => Is(YedekServisi.KlasoruAc);
            var geri = new Button { Content = "Yedekten geri yükle... (sunucuda)" };
            geri.Click += (s, e) => GeriYukle();
            yb.Children.Add(simdi); yb.Children.Add(klasor); yb.Children.Add(geri);
            kok.Children.Add(yb);
            Arayuz.GridAyarla(_yedekler, null, null, new[] { "Id" });
            _yedekler.AutoGeneratingColumn += (s, e) =>
            {
                if (e.PropertyName == "Tarih" && e.Column is DataGridTextColumn tc && tc.Binding is System.Windows.Data.Binding bb) bb.StringFormat = "dd.MM.yyyy HH:mm";
            };
            kok.Children.Add(_yedekler);

            kok.Children.Add(Kartlar.Bolum("🔄 Program güncelleme"));
            kok.Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8),
                Text = "Yeni sürümün setup'ını yalnızca bu bilgisayara kurun ve aşağıdaki butona basın. Diğer bilgisayarlar programı bir sonraki açışlarında " +
                       "\"Yeni sürüm var\" uyarısıyla tek tıkla güncellenir; setup'ı her bilgisayara ayrı ayrı kurmanıza gerek kalmaz."
            });
            kok.Children.Add(_surumBilgi);
            var dagit = new Button { Content = "Bu bilgisayardaki sürümü tüm bilgisayarlara dağıt", Style = Gorsel.Stil("AnaButon"), HorizontalAlignment = HorizontalAlignment.Left };
            dagit.Click += (s, e) =>
            {
                var sunucu = GuncellemeServisi.Sunucudaki();
                if (sunucu != null && !GuncellemeServisi.BuSurumDahaYeni() &&
                    !Arayuz.Onay($"Dağıtımdaki sürüm ({GuncellemeServisi.SurumYazi(sunucu.Value.Surum)}) bu bilgisayardakinden eski değil. Yine de bu sürüm dağıtılsın mı?"))
                    return;
                Is(() => { GuncellemeServisi.Dagit(); Arayuz.Bilgi("Sürüm dağıtıma açıldı. Diğer bilgisayarlar programı açınca güncellenecek."); });
            };
            kok.Children.Add(dagit);

            Content = new ScrollViewer { Content = kok, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Loaded += (s, e) => Yenile();
        }

        void Is(Action a)
        {
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                a();
            }
            catch (Exception ex) { Mouse.OverrideCursor = null; Arayuz.Hata(ex); }
            finally { Mouse.OverrideCursor = null; Yenile(); }
        }

        void Yenile()
        {
            try
            {
                var son = YedekServisi.SonYedek();
                string klasor;
                try { klasor = YedekServisi.Klasor(); } catch { klasor = "(okunamadı)"; }
                _yedekBilgi.Text = (son == null ? "Henüz yedek alınmamış." : $"Son başarılı yedek: {son:dd.MM.yyyy HH:mm}") + $"\nYedek klasörü (sunucu bilgisayarda): {klasor}";
                _yedekler.ItemsSource = Db.Tablo(@"SELECT TOP 50 Id, Tarih, Tur AS [Tür], CASE WHEN Basarili=1 THEN N'Başarılı' WHEN Hata IS NULL THEN N'Sürüyor' ELSE N'Hata' END AS Durum,
                        Dosya, Kullanici AS [Kullanıcı], Bilgisayar, Hata FROM YedekKayit ORDER BY Id DESC").DefaultView;

                var srv = GuncellemeServisi.Sunucudaki();
                _surumBilgi.Text = $"Bu bilgisayardaki sürüm: {GuncellemeServisi.SurumYazi(GuncellemeServisi.Surum)}\n" +
                                   (srv == null ? "Dağıtımda sürüm yok." : $"Dağıtımdaki sürüm: {GuncellemeServisi.SurumYazi(srv.Value.Surum)} ({srv.Value.Tarih:dd.MM.yyyy HH:mm}, {srv.Value.Boyut / 1048576} MB)");
            }
            catch (Exception ex) { _yedekBilgi.Text = "Bilgi okunamadı: " + ex.Message; }
        }

        void GeriYukle()
        {
            if (!YedekServisi.SunucudaMi()) { Arayuz.Bilgi("Geri yükleme yalnızca sunucu bilgisayarda yapılabilir."); return; }
            string klasor = null;
            try { klasor = YedekServisi.Klasor(); } catch { }
            var d = new OpenFileDialog { Title = "Geri yüklenecek yedek dosyası", Filter = "SQL yedeği (*.bak)|*.bak", InitialDirectory = klasor ?? "" };
            if (d.ShowDialog() != true) return;
            if (!Arayuz.Onay($"DİKKAT: Veritabanı seçilen yedekteki hâline döndürülecek:\n{d.FileName}\n\n" +
                             "• Önce şu anki verinin güvenlik yedeği alınır.\n• Diğer bilgisayarlardaki açık programların bağlantısı kesilir; işlemden önce kapatmalarını isteyin.\n" +
                             "• Yedekten sonra girilen bütün veriler kaybolur.\n\nDevam edilsin mi?")) return;
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                YedekServisi.GeriYukle(d.FileName);
                Mouse.OverrideCursor = null;
                Arayuz.Bilgi("Geri yükleme tamamlandı. Program yeniden başlatılacak.");
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = true });
                Application.Current.Shutdown();
            }
            catch (Exception ex) { Mouse.OverrideCursor = null; Arayuz.Hata(ex); }
        }
    }
}

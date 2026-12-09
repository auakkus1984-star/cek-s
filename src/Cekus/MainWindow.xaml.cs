using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Cekus.Services;
using Cekus.Views;

namespace Cekus
{
    public partial class MainWindow : Window
    {
        readonly List<Button> _butonlar = new();
        readonly Dictionary<string, (Button Buton, Func<UserControl> Olustur)> _menuler = new();
        readonly System.Windows.Threading.DispatcherTimer _yedekZamanlayici = new() { Interval = TimeSpan.FromMinutes(30) };

        /// <summary>Açık ana pencere (sayfalardan menü geçişi için).</summary>
        public static MainWindow Ana { get; private set; }

        public MainWindow()
        {
            InitializeComponent();
            Ana = this;
            tbKurum.Text = AyarServisi.Al("KurumAdi", "İL SAĞLIK MÜDÜRLÜĞÜ");
            tbKullanici.Text = Oturum.AdSoyad;
            var logo = LogoServisi.Getir();
            imgLogo.Source = logo;
            brdLogo.Visibility = logo != null ? Visibility.Visible : Visibility.Collapsed;
            if (Oturum.Yonetici)
            {
                try
                {
                    var bekleyen = Convert.ToInt32(Cekus.Data.Db.Deger("SELECT COUNT(*) FROM Kullanici WHERE Onaylandi=0"));
                    if (bekleyen > 0)
                        Loaded += (s, e) => Arayuz.Bilgi($"Onay bekleyen {bekleyen} yeni kullanıcı kaydı var. 'Kullanıcılar' ekranından onaylayabilirsiniz.");
                }
                catch { }
            }

            MenuEkle("🏠  Ana Sayfa", () => new OzetPage(), true);
            MenuEkle("⏰  İzlem Takvimi", () => new TakvimPage());
            MenuEkle("👤  Danışanlar", () => new KisiPage());
            MenuEkle("🤰  Gebe ve Lohusa", () => new GebePage());
            MenuEkle("👶  Bebek, Çocuk, Ergen", () => new CocukPage());
            MenuEkle("💊  Aile Planlaması", () => new ApPage());
            MenuEkle("🏥  Sevk Takibi", () => new SevkPage());
            MenuEkle("📦  Malzeme Stok", () => new StokPage());
            MenuEkle("🎓  Eğitimler", () => new EgitimPage());
            MenuEkle("📊  Raporlar", () => new RaporPage());
            MenuEkle("📥  Toplu Aktarım", () => new AktarimPage());
            MenuEkle("📁  DYS (Evrak)", () => new DysPage());
            MenuEkle("⚙  Tanımlar ve Ayarlar", () => new TanimlarPage());
            MenuEkle("🔑  Kullanıcılar", () => new KullaniciPage());
            MenuEkle("📜  İşlem Geçmişi", () => new LogPage());
            MenuEkle("💾  Yedekleme ve Güncelleme", () => new SistemPage());
            MenuEkle("ℹ  Hakkında", () => new HakkindaPage());

            // Otomatik günlük yedek: açılışta ve yarım saatte bir arka planda kontrol edilir
            _yedekZamanlayici.Tick += (s, e) => OtomatikYedek();
            Loaded += (s, e) =>
            {
                OtomatikYedek();
                _yedekZamanlayici.Start();
                if (Oturum.Yonetici) DagitimHatirlat();
            };
            Closed += (s, e) => _yedekZamanlayici.Stop();
        }

        static void OtomatikYedek()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try { YedekServisi.OtomatikGerekirseYedekle(); } catch { }
            });
        }

        void DagitimHatirlat()
        {
            try
            {
                var srv = GuncellemeServisi.Sunucudaki();
                if (srv == null || GuncellemeServisi.BuSurumDahaYeni())
                {
                    var mesaj = srv == null
                        ? $"Bu bilgisayardaki program sürümü ({GuncellemeServisi.SurumYazi(GuncellemeServisi.Surum)}) henüz dağıtıma açılmamış.\n\nDiğer bilgisayarlar ileride kendiliğinden güncellenebilsin diye şimdi dağıtılsın mı?"
                        : $"Bu bilgisayarda daha yeni bir sürüm var ({GuncellemeServisi.SurumYazi(GuncellemeServisi.Surum)}; dağıtımdaki: {GuncellemeServisi.SurumYazi(srv.Value.Surum)}).\n\nDiğer bilgisayarlara dağıtılsın mı? Programı açtıklarında tek tıkla güncellenecekler.";
                    if (Arayuz.Onay(mesaj))
                    {
                        Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
                        try { GuncellemeServisi.Dagit(); }
                        finally { Mouse.OverrideCursor = null; }
                        Arayuz.Bilgi("Sürüm dağıtıma açıldı.");
                    }
                }
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        /// <summary>Başlığında verilen metin geçen menüyü açar.</summary>
        public void MenuAc(string anahtar)
        {
            foreach (var kv in _menuler)
                if (kv.Key.Contains(anahtar, StringComparison.OrdinalIgnoreCase))
                {
                    Ac(kv.Value.Buton, kv.Value.Olustur);
                    return;
                }
        }

        /// <summary>Menü dışından bir sayfa açar (ör. ana sayfadaki kartlardan filtreli liste).</summary>
        public void Goster(UserControl sayfa)
        {
            try
            {
                icerik.Content = sayfa;
                foreach (var x in _butonlar) x.Tag = null;
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void MenuEkle(string baslik, Func<UserControl> olustur, bool ac = false)
        {
            var b = new Button { Content = baslik, Style = (Style)FindResource("NavButon") };
            b.Click += (s, e) => Ac(b, olustur);
            _butonlar.Add(b);
            _menuler[baslik] = (b, olustur);
            spMenu.Children.Add(b);
            if (ac) Loaded += (s, e) => Ac(b, olustur);
        }

        void Ac(Button b, Func<UserControl> olustur)
        {
            try
            {
                icerik.Content = olustur();
                foreach (var x in _butonlar) x.Tag = null;
                b.Tag = "secili";
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void SifreDegistir_Click(object sender, RoutedEventArgs e)
        {
            var w = new SifreWindow { Owner = this };
            if (w.ShowDialog() == true) Arayuz.Bilgi("Şifreniz değiştirildi.");
        }

        void Cikis_Click(object sender, RoutedEventArgs e)
        {
            Log.Yaz("Çıkış", Oturum.AdSoyad);
            Application.Current.Shutdown();
        }
    }
}

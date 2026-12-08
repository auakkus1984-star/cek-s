using System;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Cekus.Services;

namespace Cekus.Views
{
    public partial class GirisWindow : Window
    {
        DataRow _bekleyen;   // şifresini yenilemesi gereken kullanıcı

        public GirisWindow()
        {
            InitializeComponent();
            Hazirla();
        }

        void Hazirla()
        {
            try
            {
                AyarServisi.Yukle();
                tbKurum.Text = AyarServisi.Al("KurumAdi", "İL SAĞLIK MÜDÜRLÜĞÜ");
                var logo = LogoServisi.Getir();
                imgLogo.Source = logo;
                brdLogo.Visibility = logo != null ? Visibility.Visible : Visibility.Collapsed;
                if (KullaniciServisi.HicKullaniciYok()) KayitGoster(true);
                else GirisGoster();
            }
            catch (Exception ex)
            {
                tbDurum.Text = ex.Message;
            }
        }

        void Goster(StackPanel p)
        {
            foreach (var x in new[] { pnlGiris, pnlKayit, pnlYeniSifre })
                x.Visibility = x == p ? Visibility.Visible : Visibility.Collapsed;
            tbDurum.Text = "";
            tbDurum.Foreground = System.Windows.Media.Brushes.Firebrick;
        }

        void GirisGoster()
        {
            Goster(pnlGiris);
            tbBaslik.Text = "Giriş";
            tbAlt.Text = "T.C. kimlik numaranız ve şifrenizle giriş yapın.";
            Dispatcher.BeginInvoke(new Action(() => txtTc.Focus()));
        }

        void KayitGoster(bool ilk)
        {
            Goster(pnlKayit);
            tbBaslik.Text = ilk ? "İlk Kurulum — İlk Kullanıcı Kaydı" : "Yeni Kullanıcı Kaydı";
            tbAlt.Text = ilk
                ? $"Program ilk kez açılıyor. İlk hesabı oluşturun. Birimdeki diğer personel (toplam en fazla {KullaniciServisi.AzamiKullanici} kişi) kendi kayıtlarını bu ekrandan oluşturur; herkes aynı yetkiyle çalışır."
                : AyarServisi.Al("YeniKayitOnayGerekli", "1") == "1"
                    ? "Bilgilerinizi girip kendi şifrenizi belirleyin. Kaydınız birimdeki kayıtlı bir kullanıcı onayladıktan sonra aktif olur."
                    : "Bilgilerinizi girip kendi şifrenizi belirleyin.";
            btnKayit.IsDefault = true;
            btnGeri.Visibility = ilk ? Visibility.Collapsed : Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() => txtAd.Focus()));
        }

        void YeniSifreGoster(string neden)
        {
            Goster(pnlYeniSifre);
            tbBaslik.Text = "Yeni Şifre Belirleyin";
            tbAlt.Text = neden;
            Dispatcher.BeginInvoke(new Action(() => txtYeni.Focus()));
        }

        static string Rakam(string s) => new string((s ?? "").Where(char.IsDigit).ToArray());

        void Giris_Click(object sender, RoutedEventArgs e)
        {
            tbDurum.Text = "";
            tbDurum.Foreground = System.Windows.Media.Brushes.Firebrick;
            var tc = Rakam(txtTc.Text);
            if (tc.Length != 11 || txtSifre.Password == "") { tbDurum.Text = "T.C. kimlik no (11 hane) ve şifre gerekli."; return; }
            try
            {
                var (sonuc, kalan, r) = KullaniciServisi.GirisYap(tc, txtSifre.Password);
                txtSifre.Password = "";
                switch (sonuc)
                {
                    case GirisSonucu.Basarili:
                        Tamamla(r);
                        break;
                    case GirisSonucu.SifreDegistirmeli:
                        _bekleyen = r;
                        YeniSifreGoster("Geçici şifreyle giriş yaptınız. Devam etmek için kendinize yeni bir şifre belirleyin.");
                        break;
                    case GirisSonucu.Hatali:
                        tbDurum.Text = $"Şifre hatalı. Kalan deneme hakkı: {kalan}";
                        break;
                    case GirisSonucu.Sifirlandi:
                        tbDurum.Text = $"{KullaniciServisi.Sinir} kez hatalı şifre girildi. Şifreniz geçici şifreye ({KullaniciServisi.GeciciSifre}) döndürüldü. " +
                                       "Geçici şifreyle giriş yapıp yeni şifrenizi belirleyin.";
                        break;
                    case GirisSonucu.Kilitli:
                        tbDurum.Text = $"{KullaniciServisi.Sinir} kez hatalı şifre girildiği için hesabınız kilitlendi. Birimdeki kayıtlı bir kullanıcının 'Kullanıcılar' ekranından şifrenizi sıfırlaması gerekiyor.";
                        break;
                    case GirisSonucu.OnayBekliyor:
                        tbDurum.Text = "Kaydınız henüz onaylanmadı. Birimdeki kayıtlı bir kullanıcının 'Kullanıcılar' ekranından onaylaması gerekiyor.";
                        break;
                    case GirisSonucu.Pasif:
                        tbDurum.Text = "Hesabınız pasif durumda. Birimdeki kayıtlı bir kullanıcıdan 'Kullanıcılar' ekranından aktif yapmasını isteyin.";
                        break;
                    default:
                        tbDurum.Text = "Bu T.C. kimlik numarasıyla kayıtlı kullanıcı yok. Önce kayıt olun.";
                        break;
                }
            }
            catch (Exception ex) { tbDurum.Text = ex.Message; }
        }

        void Kayit_Click(object sender, RoutedEventArgs e)
        {
            tbDurum.Text = "";
            var ad = txtAd.Text.Trim();
            var soyad = txtSoyad.Text.Trim();
            var tc = Rakam(txtKayitTc.Text);
            if (ad == "" || soyad == "") { tbDurum.Text = "Ad ve soyad gerekli."; return; }
            if (!TcKimlik.Gecerli(tc)) { tbDurum.Text = "Geçerli bir T.C. kimlik numarası girin."; return; }
            var kural = KullaniciServisi.SifreKurali(txtKayitSifre.Password, txtKayitSifre2.Password);
            if (kural != null) { tbDurum.Text = kural; return; }
            try
            {
                var tr = new System.Globalization.CultureInfo("tr-TR");
                ad = tr.TextInfo.ToTitleCase(ad.ToLower(tr));
                soyad = soyad.ToUpper(tr);
                var (ilk, aktif) = KullaniciServisi.KayitOl(ad, soyad, tc, txtKayitSifre.Password);
                txtKayitSifre.Password = txtKayitSifre2.Password = "";
                if (ilk || aktif)
                {
                    // Kayıt yeni oluşturuldu; şifreyi tekrar sormadan oturum açılır.
                    var dt = Cekus.Data.Db.Tablo("SELECT Id, AdSoyad, Yonetici FROM Kullanici WHERE TcKimlikNo=@t", ("@t", tc));
                    Tamamla(dt.Rows[0]);
                    return;
                }
                GirisGoster();
                txtTc.Text = tc;
                tbDurum.Foreground = System.Windows.Media.Brushes.DarkGreen;
                tbDurum.Text = "Kaydınız oluşturuldu. Birimden biri onayladıktan sonra giriş yapabilirsiniz.";
            }
            catch (Exception ex) { tbDurum.Text = ex.Message; }
        }

        void YeniSifre_Click(object sender, RoutedEventArgs e)
        {
            if (_bekleyen == null) { GirisGoster(); return; }
            var kural = KullaniciServisi.SifreKurali(txtYeni.Password, txtYeni2.Password);
            if (kural != null) { tbDurum.Text = kural; return; }
            try
            {
                KullaniciServisi.SifreBelirle((int)_bekleyen["Id"], txtYeni.Password);
                Tamamla(_bekleyen);
                Log.Yaz("Şifre", "Geçici şifre yerine yeni şifre belirlendi");
            }
            catch (Exception ex) { tbDurum.Text = ex.Message; }
        }

        void Tamamla(DataRow r)
        {
            KullaniciServisi.OturumAc(r);
            Log.Yaz("Giriş", $"{Oturum.AdSoyad} ({Environment.MachineName})");
            DialogResult = true;
        }

        void KayitAc_Click(object sender, RoutedEventArgs e) => KayitGoster(false);
        void GirisAc_Click(object sender, RoutedEventArgs e) => GirisGoster();

        void Baglanti_Click(object sender, RoutedEventArgs e)
        {
            var w = new BaglantiWindow { Owner = this };
            if (w.ShowDialog() == true) Hazirla();
        }
    }
}

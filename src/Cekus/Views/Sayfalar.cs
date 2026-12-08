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
    static class SayfaYardim
    {
        public static TextBlock Baslik(string s) => new() { Text = s, Style = (Style)Application.Current.FindResource("SayfaBaslik") };
    }

    // ------------------------------------------------------------------ Kullanıcılar
    public class KullaniciPage : UserControl
    {
        readonly DataGrid _dg = new() { IsReadOnly = true, AutoGenerateColumns = true, SelectionMode = DataGridSelectionMode.Single };
        readonly TextBlock _bekleyen = new() { Foreground = Brushes.DarkOrange, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };

        public KullaniciPage()
        {
            var dp = new DockPanel();
            var b = SayfaYardim.Baslik("Kullanıcılar");
            DockPanel.SetDock(b, Dock.Top);
            dp.Children.Add(b);

            var aciklama = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8),
                Text = $"Birimdeki her personel kendi hesabını giriş ekranındaki 'Kayıt olun' bağlantısıyla oluşturur (ad, soyad, T.C. kimlik no, kendi şifresi). " +
                       $"Bütün kullanıcılar eşit yetkilidir; en fazla {KullaniciServisi.AzamiKullanici} aktif kullanıcı olabilir. " +
                       "'Şifreyi sıfırla' kullanıcının şifresini geçici şifreye (" + KullaniciServisi.GeciciSifre +
                       ") çevirir; kullanıcı ilk girişte yeni şifresini kendisi belirler. Her işlem İşlem Geçmişi'ne yazılır."
            };
            DockPanel.SetDock(aciklama, Dock.Top);
            dp.Children.Add(aciklama);
            DockPanel.SetDock(_bekleyen, Dock.Top);
            dp.Children.Add(_bekleyen);

            var islem = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            Buton(islem, "Kaydı onayla", true, Onayla);
            Buton(islem, "Şifreyi sıfırla", false, Sifirla);
            Buton(islem, "Aktif / pasif yap", false, () => Degistir("Aktif", "Aktiflik Değiştir"));
            Buton(islem, "Kaydı sil", false, Sil);
            Buton(islem, "Yenile", false, Listele);
            DockPanel.SetDock(islem, Dock.Top);
            dp.Children.Add(islem);

            Arayuz.GridAyarla(_dg, new Dictionary<string, string>
            {
                ["TcKimlikNo"] = "T.C. Kimlik No", ["AdSoyad"] = "Ad Soyad", ["Onaylandi"] = "Onaylı",
                ["HataliGiris"] = "Hatalı Deneme", ["SifreDegistirmeli"] = "Şifre Yenilemeli", ["KayitTarihi"] = "Kayıt Tarihi"
            });
            dp.Children.Add(_dg);
            Content = dp;
            Listele();
        }

        static void Buton(Panel p, string yazi, bool ana, Action is_)
        {
            var b = new Button { Content = yazi };
            if (ana) b.Style = (Style)Application.Current.FindResource("AnaButon");
            b.Click += (s, e) => is_();
            p.Children.Add(b);
        }

        void Listele()
        {
            try
            {
                var dt = Db.Tablo(@"SELECT Id, TcKimlikNo, AdSoyad, Onaylandi, Aktif, HataliGiris, SifreDegistirmeli, KayitTarihi
                                    FROM Kullanici ORDER BY Onaylandi, AdSoyad");
                _dg.ItemsSource = dt.DefaultView;
                var n = dt.Rows.Cast<DataRow>().Count(r => !(bool)r["Onaylandi"]);
                var aktif = dt.Rows.Cast<DataRow>().Count(r => (bool)r["Aktif"]);
                _bekleyen.Text = $"Aktif kullanıcı: {aktif} / {KullaniciServisi.AzamiKullanici}" + (n > 0 ? $"   ·   ⚠ Onay bekleyen {n} yeni kayıt var." : "");
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        DataRowView Secili()
        {
            if (_dg.SelectedItem is DataRowView r) return r;
            Arayuz.Bilgi("Listeden bir kullanıcı seçin.");
            return null;
        }

        void Onayla()
        {
            var r = Secili();
            if (r == null) return;
            try
            {
                if (!(bool)r["Aktif"] && KullaniciServisi.AktifKullaniciSayisi() >= KullaniciServisi.AzamiKullanici)
                { Arayuz.Bilgi($"Aktif kullanıcı sayısı {KullaniciServisi.AzamiKullanici} sınırında. Önce ayrılan birinin hesabını pasif yapın."); return; }
                Db.Calistir("UPDATE Kullanici SET Onaylandi=1, Aktif=1 WHERE Id=@i", ("@i", r["Id"]));
                Log.Yaz("Kayıt Onaylandı", (string)r["AdSoyad"]);
                Listele();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void Sifirla()
        {
            var r = Secili();
            if (r == null) return;
            if (!Arayuz.Onay($"{r["AdSoyad"]} kullanıcısının şifresi geçici şifreye ({KullaniciServisi.GeciciSifre}) çevrilsin mi?\nKullanıcı ilk girişte yeni şifresini belirleyecek.")) return;
            try
            {
                Db.Calistir("UPDATE Kullanici SET SifreHash=@s, SifreDegistirmeli=1, HataliGiris=0 WHERE Id=@i",
                    ("@s", Guvenlik.Hashle(KullaniciServisi.GeciciSifre)), ("@i", r["Id"]));
                Log.Yaz("Şifre Sıfırla", (string)r["AdSoyad"]);
                Listele();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void Degistir(string alan, string islem)
        {
            var r = Secili();
            if (r == null) return;
            if ((int)r["Id"] == Oturum.KullaniciId) { Arayuz.Bilgi("Kendi hesabınızda bu değişikliği yapamazsınız."); return; }
            if (alan == "Aktif" && !(bool)r["Aktif"] && KullaniciServisi.AktifKullaniciSayisi() >= KullaniciServisi.AzamiKullanici)
            { Arayuz.Bilgi($"Aktif kullanıcı sayısı {KullaniciServisi.AzamiKullanici} sınırında. Önce başka bir hesabı pasif yapın."); return; }
            try
            {
                Db.Calistir($"UPDATE Kullanici SET {alan} = 1 - {alan} WHERE Id=@i", ("@i", r["Id"]));
                Log.Yaz(islem, (string)r["AdSoyad"]);
                Listele();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void Sil()
        {
            var r = Secili();
            if (r == null) return;
            if ((int)r["Id"] == Oturum.KullaniciId) { Arayuz.Bilgi("Kendi hesabınızı silemezsiniz."); return; }
            if (!Arayuz.Onay($"{r["AdSoyad"]} kullanıcı kaydı silinsin mi? (Girdiği veriler ve işlem geçmişi silinmez.)")) return;
            try
            {
                Db.Calistir("DELETE FROM Kullanici WHERE Id=@i", ("@i", r["Id"]));
                Log.Yaz("Kullanıcı Sil", (string)r["AdSoyad"]);
                Listele();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }
    }

    // ------------------------------------------------------------------ İşlem geçmişi
    public class LogPage : UserControl
    {
        readonly DataGrid _dg = new() { IsReadOnly = true, AutoGenerateColumns = true };
        readonly TextBox _ara = new() { Width = 260, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };

        public LogPage()
        {
            var dp = new DockPanel();
            var b = SayfaYardim.Baslik("İşlem Geçmişi");
            DockPanel.SetDock(b, Dock.Top);
            dp.Children.Add(b);
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(new TextBlock { Text = "Ara (kullanıcı, işlem, personel...):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            ust.Children.Add(_ara);
            var getir = new Button { Content = "Listele", Style = (Style)Application.Current.FindResource("AnaButon") };
            getir.Click += (s, e) => Listele();
            ust.Children.Add(getir);
            DockPanel.SetDock(ust, Dock.Top);
            dp.Children.Add(ust);
            Arayuz.GridAyarla(_dg);
            _dg.AutoGeneratingColumn += (s, e) =>
            {
                if (e.PropertyName == "Tarih" && e.Column is DataGridTextColumn tc && tc.Binding is System.Windows.Data.Binding bb)
                    bb.StringFormat = "dd.MM.yyyy HH:mm:ss";
            };
            dp.Children.Add(_dg);
            Content = dp;
            Listele();
        }

        void Listele()
        {
            try
            {
                var a = _ara.Text.Trim();
                _dg.ItemsSource = Db.Tablo(@"SELECT TOP 2000 Tarih, Kullanici AS [Kullanıcı], Islem AS [İşlem], Detay
                    FROM IslemLog WHERE @a = N'' OR Kullanici LIKE N'%' + @a + N'%' OR Islem LIKE N'%' + @a + N'%' OR Detay LIKE N'%' + @a + N'%'
                    ORDER BY Id DESC", ("@a", a)).DefaultView;
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }
    }

    // ------------------------------------------------------------------ Hakkında
    public class HakkindaPage : UserControl
    {
        public HakkindaPage()
        {
            var sp = new StackPanel { Margin = new Thickness(10), MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left };
            sp.Children.Add(SayfaYardim.Baslik("ÇEKÜS Birim Takip Programı"));
            var surum = typeof(HakkindaPage).Assembly.GetName().Version;
            void P(string s, double boy = 13, bool kalin = false) => sp.Children.Add(new TextBlock
            {
                Text = s, FontSize = boy, FontWeight = kalin ? FontWeights.Bold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
            });
            P($"Sürüm {surum?.ToString(3)}");
            P(AyarServisi.Al("KurumAdi", "İL SAĞLIK MÜDÜRLÜĞÜ") + " Çocuk, Ergen, Kadın ve Üreme Sağlığı (ÇEKÜS) birimi için hazırlanmıştır: gebe ve lohusa izlemleri, bebek-çocuk-ergen izlemleri, izlem takvimi, aile planlaması ve malzeme stoğu, eğitim faaliyetleri ve aylık raporlar.");
            P("Kişisel sağlık verileri yalnızca kurumun kendi sunucusundaki veritabanında tutulur; her değişiklik kullanıcı adıyla İşlem Geçmişi'ne yazılır (KVKK).", 12);
            P("Ay Yazılım tarafından yazılmıştır.", 14, true);
            P("Geleceği yazıyoruz · Her Zaman Bin Adım Önde...", 13);
            P("“Bütün Ümidim Gençliktedir.” — Mustafa Kemal Atatürk", 13);
            Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }
    }
}

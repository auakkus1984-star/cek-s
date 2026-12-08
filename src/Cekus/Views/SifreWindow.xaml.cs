using System;
using System.Windows;
using Cekus.Data;
using Cekus.Services;

namespace Cekus.Views
{
    public partial class SifreWindow : Window
    {
        public SifreWindow() { InitializeComponent(); }

        void Kaydet_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var kayit = Db.Deger("SELECT SifreHash FROM Kullanici WHERE Id=@i", ("@i", Oturum.KullaniciId)) as string;
                if (!Guvenlik.Dogrula(txtEski.Password, kayit)) { tbDurum.Text = "Mevcut şifre hatalı."; return; }
                var kural = KullaniciServisi.SifreKurali(txtYeni.Password, txtYeni2.Password);
                if (kural != null) { tbDurum.Text = kural; return; }
                KullaniciServisi.SifreBelirle(Oturum.KullaniciId, txtYeni.Password);
                Log.Yaz("Şifre", "Kullanıcı kendi şifresini değiştirdi");
                DialogResult = true;
            }
            catch (Exception ex) { tbDurum.Text = ex.Message; }
        }
    }
}

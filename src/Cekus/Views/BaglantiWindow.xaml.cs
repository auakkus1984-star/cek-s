using System;
using System.Windows;
using System.Windows.Input;
using Cekus.Data;
using Cekus.Services;

namespace Cekus.Views
{
    public partial class BaglantiWindow : Window
    {
        public BaglantiWindow()
        {
            InitializeComponent();
            var b = BaglantiBilgisi.Oku() ?? new BaglantiBilgisi();
            txtSunucu.Text = b.Sunucu;
            txtVeritabani.Text = b.Veritabani;
            chkWindows.IsChecked = b.WindowsKimlik;
            txtKullanici.Text = b.Kullanici;
            txtSifre.Password = b.Sifre;
            Kimlik_Degisti(null, null);
        }

        void Kimlik_Degisti(object sender, RoutedEventArgs e)
        {
            if (pnlSql != null) pnlSql.IsEnabled = chkWindows.IsChecked != true;
        }

        void Kaydet_Click(object sender, RoutedEventArgs e)
        {
            var b = new BaglantiBilgisi
            {
                Sunucu = txtSunucu.Text.Trim(),
                Veritabani = txtVeritabani.Text.Trim(),
                WindowsKimlik = chkWindows.IsChecked == true,
                Kullanici = txtKullanici.Text.Trim()
            };
            b.Sifre = txtSifre.Password;

            tbDurum.Text = "Bağlanılıyor...";
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                Sema.VeritabaniOlustur(b);
                Db.BaglantiCumlesi = b.Cumle();
                Sema.Olustur();
                b.Kaydet();
                DialogResult = true;
            }
            catch (Exception ex)
            {
                tbDurum.Text = "Bağlantı kurulamadı: " + ex.Message;
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }
    }
}

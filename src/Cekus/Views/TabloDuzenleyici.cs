using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using Cekus.Data;
using Cekus.Services;

namespace Cekus.Views
{
    /// <summary>Bir veritabanı tablosunu DataGrid'de düzenleyip kaydetmeye yarayan genel ekran parçası.</summary>
    public class TabloDuzenleyici : DockPanel
    {
        readonly DuzenlenebilirTablo _tablo;
        readonly string _logAdi;
        public DataGrid Grid { get; }
        public WrapPanel UstPanel { get; }
        public TextBlock Durum { get; }
        public Func<DataTable, string> Dogrulama { get; set; }
        public event Action Kaydedildi;

        public DataTable Tablo => _tablo.Tablo;

        public TabloDuzenleyici(string aciklama, string select, Dictionary<string, object> varsayilan,
            Dictionary<string, string> basliklar, string logAdi, bool satirEklenebilir = true, ICollection<string> saltOkunur = null)
        {
            _logAdi = logAdi;
            LastChildFill = true;

            if (!string.IsNullOrEmpty(aciklama))
            {
                var a = new TextBlock { Text = aciklama, Foreground = System.Windows.Media.Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
                SetDock(a, Dock.Top);
                Children.Add(a);
            }

            UstPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var kaydet = new Button { Content = "Değişiklikleri Kaydet", Style = (Style)Application.Current.FindResource("AnaButon") };
            kaydet.Click += (s, e) => Kaydet();
            var yenile = new Button { Content = "Yenile" };
            yenile.Click += (s, e) => Yenile();
            UstPanel.Children.Add(kaydet);
            UstPanel.Children.Add(yenile);
            SetDock(UstPanel, Dock.Top);
            Children.Add(UstPanel);

            Durum = new TextBlock { Foreground = System.Windows.Media.Brushes.DimGray, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
            SetDock(Durum, Dock.Bottom);
            Children.Add(Durum);

            Grid = new DataGrid
            {
                AutoGenerateColumns = true,
                CanUserAddRows = satirEklenebilir,
                CanUserDeleteRows = satirEklenebilir
            };
            Arayuz.GridAyarla(Grid, basliklar, saltOkunur);
            Children.Add(Grid);

            _tablo = new DuzenlenebilirTablo(select, varsayilan);
            Bagla();
            Durum.Text = satirEklenebilir
                ? "Yeni kayıt için en alttaki boş satıra yazın. Silmek için satırı seçip Delete tuşuna basın. Sonra 'Değişiklikleri Kaydet'e tıklayın."
                : "Değerleri düzenleyip 'Değişiklikleri Kaydet'e tıklayın.";
        }

        void Bagla()
        {
            Grid.ItemsSource = null;
            Grid.Columns.Clear();
            Grid.ItemsSource = _tablo.Tablo.DefaultView;
        }

        public void Yenile()
        {
            try
            {
                _tablo.Yenile();
                Bagla();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        public void Kaydet()
        {
            try
            {
                Grid.CommitEdit(DataGridEditingUnit.Row, true);
                var degisiklik = _tablo.Tablo.GetChanges();
                if (degisiklik == null) { Durum.Text = "Kaydedilecek değişiklik yok."; return; }
                var hata = Dogrulama?.Invoke(_tablo.Tablo);
                if (!string.IsNullOrEmpty(hata)) { Arayuz.Bilgi(hata); return; }
                var n = _tablo.Kaydet();
                Log.Yaz(_logAdi, $"{n} kayıt değişti");
                _tablo.Yenile();
                Bagla();
                Durum.Text = $"{n} kayıt kaydedildi · {DateTime.Now:HH:mm:ss}";
                Kaydedildi?.Invoke();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }
    }
}

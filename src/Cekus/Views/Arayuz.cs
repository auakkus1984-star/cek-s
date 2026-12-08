using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Cekus.Data;
using Cekus.Services;
using Microsoft.Win32;

namespace Cekus.Views
{
    /// <summary>Ekranlarda ortak kullanılan küçük yardımcılar.</summary>
    public static class Arayuz
    {
        public static void Hata(Exception ex)
        {
            var mesaj = ex is Microsoft.Data.SqlClient.SqlException sx && sx.Number == 547
                ? "Bu kayıt başka kayıtlarda kullanıldığı için silinemez/değiştirilemez.\n(Personel için 'Aktif' kutusunu kaldırabilirsiniz.)"
                : ex.Message;
            MessageBox.Show(mesaj, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        public static void Bilgi(string mesaj) =>
            MessageBox.Show(mesaj, "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);

        public static bool Onay(string mesaj) =>
            MessageBox.Show(mesaj, "Onay", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        /// <summary>Yıl ve ay kutularını doldurur; varsayılan olarak bir önceki ayı seçer.</summary>
        public static void DonemDoldur(ComboBox yil, ComboBox ay)
        {
            var onceki = DateTime.Today.AddMonths(-1);
            yil.Items.Clear();
            for (int y = DateTime.Today.Year - 3; y <= DateTime.Today.Year + 1; y++) yil.Items.Add(y);
            yil.SelectedItem = onceki.Year;
            ay.Items.Clear();
            foreach (var a in AyAdlari.Liste) ay.Items.Add(a);
            ay.SelectedIndex = onceki.Month - 1;
        }

        public static (int Yil, int Ay) Donem(ComboBox yil, ComboBox ay) => ((int)yil.SelectedItem, ay.SelectedIndex + 1);

        public static Brush Firca(string hex, Brush yedek)
        {
            try
            {
                var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
                b.Freeze();
                return b;
            }
            catch { return yedek; }
        }

        /// <summary>Otomatik sütunlu DataGrid için başlık, gizleme, salt okunur ve tarih/sayı biçimi ayarı.</summary>
        public static void GridAyarla(DataGrid dg, Dictionary<string, string> basliklar = null,
            ICollection<string> saltOkunur = null, ICollection<string> gizli = null)
        {
            dg.AutoGeneratingColumn += (s, e) =>
            {
                if (e.PropertyName == "Id" || (gizli != null && gizli.Contains(e.PropertyName)))
                {
                    e.Cancel = true;
                    return;
                }
                if (basliklar != null && basliklar.TryGetValue(e.PropertyName, out var b)) e.Column.Header = b;
                bool ro = saltOkunur != null && saltOkunur.Contains(e.PropertyName);
                if (ro) e.Column.IsReadOnly = true;
                if (e.Column is DataGridTextColumn tc && tc.Binding is Binding bb)
                {
                    if (e.PropertyType == typeof(DateTime)) bb.StringFormat = "dd.MM.yyyy";
                    else if (e.PropertyType == typeof(decimal) && (ro || dg.IsReadOnly)) bb.StringFormat = "#,##0.##";
                }
            };
        }

        public static string KayitYolu(string varsayilanAd)
        {
            var d = new SaveFileDialog
            {
                Filter = "Excel Dosyası (*.xlsx)|*.xlsx",
                FileName = string.Concat(varsayilanAd.Split(System.IO.Path.GetInvalidFileNameChars())),
                AddExtension = true,
                DefaultExt = ".xlsx"
            };
            return d.ShowDialog() == true ? d.FileName : null;
        }

        public static void DosyaAc(string yol)
        {
            try { Process.Start(new ProcessStartInfo(yol) { UseShellExecute = true }); }
            catch { }
        }

        public static void ExcelKaydetVeAc(string varsayilanAd, Action<string> yaz)
        {
            var yol = KayitYolu(varsayilanAd);
            if (yol == null) return;
            try
            {
                yaz(yol);
                if (Onay("Excel dosyası kaydedildi. Şimdi açılsın mı?")) DosyaAc(yol);
            }
            catch (Exception ex) { Hata(ex); }
        }
    }
}

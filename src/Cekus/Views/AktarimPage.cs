using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Cekus.Data;
using Cekus.Services;
using Microsoft.Win32;

namespace Cekus.Views
{
    /// <summary>Excel / PDF'ten toplu aktarım: tür seç → dosya seç → önizle → geçerli satırları aktar.</summary>
    public class AktarimPage : UserControl
    {
        readonly List<RadioButton> _turler = new();
        readonly TextBlock _aciklama = new() { TextWrapping = TextWrapping.Wrap, Foreground = Gorsel.R("#1F3A5F"), Margin = new Thickness(0, 6, 0, 10) };
        readonly TextBlock _dosya = new() { Foreground = System.Windows.Media.Brushes.DimGray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        readonly Liste _onizleme = new();
        readonly Button _aktar;
        List<AktarimSatiri> _satirlar = new();
        string _dosyaYolu;

        AktarimTuru Tur => AktarimTuru.Hepsi[Math.Max(0, _turler.FindIndex(r => r.IsChecked == true))];

        public AktarimPage(int tur = 0)
        {
            var dp = Gorsel.Sayfa("Toplu Aktarım (Excel / PDF)",
                "Elinizdeki listeleri tek tek girmeden aktarın. Excel (.xlsx) ve metni seçilebilen PDF dosyaları okunur; sütunlar başlık adlarından tanınır, sıraları önemli değildir. " +
                "Aktarmadan önce bütün satırlar önizlemede gösterilir; hatalı satırlar aktarılmaz. Taranmış (fotoğraf) PDF'ler okunamaz.");

            var turPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            for (int i = 0; i < AktarimTuru.Hepsi.Length; i++)
            {
                var rb = new RadioButton { Content = AktarimTuru.Hepsi[i].Ad, GroupName = "tur", Margin = new Thickness(0, 4, 18, 4), IsChecked = i == tur };
                rb.Checked += (s, e) => { _aciklama.Text = Tur.Aciklama; Temizle(); };
                _turler.Add(rb);
                turPanel.Children.Add(rb);
            }
            Gorsel.Ust(dp, turPanel);
            _aciklama.Text = Tur.Aciklama;
            Gorsel.Ust(dp, _aciklama);

            var butonlar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            butonlar.Children.Add(Gorsel.Buton("📂 Dosya seç ve önizle", Sec, true));
            butonlar.Children.Add(Gorsel.Buton("Excel şablonu indir", () =>
                Arayuz.ExcelKaydetVeAc($"Aktarim Sablonu - {Tur.Ad}.xlsx", Tur.SablonYaz)));
            _aktar = Gorsel.Buton("✅ Geçerli satırları aktar", Aktar, true);
            _aktar.IsEnabled = false;
            butonlar.Children.Add(_aktar);
            butonlar.Children.Add(_dosya);
            Gorsel.Ust(dp, butonlar);

            _onizleme.Grid.LoadingRow += (s, e) =>
            {
                var d = (e.Row.Item as DataRowView)?["Durum"] as string;
                e.Row.Background = d == "Hatalı" || (d ?? "").StartsWith("Atlandı") ? Gorsel.R("#FDE7E9")
                                 : d == "Eklendi" ? Gorsel.R("#EAF6EC") : Gorsel.R("#FFFFFF");
            };
            dp.Children.Add(_onizleme);
            Content = dp;
        }

        void Temizle()
        {
            _satirlar = new List<AktarimSatiri>();
            _dosyaYolu = null;
            _dosya.Text = "";
            _onizleme.Doldur(new DataTable());
            _onizleme.Bilgi.Text = "";
            _aktar.IsEnabled = false;
        }

        void Sec()
        {
            var d = new OpenFileDialog { Filter = "Excel veya PDF (*.xlsx;*.pdf)|*.xlsx;*.xlsm;*.pdf", Title = $"{Tur.Ad} — dosya seçin" };
            if (d.ShowDialog() != true) return;
            List<OkunanSatir> okunan;
            Mouse.OverrideCursor = Cursors.Wait;
            try { okunan = TabloOkuyucu.Oku(d.FileName, Tur.Basliklar); }
            finally { Mouse.OverrideCursor = null; }
            _dosyaYolu = d.FileName;
            _satirlar = okunan.Select(Tur.Hazirla).ToList();
            _dosya.Text = Path.GetFileName(d.FileName);
            Goster(null);
            if (_satirlar.Count == 0) Arayuz.Bilgi("Dosyada başlık satırı bulundu ama altında veri satırı yok.");
        }

        void Goster(Dictionary<AktarimSatiri, string> sonuc)
        {
            var dt = new DataTable();
            dt.Columns.Add("Kaynak", typeof(string));
            dt.Columns.Add("Durum", typeof(string));
            dt.Columns.Add("Ad Soyad", typeof(string));
            dt.Columns.Add("Bilgi", typeof(string));
            dt.Columns.Add("Açıklama", typeof(string));
            // okunan sütunlar (kontrol için)
            var alanlar = _satirlar.SelectMany(x => x.Kaynak.Alanlar.Keys).Distinct().ToList();
            foreach (var a in alanlar) dt.Columns.Add("· " + a, typeof(string));
            foreach (var x in _satirlar)
            {
                string durum, acik;
                if (!x.Gecerli) { durum = "Hatalı"; acik = x.Hata; }
                else if (sonuc != null && sonuc.TryGetValue(x, out var r)) { durum = r == null ? "Eklendi" : "Atlandı"; acik = r; }
                else { durum = "Aktarılacak"; acik = ""; }
                var row = dt.NewRow();
                row["Kaynak"] = x.Kaynak.Kaynak; row["Durum"] = durum; row["Ad Soyad"] = x.AdSoyad; row["Bilgi"] = x.Bilgi; row["Açıklama"] = acik;
                foreach (var a in alanlar) row["· " + a] = x.Kaynak[a];
                dt.Rows.Add(row);
            }
            _onizleme.Doldur(dt);
            int gecerli = _satirlar.Count(x => x.Gecerli), hatali = _satirlar.Count - gecerli;
            _onizleme.Bilgi.Text = sonuc == null
                ? $"{_satirlar.Count} satır okundu · {gecerli} aktarılabilir · {hatali} hatalı (kırmızı, aktarılmaz) · '·' ile başlayan sütunlar dosyadan okunan değerlerdir, eşleşmeyi kontrol edin"
                : $"Aktarım bitti · {sonuc.Count(k => k.Value == null)} eklendi · {sonuc.Count(k => k.Value != null)} atlandı · {hatali} hatalı";
            _aktar.IsEnabled = sonuc == null && gecerli > 0;
            _aktar.Content = gecerli > 0 && sonuc == null ? $"✅ {gecerli} satırı aktar" : "✅ Geçerli satırları aktar";
        }

        void Aktar()
        {
            var gecerli = _satirlar.Where(x => x.Gecerli).ToList();
            if (gecerli.Count == 0) return;
            if (!Arayuz.Onay($"{Tur.Ad}: {gecerli.Count} satır aktarılsın mı?\n\nKayıtlı olanlar atlanır, aynı kişi ikinci kez açılmaz. İşlem tek seferde yapılır; bir hata olursa hiçbir satır yazılmaz.")) return;
            var sonuc = new Dictionary<AktarimSatiri, string>();
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                using var c = Db.Ac();
                using var tx = c.BeginTransaction();
                foreach (var x in gecerli)
                {
                    try { sonuc[x] = Tur.Yaz(c, tx, x.Kaynak); }
                    catch (Exception ex) { throw new InvalidOperationException($"{x.Kaynak.Kaynak} ({x.AdSoyad}) yazılırken hata: {ex.Message}", ex); }
                }
                var eklenen = sonuc.Count(k => k.Value == null);
                Log.Yaz(c, tx, "Toplu Aktarım", $"{Tur.Ad} · {Path.GetFileName(_dosyaYolu)} · {eklenen} eklendi, {sonuc.Count - eklenen} atlandı, {_satirlar.Count - gecerli.Count} hatalı");
                tx.Commit();
            }
            finally { Mouse.OverrideCursor = null; }
            Goster(sonuc);
            Arayuz.Bilgi($"Aktarım tamamlandı.\n\n• Eklendi: {sonuc.Count(k => k.Value == null)}\n• Atlandı: {sonuc.Count(k => k.Value != null)} (nedeni 'Açıklama' sütununda)\n• Hatalı: {_satirlar.Count - gecerli.Count}");
        }
    }
}

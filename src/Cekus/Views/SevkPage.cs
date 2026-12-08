using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Cekus.Data;
using Cekus.Services;

namespace Cekus.Views
{
    /// <summary>Sevk kaydı ve dönüş formu. Riskli gebe, şüpheli tarama, lohusa depresyonu gibi durumlardan da açılır.</summary>
    public static class SevkFormlari
    {
        public static readonly string[] Bolumler = { "Gebe", "Lohusa", "Bebek-çocuk", "Ergen", "Aile planlaması", "Diğer" };
        public static readonly string[] Aciliyetler = { "Acil", "Öncelikli", "Rutin" };
        public const string Bekliyor = "Dönüş bekleniyor";
        public static readonly string[] Durumlar = { Bekliyor, "Döndü", "Gitmedi", "Takipten çıktı" };

        static IEnumerable<string> Kurumlar() =>
            Db.Tablo("SELECT DISTINCT Kurum FROM Sevk WHERE Kurum IS NOT NULL ORDER BY Kurum").Rows.Cast<DataRow>().Select(r => (string)r[0]);

        /// <summary>Yeni (id null) veya mevcut sevki açar. bolum/neden: başka bir formdan önerilen değerler.</summary>
        public static bool Kayit(int? id, int? kisiId = null, string bolum = null, string neden = null)
        {
            DataRow r = id == null ? null : Db.Tablo("SELECT * FROM Sevk WHERE Id=@i", ("@i", id)).Rows.Cast<DataRow>().FirstOrDefault();
            if (r != null) kisiId = (int)r["KisiId"];
            kisiId ??= KisiSecWindow.Ac("Sevk edilecek kişiyi seçin");
            if (kisiId == null) return false;
            object D(string a, object y = null) => r != null ? r[a] : y;
            var ad = KisiFormu.AdSoyad(kisiId.Value);
            var alanlar = new List<Alan>
            {
                new("Tarih", "Sevk tarihi", AlanTuru.Tarih, D("Tarih", DateTime.Today)) { Zorunlu = true },
                new("Bolum", "Bölüm", AlanTuru.Secim, D("Bolum", bolum)) { Secenekler = Bolumler, Zorunlu = true },
                new("Neden", "Sevk nedeni", AlanTuru.CokSatir, D("Neden", neden)) { Zorunlu = true, AzamiUzunluk = 300 },
                new("Kurum", "Sevk edilen kurum / bölüm", AlanTuru.SecimYazilabilir, D("Kurum")) { Secenekler = Kurumlar(), Genis = true },
                new("Aciliyet", "Aciliyet", AlanTuru.Secim, D("Aciliyet", "Rutin")) { Secenekler = Aciliyetler },
                new("Yapan", "Sevk eden", AlanTuru.SecimYazilabilir, D("Yapan", Oturum.AdSoyad)) { Secenekler = GebeFormlari.Kullanicilar() },
                new("_d", "Dönüş (sonuç geldiğinde doldurun)", AlanTuru.Baslik),
                new("Durum", "Durum", AlanTuru.Secim, D("Durum", Bekliyor)) { Secenekler = Durumlar, Zorunlu = true },
                new("DonusTarihi", "Dönüş tarihi", AlanTuru.Tarih, D("DonusTarihi")),
                new("Sonuc", "Sonuç / epikriz özeti", AlanTuru.CokSatir, D("Sonuc")) { AzamiUzunluk = 500 },
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            var f = new FormPenceresi($"Sevk — {ad}", alanlar);
            f.AlanDegisti += (alan, p) =>
            {
                if (alan == "Durum" && p.Oku("Durum") is string dr && dr != Bekliyor && p.Oku("DonusTarihi") == null)
                    p.Yaz("DonusTarihi", DateTime.Today);
            };
            f.Dogrulama = d =>
            {
                var t = (DateTime)d["Tarih"];
                if (t > DateTime.Today) return "Sevk tarihi bugünden ileri olamaz.";
                if (d["DonusTarihi"] is DateTime dt && dt < t) return "Dönüş tarihi sevk tarihinden önce olamaz.";
                if ((string)d["Durum"] == Bekliyor) d["DonusTarihi"] = null;
                return null;
            };
            var v = f.Goster();
            if (v == null) return false;
            if (id == null) { v["KisiId"] = kisiId; v["KayitEden"] = Oturum.KullaniciAdi; }
            Db.Kaydet("Sevk", id, v);
            Log.Yaz(id == null ? "Sevk" : "Sevk Güncelle", $"{ad} · {v["Bolum"]} · {v["Durum"]}");
            return true;
        }

        /// <summary>Bir izlem formundan sonra "sevk kaydı açılsın mı?" sorusu.</summary>
        public static void Oner(int kisiId, string bolum, string neden)
        {
            if (Arayuz.Onay($"{neden}\n\nBu kişi için sevk kaydı açılsın mı? (Dönüşü Sevk Takibi ekranından izlenir.)"))
                Kayit(null, kisiId, bolum, neden);
        }
    }

    // =====================================================================
    // SEVK TAKİBİ
    // =====================================================================
    public class SevkPage : UserControl
    {
        readonly ComboBox _filtre = new() { Width = 220 };
        readonly TextBox _ara = new() { Width = 200, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly Liste _liste = new(null, new[] { "Id", "KisiId" });

        static readonly (string Ad, string Kosul)[] Filtreler =
        {
            ("Dönüşü beklenenler", "s.Durum = N'Dönüş bekleniyor'"),
            ("Son 3 ay (tümü)", "s.Tarih >= DATEADD(month,-3,CAST(GETDATE() AS date))"),
            ("Bu yıl (tümü)", "YEAR(s.Tarih) = YEAR(GETDATE())"),
            ("Tümü", "1 = 1"),
        };

        public SevkPage()
        {
            var dp = Gorsel.Sayfa("Sevk Takibi",
                "Riskli gebe, şüpheli tarama, lohusa depresyonu gibi durumlarda yapılan sevkler ve dönüşleri. 14 günden uzun süredir dönüşü beklenen sevkler kırmızı görünür; " +
                "danışanı arayıp sonucu öğrendiğinizde 'Dönüş gir' ile kapatın.");
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(Gorsel.Etiket("Ara:"));
            ust.Children.Add(_ara);
            foreach (var f in Filtreler) _filtre.Items.Add(f.Ad);
            _filtre.SelectedIndex = 0;
            ust.Children.Add(_filtre);
            Gorsel.Ust(dp, ust);

            var b = _liste.Butonlar.Children;
            b.Add(Gorsel.Buton("+ Yeni sevk", () => { if (SevkFormlari.Kayit(null)) Listele(); }, true));
            b.Add(Gorsel.Buton("Dönüş gir / düzenle", Duzenle));
            b.Add(Gorsel.Buton("Danışan bilgileri", () => { if (_liste.SeciliYadaUyar() is { } r && KisiFormu.Ac((int)r["KisiId"]) != null) Listele(); }));
            b.Add(Gorsel.Buton("Sil", Sil));
            b.Add(Gorsel.Buton("Excel'e aktar", () =>
            {
                var dt = ((DataView)_liste.Grid.ItemsSource).ToTable();
                dt.Columns.Remove("Id"); dt.Columns.Remove("KisiId");
                Arayuz.ExcelKaydetVeAc("Sevk Listesi.xlsx", y => ExcelRapor.TabloAktar(dt, "Sevkler", $"SEVK LİSTESİ · {_filtre.SelectedItem}", y));
            }));
            _liste.Grid.MouseDoubleClick += (s, e) => { if (_liste.Secili != null) Duzenle(); };
            _liste.Grid.LoadingRow += (s, e) =>
            {
                if (e.Row.Item is DataRowView r && r["Durum"] as string == SevkFormlari.Bekliyor && r["Geçen Gün"] is int g && g > 14)
                    e.Row.Background = Gorsel.R("#FDE7E9");
                else e.Row.ClearValue(BackgroundProperty);
            };
            dp.Children.Add(_liste);
            Content = dp;

            _ara.TextChanged += (s, e) => Listele();
            _filtre.SelectionChanged += (s, e) => Listele();
            Loaded += (s, e) => Listele();
        }

        void Listele()
        {
            try
            {
                var a = Gorsel.Temiz(_ara.Text);
                _liste.Doldur(Db.Tablo($@"SELECT s.Id, s.KisiId, s.Tarih, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No], k.Telefon,
                        s.Bolum AS [Bölüm], s.Aciliyet, s.Neden, s.Kurum, s.Durum,
                        DATEDIFF(day, s.Tarih, ISNULL(s.DonusTarihi, CAST(GETDATE() AS date))) AS [Geçen Gün],
                        s.DonusTarihi AS [Dönüş Tarihi], s.Sonuc AS [Sonuç], s.Yapan AS [Sevk Eden]
                    FROM Sevk s JOIN Kisi k ON k.Id = s.KisiId
                    WHERE {Filtreler[Math.Max(0, _filtre.SelectedIndex)].Kosul}
                      AND (@a = N'' OR k.Ad + N' ' + k.Soyad LIKE N'%' + @a + N'%' OR k.TcKimlikNo LIKE @a + N'%' OR s.Kurum LIKE N'%' + @a + N'%' OR s.Neden LIKE N'%' + @a + N'%')
                    ORDER BY CASE WHEN s.Durum = N'Dönüş bekleniyor' THEN 0 ELSE 1 END, s.Tarih", ("@a", a)));
                _liste.Bilgi.Text = $"{_liste.Grid.Items.Count} sevk · çift tıklayınca dönüş girilir · kırmızı: 14 günden uzun süredir dönüş bekleniyor";
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void Duzenle()
        {
            if (_liste.SeciliYadaUyar() is { } r && SevkFormlari.Kayit((int)r["Id"])) Listele();
        }

        void Sil()
        {
            if (_liste.SeciliYadaUyar() is not { } r) return;
            if (!Arayuz.Onay($"{r["Ad Soyad"]} · {(DateTime)r["Tarih"]:dd.MM.yyyy} sevki silinsin mi?")) return;
            Db.Calistir("DELETE FROM Sevk WHERE Id=@i", ("@i", r["Id"]));
            Log.Yaz("Sevk Sil", $"{r["Ad Soyad"]} · {(DateTime)r["Tarih"]:dd.MM.yyyy}");
            Listele();
        }
    }
}

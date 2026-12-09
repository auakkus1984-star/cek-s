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
    public static class ApFormlari
    {
        public static readonly string[] Islemler = { "Yeni kabul", "Devam (kontrol / malzeme)", "Yöntem değişikliği", "Bırakma", "Yalnız danışmanlık" };

        static List<(int Id, string Ad, string Birim)> Malzemeler() =>
            Db.Tablo("SELECT Id, Ad, Birim FROM Malzeme WHERE Aktif=1 ORDER BY Ad").Rows.Cast<DataRow>()
              .Select(r => ((int)r["Id"], (string)r["Ad"], (string)r["Birim"])).ToList();

        public static decimal Stok(int malzemeId) =>
            Convert.ToDecimal(Db.Deger(StokSql + " WHERE MalzemeId=@m", ("@m", malzemeId)) ?? 0m);

        public const string StokSql = "SELECT ISNULL(SUM(CASE WHEN Tur = N'Çıkış' THEN -Miktar ELSE Miktar END), 0) FROM MalzemeHareket";

        public static bool Kayit(int? id, int? kisiId = null)
        {
            DataRow r = id == null ? null : Db.Tablo("SELECT * FROM ApKayit WHERE Id=@i", ("@i", id)).Rows.Cast<DataRow>().FirstOrDefault();
            if (r != null) kisiId = (int)r["KisiId"];
            kisiId ??= KisiSecWindow.Ac("Aile planlaması danışanı seçin", null, "Kadın");
            if (kisiId == null) return false;
            object D(string a, object y = null) => r != null ? r[a] : y;
            var ad = KisiFormu.AdSoyad(kisiId.Value);
            var yontemler = Db.Tablo("SELECT Ad, KontrolGun FROM ApYontem WHERE Aktif=1 ORDER BY Id").Rows.Cast<DataRow>()
                .ToDictionary(x => (string)x["Ad"], x => (int)x["KontrolGun"]);
            var malz = Malzemeler();
            string malzAd = null;
            if (r != null && r["MalzemeId"] is int mid) malzAd = malz.FirstOrDefault(m => m.Id == mid).Ad;
            // Son kayıttaki yöntemi öner
            var sonYontem = r == null ? Db.Deger("SELECT TOP 1 Yontem FROM ApKayit WHERE KisiId=@k ORDER BY Tarih DESC, Id DESC", ("@k", kisiId)) as string : null;

            var alanlar = new List<Alan>
            {
                new("Tarih", "Tarih", AlanTuru.Tarih, D("Tarih", DateTime.Today)) { Zorunlu = true },
                new("Islem", "İşlem", AlanTuru.Secim, D("Islem", sonYontem == null ? "Yeni kabul" : "Devam (kontrol / malzeme)")) { Secenekler = Islemler, Zorunlu = true },
                new("Yontem", "Yöntem", AlanTuru.SecimYazilabilir, D("Yontem", sonYontem)) { Secenekler = yontemler.Keys, Zorunlu = true, Genis = true },
                new("_Malzeme", "Verilen / uygulanan malzeme", AlanTuru.Secim, malzAd) { Secenekler = new[] { "" }.Concat(malz.Select(m => m.Ad)) },
                new("Miktar", "Miktar", AlanTuru.Ondalik, D("Miktar")) { Ipucu = "Kaydedince stoktan düşülür" },
                new("SonrakiKontrol", "Sonraki kontrol tarihi", AlanTuru.Tarih, D("SonrakiKontrol")) { Ipucu = "Yönteme göre önerilir" },
                new("Yapan", "İşlemi yapan", AlanTuru.SecimYazilabilir, D("Yapan", Oturum.AdSoyad)) { Secenekler = GebeFormlari.Kullanicilar() },
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            var f = new FormPenceresi($"Aile Planlaması — {ad}", alanlar);
            f.AlanDegisti += (alan, p) =>
            {
                if (alan is "Yontem" or "Tarih" && p.Oku("Yontem") is string y && yontemler.TryGetValue(y, out var gun) && gun > 0 && p.Oku("Tarih") is DateTime t)
                    p.Yaz("SonrakiKontrol", t.AddDays(gun));
                if (alan == "Yontem" && p.Oku("Yontem") is string y2 && p.Oku("_Malzeme") == null)
                {
                    var es = malz.FirstOrDefault(m => string.Equals(m.Ad, y2, StringComparison.CurrentCultureIgnoreCase));
                    if (es.Ad != null) p.Yaz("_Malzeme", es.Ad);
                }
            };
            int? malzemeId = null;
            f.Dogrulama = d =>
            {
                if ((DateTime)d["Tarih"] > DateTime.Today) return "Tarih bugünden ileri olamaz.";
                malzemeId = null;
                if (d["_Malzeme"] is string m && m != "")
                {
                    malzemeId = malz.First(x => x.Ad == m).Id;
                    if (d["Miktar"] is not decimal mk || mk <= 0) return "Malzeme seçildiyse miktarı girin.";
                    var mevcut = Stok(malzemeId.Value) + (r != null && r["MalzemeId"] is int eski && eski == malzemeId && r["Miktar"] is decimal em ? em : 0);
                    if (mk > mevcut && !Arayuz.Onay($"Stokta {mevcut:0.##} {malz.First(x => x.Id == malzemeId).Birim} {m} görünüyor; {mk:0.##} çıkış yapılacak.\nStok eksiye düşecek. Yine de kaydedilsin mi?"))
                        return "Kayıt yapılmadı.";
                }
                else d["Miktar"] = null;
                return null;
            };
            var v = f.Goster();
            if (v == null) return false;

            using var c = Db.Ac();
            using var tx = c.BeginTransaction();
            v.Remove("_Malzeme");
            v["MalzemeId"] = malzemeId;
            if (id == null) { v["KisiId"] = kisiId; v["KayitEden"] = Oturum.KullaniciAdi; }
            var apId = Db.Kaydet(c, tx, "ApKayit", id, v);
            Db.Calistir(c, tx, "DELETE FROM MalzemeHareket WHERE ApKayitId=@a", ("@a", apId));
            if (malzemeId != null)
                Db.Calistir(c, tx, @"INSERT INTO MalzemeHareket(MalzemeId,Tarih,Tur,Miktar,Aciklama,ApKayitId,KayitEden)
                                     VALUES(@m,@t,N'Çıkış',@q,@a,@ap,@k)",
                    ("@m", malzemeId), ("@t", v["Tarih"]), ("@q", v["Miktar"]), ("@a", $"AP: {ad} ({v["Islem"]})"), ("@ap", apId), ("@k", Oturum.KullaniciAdi));
            Log.Yaz(c, tx, id == null ? "AP Kaydı" : "AP Kaydı Güncelle", $"{ad} · {v["Islem"]} · {v["Yontem"]}");
            tx.Commit();
            return true;
        }
    }

    // =====================================================================
    // AİLE PLANLAMASI
    // =====================================================================
    public class ApPage : UserControl
    {
        readonly ComboBox _yil = new() { Width = 80 };
        readonly ComboBox _ay = new() { Width = 110 };
        readonly CheckBox _tumYil = new() { Content = "Bütün yıl", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly TextBox _ara = new() { Width = 200, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly Liste _liste = new(null, new[] { "Id", "KisiId" });
        readonly Liste _kontrol = new(null, new[] { "Id", "KisiId" });

        public ApPage()
        {
            var dp = Gorsel.Sayfa("Aile Planlaması ve Üreme Sağlığı",
                "Her danışmanlık / malzeme verme işlemi ayrı satır olarak kaydedilir. Malzeme verildiğinde stoktan kendiliğinden düşer. " +
                "'Kontrolü gelenler' sekmesi, sonraki kontrol tarihi geçmiş veya 14 gün içinde olan danışanları gösterir.");
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(Gorsel.Etiket("Dönem"));
            ust.Children.Add(_yil);
            ust.Children.Add(_ay);
            ust.Children.Add(_tumYil);
            ust.Children.Add(Gorsel.Etiket("Ara:"));
            ust.Children.Add(_ara);
            Gorsel.Ust(dp, ust);
            Arayuz.DonemDoldur(_yil, _ay);
            _ay.SelectedIndex = DateTime.Today.Month - 1;
            _yil.SelectedItem = DateTime.Today.Year;

            var b = _liste.Butonlar.Children;
            b.Add(Gorsel.Buton("+ Yeni AP kaydı", () => { if (ApFormlari.Kayit(null)) Listele(); }, true));
            b.Add(Gorsel.Buton("Aynı kişiye yeni kayıt", () => { if (_liste.SeciliYadaUyar() is { } r && ApFormlari.Kayit(null, (int)r["KisiId"])) Listele(); }));
            b.Add(Gorsel.Buton("Düzenle", Duzenle));
            b.Add(Gorsel.Buton("Sil", Sil));
            b.Add(Gorsel.Buton("📥 Excel / PDF'den aktar", () => MainWindow.Ana?.Goster(new AktarimPage(4))));
            b.Add(Gorsel.Buton("Excel'e aktar", () =>
            {
                var dt = ((DataView)_liste.Grid.ItemsSource).ToTable();
                dt.Columns.Remove("Id"); dt.Columns.Remove("KisiId");
                Arayuz.ExcelKaydetVeAc($"AP Kayitlari {Donem()}.xlsx", y => ExcelRapor.TabloAktar(dt, "AP", $"AİLE PLANLAMASI KAYITLARI · {Donem()}", y, "Miktar"));
            }));
            _liste.Grid.MouseDoubleClick += (s, e) => { if (_liste.Secili != null) Duzenle(); };

            _kontrol.Butonlar.Children.Add(Gorsel.Buton("Kontrol kaydı gir", () =>
            { if (_kontrol.SeciliYadaUyar() is { } r && ApFormlari.Kayit(null, (int)r["KisiId"])) Listele(); }, true));
            _kontrol.Butonlar.Children.Add(Gorsel.Buton("Excel'e aktar", () =>
            {
                var dt = ((DataView)_kontrol.Grid.ItemsSource).ToTable();
                dt.Columns.Remove("Id"); dt.Columns.Remove("KisiId");
                Arayuz.ExcelKaydetVeAc("AP Kontrol Listesi.xlsx", y => ExcelRapor.TabloAktar(dt, "Kontrol", "AİLE PLANLAMASI KONTROLÜ GELEN DANIŞANLAR", y));
            }));

            var tab = new TabControl();
            tab.Items.Add(new TabItem { Header = "Kayıtlar", Padding = new Thickness(12, 4, 12, 4), Content = new Border { Padding = new Thickness(8), Child = _liste } });
            tab.Items.Add(new TabItem { Header = "Kontrolü gelenler", Padding = new Thickness(12, 4, 12, 4), Content = new Border { Padding = new Thickness(8), Child = _kontrol } });
            dp.Children.Add(tab);
            Content = dp;

            _yil.SelectionChanged += (s, e) => Listele();
            _ay.SelectionChanged += (s, e) => Listele();
            _tumYil.Checked += (s, e) => Listele();
            _tumYil.Unchecked += (s, e) => Listele();
            _ara.TextChanged += (s, e) => Listele();
            Loaded += (s, e) => Listele();
        }

        string Donem() => _yil.SelectedItem == null ? "" : _tumYil.IsChecked == true ? $"{_yil.SelectedItem}" : $"{AyAdlari.Ad(_ay.SelectedIndex + 1)} {_yil.SelectedItem}";

        void Listele()
        {
            if (_yil.SelectedItem == null || _ay.SelectedIndex < 0) return;
            try
            {
                int yil = (int)_yil.SelectedItem;
                var bas = _tumYil.IsChecked == true ? new DateTime(yil, 1, 1) : new DateTime(yil, _ay.SelectedIndex + 1, 1);
                var bit = _tumYil.IsChecked == true ? bas.AddYears(1) : bas.AddMonths(1);
                var a = Gorsel.Temiz(_ara.Text);
                _liste.Doldur(Db.Tablo(@"SELECT a.Id, a.KisiId, a.Tarih, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                        a.Islem AS [İşlem], a.Yontem AS [Yöntem], m.Ad AS [Malzeme], a.Miktar, m.Birim, a.SonrakiKontrol AS [Sonraki Kontrol], a.Yapan, a.Notlar
                    FROM ApKayit a JOIN Kisi k ON k.Id = a.KisiId LEFT JOIN Malzeme m ON m.Id = a.MalzemeId
                    WHERE a.Tarih >= @b AND a.Tarih < @e
                      AND (@a = N'' OR k.Ad + N' ' + k.Soyad LIKE N'%' + @a + N'%' OR k.TcKimlikNo LIKE @a + N'%' OR a.Yontem LIKE N'%' + @a + N'%')
                    ORDER BY a.Tarih DESC, a.Id DESC", ("@b", bas), ("@e", bit), ("@a", a)));

                // Her danışanın son kaydı; bırakma değilse ve kontrol tarihi yakınsa / geçtiyse
                _kontrol.Doldur(Db.Tablo(@"WITH son AS (
                        SELECT a.*, ROW_NUMBER() OVER (PARTITION BY a.KisiId ORDER BY a.Tarih DESC, a.Id DESC) AS rn FROM ApKayit a)
                    SELECT s.Id, s.KisiId, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.Telefon, k.Mahalle, s.Yontem AS [Yöntem], s.Tarih AS [Son İşlem],
                        s.SonrakiKontrol AS [Kontrol Tarihi], DATEDIFF(day, CAST(GETDATE() AS date), s.SonrakiKontrol) AS [Kalan Gün]
                    FROM son s JOIN Kisi k ON k.Id = s.KisiId
                    WHERE s.rn = 1 AND s.Islem <> N'Bırakma' AND k.Aktif = 1 AND s.SonrakiKontrol IS NOT NULL
                      AND s.SonrakiKontrol <= DATEADD(day, 14, CAST(GETDATE() AS date))
                    ORDER BY s.SonrakiKontrol"));
                _kontrol.Bilgi.Text = $"{_kontrol.Grid.Items.Count} danışan · eksi 'Kalan Gün' kontrolün geçtiğini gösterir";
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void Duzenle()
        {
            if (_liste.SeciliYadaUyar() is { } r && ApFormlari.Kayit((int)r["Id"])) Listele();
        }

        void Sil()
        {
            if (_liste.SeciliYadaUyar() is not { } r) return;
            if (!Arayuz.Onay($"{r["Ad Soyad"]} · {(DateTime)r["Tarih"]:dd.MM.yyyy} kaydı silinsin mi? (Bağlı stok çıkışı da geri alınır.)")) return;
            Db.Calistir("DELETE FROM ApKayit WHERE Id=@i", ("@i", r["Id"]));
            Log.Yaz("AP Kaydı Sil", $"{r["Ad Soyad"]} · {(DateTime)r["Tarih"]:dd.MM.yyyy} · {r["Yöntem"]}");
            Listele();
        }
    }

    // =====================================================================
    // MALZEME STOK
    // =====================================================================
    public class StokPage : UserControl
    {
        readonly Liste _stok = new(null, new[] { "Id" });
        readonly Liste _hareket = new(null, new[] { "Id", "ApKayitId" });
        readonly TextBlock _hareketBaslik = new() { FontWeight = FontWeights.Bold, Foreground = Gorsel.R("#1F3A5F"), Margin = new Thickness(0, 4, 0, 6) };

        public StokPage()
        {
            var dp = Gorsel.Sayfa("Malzeme Stok (Aile Planlaması)",
                "Gelen malzemeyi 'Giriş' ile, sayım farkını 'Sayım düzeltme' ile girin. Aile planlaması kaydında verilen malzeme stoktan kendiliğinden düşer. " +
                "Stok, kritik seviyenin altına inen malzemeler kırmızı görünür. Malzeme tanımları: Tanımlar → Malzemeler.");
            var b = _stok.Butonlar.Children;
            b.Add(Gorsel.Buton("+ Malzeme girişi", () => Hareket("Giriş"), true));
            b.Add(Gorsel.Buton("Sayım düzeltme", () => Hareket("Sayım")));
            b.Add(Gorsel.Buton("Diğer çıkış (fire, devir...)", () => Hareket("Çıkış")));
            b.Add(Gorsel.Buton("Excel'e aktar", () =>
            {
                var dt = ((DataView)_stok.Grid.ItemsSource).ToTable();
                dt.Columns.Remove("Id");
                Arayuz.ExcelKaydetVeAc("Malzeme Stok.xlsx", y => ExcelRapor.TabloAktar(dt, "Stok", $"MALZEME STOK DURUMU · {DateTime.Today:dd.MM.yyyy}", y));
            }));
            _stok.Grid.SelectionChanged += (s, e) => HareketListele();
            _stok.Grid.LoadingRow += (s, e) =>
            {
                if (e.Row.Item is DataRowView r && r["Durum"] as string == "KRİTİK") e.Row.Background = Gorsel.R("#FDE7E9");
                else e.Row.ClearValue(BackgroundProperty);
            };
            _hareket.Butonlar.Children.Add(Gorsel.Buton("Hareketi sil", HareketSil));

            var alt = new DockPanel();
            Gorsel.Ust(alt, _hareketBaslik);
            alt.Children.Add(_hareket);
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
            Grid.SetRow(_stok, 0);
            var ayirici = new GridSplitter { Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Gorsel.R("#E1E6EC") };
            Grid.SetRow(ayirici, 1);
            Grid.SetRow(alt, 2);
            g.Children.Add(_stok); g.Children.Add(ayirici); g.Children.Add(alt);
            dp.Children.Add(g);
            Content = dp;
            Loaded += (s, e) => Listele();
        }

        void Listele()
        {
            try
            {
                var bas = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                _stok.Doldur(Db.Tablo(@"SELECT m.Id, m.Ad AS [Malzeme], m.Birim,
                        ISNULL(SUM(CASE WHEN h.Tur = N'Çıkış' THEN -h.Miktar ELSE h.Miktar END), 0) AS [Mevcut Stok],
                        m.KritikSeviye AS [Kritik Seviye],
                        ISNULL(SUM(CASE WHEN h.Tur = N'Giriş' AND h.Tarih >= @b THEN h.Miktar END), 0) AS [Bu Ay Giriş],
                        ISNULL(SUM(CASE WHEN h.Tur = N'Çıkış' AND h.Tarih >= @b THEN h.Miktar END), 0) AS [Bu Ay Çıkış],
                        CASE WHEN ISNULL(SUM(CASE WHEN h.Tur = N'Çıkış' THEN -h.Miktar ELSE h.Miktar END), 0) <= m.KritikSeviye THEN N'KRİTİK' ELSE N'' END AS [Durum]
                    FROM Malzeme m LEFT JOIN MalzemeHareket h ON h.MalzemeId = m.Id
                    WHERE m.Aktif = 1
                    GROUP BY m.Id, m.Ad, m.Birim, m.KritikSeviye ORDER BY m.Ad", ("@b", bas)));
                HareketListele();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void HareketListele()
        {
            var r = _stok.Secili;
            _hareketBaslik.Text = r == null ? "Hareketler: bir malzeme seçin" : $"Hareketler: {r["Malzeme"]} (son 1000)";
            try
            {
                _hareket.Doldur(Db.Tablo(@"SELECT TOP 1000 h.Id, h.ApKayitId, h.Tarih, h.Tur AS [Tür], h.Miktar, h.Aciklama AS [Açıklama], h.KayitEden AS [Kaydeden]
                    FROM MalzemeHareket h WHERE h.MalzemeId = @m ORDER BY h.Tarih DESC, h.Id DESC", ("@m", r == null ? 0 : (int)r["Id"])));
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void Hareket(string tur)
        {
            if (_stok.SeciliYadaUyar("bir malzeme") is not { } r) return;
            var mevcut = Convert.ToDecimal(r["Mevcut Stok"]);
            var alanlar = new List<Alan>
            {
                new("Tarih", "Tarih", AlanTuru.Tarih, DateTime.Today) { Zorunlu = true },
                new("Miktar", tur == "Sayım" ? $"Sayılan miktar ({r["Birim"]})" : $"Miktar ({r["Birim"]})", AlanTuru.Ondalik) { Zorunlu = true },
                new("Aciklama", "Açıklama", AlanTuru.Metin) { Genis = true, AzamiUzunluk = 300,
                    Ipucu = tur == "Giriş" ? "ör. İl Sağlık deposundan, irsaliye no ..." : tur == "Sayım" ? "Sayım sonucu bulunan gerçek miktarı yazın" : "ör. son kullanma tarihi geçti, başka birime devir" },
            };
            var baslik = tur switch { "Giriş" => "Malzeme Girişi", "Sayım" => "Sayım Düzeltme", _ => "Diğer Çıkış" };
            var f = new FormPenceresi($"{baslik} — {r["Malzeme"]}", alanlar, $"Mevcut stok: {mevcut:0.##} {r["Birim"]}");
            f.Dogrulama = d =>
            {
                if ((DateTime)d["Tarih"] > DateTime.Today) return "Tarih bugünden ileri olamaz.";
                if ((decimal)d["Miktar"] < 0 || (tur != "Sayım" && (decimal)d["Miktar"] == 0)) return "Miktar sıfırdan büyük olmalı.";
                return null;
            };
            var v = f.Goster();
            if (v == null) return;
            var miktar = (decimal)v["Miktar"];
            string kayitTur = tur;
            if (tur == "Sayım")
            {
                miktar -= mevcut; // fark kaydı (+/-)
                if (miktar == 0) { Arayuz.Bilgi("Sayım, mevcut stokla aynı; düzeltme gerekmedi."); return; }
                kayitTur = "Sayım farkı";
                v["Aciklama"] = $"Sayım: {(decimal)v["Miktar"]:0.##} (önceki {mevcut:0.##})" + (v["Aciklama"] is string a ? " · " + a : "");
            }
            Db.Calistir(@"INSERT INTO MalzemeHareket(MalzemeId,Tarih,Tur,Miktar,Aciklama,KayitEden) VALUES(@m,@t,@tur,@q,@a,@k)",
                ("@m", r["Id"]), ("@t", v["Tarih"]), ("@tur", kayitTur), ("@q", miktar), ("@a", v["Aciklama"]), ("@k", Oturum.KullaniciAdi));
            Log.Yaz("Stok " + kayitTur, $"{r["Malzeme"]} · {miktar:0.##}");
            Listele();
        }

        void HareketSil()
        {
            if (_hareket.SeciliYadaUyar("bir hareket") is not { } h) return;
            if (h["ApKayitId"] is int)
            {
                Arayuz.Bilgi("Bu çıkış bir aile planlaması kaydından geliyor. O kaydı 'Aile Planlaması' ekranından düzenleyin veya silin.");
                return;
            }
            if (!Arayuz.Onay($"{(DateTime)h["Tarih"]:dd.MM.yyyy} · {h["Tür"]} · {h["Miktar"]} hareketi silinsin mi?")) return;
            Db.Calistir("DELETE FROM MalzemeHareket WHERE Id=@i", ("@i", h["Id"]));
            Log.Yaz("Stok Hareketi Sil", $"{_stok.Secili?["Malzeme"]} · {h["Tür"]} {h["Miktar"]}");
            Listele();
        }
    }
}

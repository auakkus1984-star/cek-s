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
    public static class CocukFormlari
    {
        static readonly string[] Beslenmeler = { "Yalnız anne sütü", "Anne sütü + mama", "Yalnız mama", "Anne sütü + ek gıda", "Ek gıda / aile sofrası" };
        static readonly string[] Taramalar = { "Normal", "Şüpheli (sevk edildi)", "Yapılmadı" };

        public static bool Izlem(int? id, int kisiId)
        {
            var k = Db.Tablo("SELECT Ad + N' ' + Soyad AS AdSoyad, DogumTarihi FROM Kisi WHERE Id=@k", ("@k", kisiId)).Rows[0];
            if (k["DogumTarihi"] is not DateTime dogum)
            {
                if (!Arayuz.Onay("Bu kişinin doğum tarihi girilmemiş; izlem zamanları doğum tarihine göre hesaplanır. Şimdi girilsin mi?")) return false;
                if (KisiFormu.Ac(kisiId) == null) return false;
                if (Db.Deger("SELECT DogumTarihi FROM Kisi WHERE Id=@k", ("@k", kisiId)) is not DateTime d2) return false;
                dogum = d2;
            }
            DataRow r = id == null ? null : Db.Tablo("SELECT * FROM CocukIzlem WHERE Id=@i", ("@i", id)).Rows.Cast<DataRow>().FirstOrDefault();
            object D(string a, object y = null) => r != null ? r[a] : y;
            var bugun = DateTime.Today;
            var izlemAdlari = Db.Tablo("SELECT Ad FROM IzlemTakvimi WHERE Tur IN (N'Bebek', N'Çocuk', N'Ergen') ORDER BY Sira").Rows.Cast<DataRow>().Select(x => (string)x[0]).ToList();
            izlemAdlari.Add("Ara izlem / ek muayene");
            var onceki = Db.Tablo("SELECT TOP 1 Tarih, Kilo, Boy FROM CocukIzlem WHERE KisiId=@k AND Id<>@i ORDER BY Tarih DESC", ("@k", kisiId), ("@i", id ?? 0));
            string oncekiYazi = onceki.Rows.Count == 0 ? "İlk izlem" :
                $"Önceki izlem: {(DateTime)onceki.Rows[0]["Tarih"]:dd.MM.yyyy}" +
                (onceki.Rows[0]["Kilo"] is decimal ok ? $" · {ok:0.###} kg" : "") + (onceki.Rows[0]["Boy"] is decimal ob ? $" · {ob:0.#} cm" : "");

            var alanlar = new List<Alan>
            {
                new("Tarih", "İzlem tarihi", AlanTuru.Tarih, D("Tarih", bugun)) { Zorunlu = true },
                new("IzlemAdi", "İzlem", AlanTuru.SecimYazilabilir, D("IzlemAdi", r == null ? TakvimServisi.PencereBul("Çocuk", dogum, bugun)?.Ad : null)) { Secenekler = izlemAdlari },
                new("_o", "Ölçümler", AlanTuru.Baslik),
                new("Kilo", "Ağırlık (kg)", AlanTuru.Ondalik, D("Kilo")) { Ipucu = "ör. 3,250 · gram yazılırsa (3250) kg'a çevrilir" },
                new("Boy", "Boy (cm)", AlanTuru.Ondalik, D("Boy")),
                new("BasCevresi", "Baş çevresi (cm)", AlanTuru.Ondalik, D("BasCevresi")) { Ipucu = "Özellikle ilk 3 yaş" },
                new("Beslenme", "Beslenme", AlanTuru.Secim, D("Beslenme")) { Secenekler = Beslenmeler },
                new("_t", "Taramalar ve destekler", AlanTuru.Baslik),
                new("KalcaTaramasi", "Gelişimsel kalça taraması", AlanTuru.Secim, D("KalcaTaramasi")) { Secenekler = Taramalar },
                new("IsitmeTaramasi", "İşitme taraması", AlanTuru.Secim, D("IsitmeTaramasi")) { Secenekler = Taramalar },
                new("TopukKani", "Topuk kanı alındı / sorgulandı", AlanTuru.Onay, D("TopukKani", false)),
                new("DVitamini", "D vitamini verildi", AlanTuru.Onay, D("DVitamini", false)),
                new("DemirDestegi", "Demir desteği verildi", AlanTuru.Onay, D("DemirDestegi", false)),
                new("Yapan", "İzlemi yapan", AlanTuru.SecimYazilabilir, D("Yapan", Oturum.AdSoyad)) { Secenekler = GebeFormlari.Kullanicilar() },
                new("Gelisim", "Gelişim değerlendirmesi", AlanTuru.CokSatir, D("Gelisim")) { AzamiUzunluk = 300 },
                new("ErgenKonular", "Ergen danışmanlığı konuları", AlanTuru.CokSatir, D("ErgenKonular"))
                    { AzamiUzunluk = 300, Ipucu = "10 yaş ve üstü için: beslenme, fiziksel aktivite, ergenlik değişimleri, madde kullanımı, ruh sağlığı, güvenlik..." },
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            var f = new FormPenceresi($"Bebek / Çocuk / Ergen İzlemi — {k["AdSoyad"]}", alanlar,
                $"Doğum tarihi: {dogum:dd.MM.yyyy} · bugün {Hesap.YasYazi(dogum, bugun)} · {oncekiYazi}");
            f.AlanDegisti += (alan, p) =>
            {
                if (alan == "Tarih" && r == null && p.Oku("Tarih") is DateTime t)
                    p.Yaz("IzlemAdi", TakvimServisi.PencereBul("Çocuk", dogum, t)?.Ad);
            };
            f.Dogrulama = d =>
            {
                var t = (DateTime)d["Tarih"];
                if (t > DateTime.Today) return "İzlem tarihi bugünden ileri olamaz.";
                if (t < dogum) return "İzlem tarihi doğum tarihinden önce olamaz.";
                if (d["Kilo"] is decimal kg)
                {
                    if (kg > 300) { kg /= 1000m; d["Kilo"] = kg; }
                    if (kg < 0.3m || kg > 200) return "Ağırlık 0,3 – 200 kg arasında olmalı.";
                    if (onceki.Rows.Count > 0 && onceki.Rows[0]["Kilo"] is decimal oKilo && kg < oKilo && (DateTime)onceki.Rows[0]["Tarih"] < t)
                        Arayuz.Bilgi($"Dikkat: ağırlık önceki izleme göre azalmış ({oKilo:0.###} → {kg:0.###} kg). Gerekirse değerlendirin / sevk edin.");
                }
                if (d["Boy"] is decimal boy && (boy < 25 || boy > 230)) return "Boy 25 – 230 cm arasında olmalı.";
                if (d["BasCevresi"] is decimal bc && (bc < 20 || bc > 70)) return "Baş çevresi 20 – 70 cm arasında olmalı.";
                return null;
            };
            var v = f.Goster();
            if (v == null) return false;
            if (id == null) { v["KisiId"] = kisiId; v["KayitEden"] = Oturum.KullaniciAdi; }
            Db.Kaydet("CocukIzlem", id, v);
            Log.Yaz(id == null ? "Çocuk İzlemi" : "Çocuk İzlemi Güncelle", $"{k["AdSoyad"]} · {(DateTime)v["Tarih"]:dd.MM.yyyy} · {v["IzlemAdi"]}");
            if (id == null)
            {
                var sevk = new List<string>();
                if (v["KalcaTaramasi"] is string kt && kt.StartsWith("Şüpheli")) sevk.Add("kalça taraması şüpheli");
                if (v["IsitmeTaramasi"] is string it && it.StartsWith("Şüpheli")) sevk.Add("işitme taraması şüpheli");
                if (sevk.Count > 0)
                    SevkFormlari.Oner(kisiId, Hesap.Grup(dogum, (DateTime)v["Tarih"]) == "Ergen" ? "Ergen" : "Bebek-çocuk", "İzlemde: " + string.Join(", ", sevk) + ".");
            }
            return true;
        }
    }

    // =====================================================================
    // BEBEK - ÇOCUK - ERGEN
    // =====================================================================
    public class CocukPage : UserControl
    {
        readonly ComboBox _filtre = new() { Width = 200 };
        readonly TextBox _ara = new() { Width = 220, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly Liste _liste = new(null, new[] { "Id", "DogumHam" });
        readonly Liste _izlem = new(null, new[] { "Id" });
        readonly TextBlock _izlemBaslik = new() { FontWeight = FontWeights.Bold, Foreground = Gorsel.R("#1F3A5F"), Margin = new Thickness(0, 4, 0, 6) };

        static readonly (string Ad, string Kosul)[] Filtreler =
        {
            ("Bebekler (0-11 ay)", "k.DogumTarihi > DATEADD(year,-1,CAST(GETDATE() AS date))"),
            ("Çocuklar (1-9 yaş)", "k.DogumTarihi <= DATEADD(year,-1,CAST(GETDATE() AS date)) AND k.DogumTarihi > DATEADD(year,-10,CAST(GETDATE() AS date))"),
            ("Ergenler (10-18 yaş)", "k.DogumTarihi <= DATEADD(year,-10,CAST(GETDATE() AS date)) AND k.DogumTarihi > DATEADD(year,-19,CAST(GETDATE() AS date))"),
            ("0-18 yaş tümü", "k.DogumTarihi > DATEADD(year,-19,CAST(GETDATE() AS date))"),
        };

        public CocukPage()
        {
            var dp = Gorsel.Sayfa("Bebek, Çocuk ve Ergen İzlem",
                "İzlem adı, Sağlık Bakanlığı Bebek-Çocuk-Ergen İzlem Protokolü'ndeki zaman aralıklarına göre tarihten kendiliğinden önerilir. " +
                "'Sıradaki izlem' sütunu, yapılmamış ilk izlemi ve bitiş tarihini gösterir.");
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(Gorsel.Etiket("Ara:"));
            ust.Children.Add(_ara);
            foreach (var f in Filtreler) _filtre.Items.Add(f.Ad);
            _filtre.SelectedIndex = 0;
            ust.Children.Add(_filtre);
            Gorsel.Ust(dp, ust);

            var b = _liste.Butonlar.Children;
            b.Add(Gorsel.Buton("🩺 İzlem ekle", () => { if (Sec() is { } r && CocukFormlari.Izlem(null, (int)r["Id"])) Listele(); }, true));
            b.Add(Gorsel.Buton("+ Yeni bebek / çocuk", () =>
            {
                var id = KisiFormu.Ac(null);
                if (id != null) { Listele(); if (Arayuz.Onay("Kayıt açıldı. Şimdi izlem de girilsin mi?")) { CocukFormlari.Izlem(null, id.Value); Listele(); } }
            }));
            b.Add(Gorsel.Buton("Danışan bilgileri", () => { if (Sec() is { } r && KisiFormu.Ac((int)r["Id"]) != null) Listele(); }));
            b.Add(Gorsel.Buton("📥 Excel / PDF'den aktar", () => MainWindow.Ana?.Goster(new AktarimPage(3))));
            b.Add(Gorsel.Buton("Excel'e aktar", () =>
            {
                var dt = ((DataView)_liste.Grid.ItemsSource).ToTable();
                foreach (var c in new[] { "Id", "DogumHam" }) dt.Columns.Remove(c);
                Arayuz.ExcelKaydetVeAc("Cocuk Listesi.xlsx", y => ExcelRapor.TabloAktar(dt, "Liste", _filtre.SelectedItem.ToString().ToUpper(Gorsel.Tr), y));
            }));
            _liste.Grid.MouseDoubleClick += (s, e) => { if (Sec() is { } r && CocukFormlari.Izlem(null, (int)r["Id"])) Listele(); };
            _liste.Grid.SelectionChanged += (s, e) => IzlemListele();

            _izlem.Butonlar.Children.Add(Gorsel.Buton("Düzenle", Duzenle));
            _izlem.Butonlar.Children.Add(Gorsel.Buton("Sil", Sil));
            _izlem.Grid.MouseDoubleClick += (s, e) => { if (_izlem.Secili != null) Duzenle(); };

            var alt = new DockPanel();
            Gorsel.Ust(alt, _izlemBaslik);
            alt.Children.Add(_izlem);
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
            Grid.SetRow(_liste, 0);
            var ayirici = new GridSplitter { Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Gorsel.R("#E1E6EC") };
            Grid.SetRow(ayirici, 1);
            Grid.SetRow(alt, 2);
            g.Children.Add(_liste); g.Children.Add(ayirici); g.Children.Add(alt);
            dp.Children.Add(g);
            Content = dp;

            _ara.TextChanged += (s, e) => Listele();
            _filtre.SelectionChanged += (s, e) => Listele();
            Loaded += (s, e) => Listele();
        }

        DataRowView Sec() => _liste.SeciliYadaUyar("bir kişi");

        void Listele()
        {
            try
            {
                var a = Gorsel.Temiz(_ara.Text);
                var dt = Db.Tablo($@"SELECT k.Id, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No], k.DogumTarihi AS [Doğum Tarihi],
                        k.DogumTarihi AS DogumHam, CAST(N'' AS nvarchar(30)) AS [Yaş], k.Cinsiyet, an.Ad + N' ' + an.Soyad AS [Anne], k.Telefon, k.Mahalle,
                        (SELECT COUNT(*) FROM CocukIzlem c WHERE c.KisiId = k.Id) AS [İzlem Sayısı],
                        (SELECT MAX(c.Tarih) FROM CocukIzlem c WHERE c.KisiId = k.Id) AS [Son İzlem],
                        CAST(N'' AS nvarchar(120)) AS [Sıradaki İzlem]
                    FROM Kisi k LEFT JOIN Kisi an ON an.Id = k.AnneKisiId
                    WHERE k.Aktif = 1 AND k.DogumTarihi IS NOT NULL AND {Filtreler[Math.Max(0, _filtre.SelectedIndex)].Kosul}
                      AND (@a = N'' OR k.Ad + N' ' + k.Soyad LIKE N'%' + @a + N'%' OR k.TcKimlikNo LIKE @a + N'%' OR an.Ad + N' ' + an.Soyad LIKE N'%' + @a + N'%')
                    ORDER BY k.DogumTarihi DESC", ("@a", a));
                Dictionary<int, TakvimSatiri> siradaki;
                try
                {
                    siradaki = TakvimServisi.Hesapla()
                        .Where(x => x.Tur is "Bebek" or "Çocuk" or "Ergen" && x.Durum != TakvimServisi.Kacirildi)
                        .GroupBy(x => x.KisiId).ToDictionary(x => x.Key, x => x.OrderBy(y => y.Baslangic).First());
                }
                catch { siradaki = new Dictionary<int, TakvimSatiri>(); }
                foreach (DataRow r in dt.Rows)
                {
                    r["Yaş"] = Hesap.YasYazi(r["DogumHam"] as DateTime?);
                    if (siradaki.TryGetValue((int)r["Id"], out var s))
                        r["Sıradaki İzlem"] = $"{s.Izlem} · {(s.Durum == TakvimServisi.SuresiIcinde ? "son gün" : "başlangıç")} {(s.Durum == TakvimServisi.SuresiIcinde ? s.Bitis : s.Baslangic):dd.MM.yyyy}";
                }
                _liste.Doldur(dt);
                _liste.Bilgi.Text = $"{dt.Rows.Count} kişi · çift tıklayınca izlem eklenir";
                IzlemListele();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void IzlemListele()
        {
            var r = _liste.Secili;
            _izlemBaslik.Text = r == null ? "İzlemler: listeden bir kişi seçin" : $"İzlemler: {r["Ad Soyad"]}";
            try
            {
                var dt = Db.Tablo(@"SELECT c.Id, c.Tarih, c.IzlemAdi AS [İzlem], CAST(N'' AS nvarchar(30)) AS [Yaş],
                        c.Kilo AS [Ağırlık kg], c.Boy AS [Boy cm], c.BasCevresi AS [Baş Çevresi],
                        CASE WHEN c.Kilo IS NOT NULL AND c.Boy IS NOT NULL AND c.Boy > 0 THEN CAST(c.Kilo / ((c.Boy / 100.0) * (c.Boy / 100.0)) AS decimal(5,1)) END AS [BKİ],
                        c.Beslenme, c.KalcaTaramasi AS [Kalça], c.IsitmeTaramasi AS [İşitme], c.TopukKani AS [Topuk Kanı],
                        c.DVitamini AS [D Vit], c.DemirDestegi AS [Demir], c.Gelisim AS [Gelişim], c.ErgenKonular AS [Ergen Konuları], c.Yapan, c.Notlar,
                        k.DogumTarihi AS DogumHam
                    FROM CocukIzlem c JOIN Kisi k ON k.Id = c.KisiId WHERE c.KisiId = @k ORDER BY c.Tarih", ("@k", r == null ? 0 : (int)r["Id"]));
                foreach (DataRow x in dt.Rows) x["Yaş"] = Hesap.YasYazi(x["DogumHam"] as DateTime?, (DateTime)x["Tarih"]);
                dt.Columns.Remove("DogumHam");
                _izlem.Doldur(dt);
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void Duzenle()
        {
            if (_izlem.SeciliYadaUyar("bir izlem") is not { } i || _liste.Secili is not { } k) return;
            if (CocukFormlari.Izlem((int)i["Id"], (int)k["Id"])) Listele();
        }

        void Sil()
        {
            if (_izlem.SeciliYadaUyar("bir izlem") is not { } i) return;
            if (!Arayuz.Onay($"{(DateTime)i["Tarih"]:dd.MM.yyyy} tarihli izlem silinsin mi?")) return;
            Db.Calistir("DELETE FROM CocukIzlem WHERE Id=@i", ("@i", i["Id"]));
            Log.Yaz("Çocuk İzlemi Sil", $"{_liste.Secili?["Ad Soyad"]} · {(DateTime)i["Tarih"]:dd.MM.yyyy}");
            Listele();
        }
    }
}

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
    // =====================================================================
    // ANA SAYFA
    // =====================================================================
    public class OzetPage : UserControl
    {
        readonly WrapPanel _kartlar = new();
        readonly WrapPanel _kartlar2 = new();
        readonly Liste _bugun = new(null, new[] { "KisiId", "GebelikId", "TurHam" });

        public OzetPage()
        {
            var kok = new DockPanel { Margin = new Thickness(0, 0, 10, 0) };
            var ust = new StackPanel();
            var bas = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var yenile = Gorsel.Buton("Yenile", Yukle);
            DockPanel.SetDock(yenile, Dock.Right);
            bas.Children.Add(yenile);
            bas.Children.Add(new TextBlock { Text = $"Hoş geldiniz, {Oturum.AdSoyad}", Style = Gorsel.Stil("SayfaBaslik") });
            ust.Children.Add(bas);

            var hizli = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            hizli.Children.Add(Gorsel.Buton("🤰 Yeni gebe kaydı", () => { if (GebeFormlari.YeniGebelik() != null) Yukle(); }, true));
            hizli.Children.Add(Gorsel.Buton("👶 Bebek/çocuk izlemi", () =>
            {
                var k = KisiSecWindow.Ac("İzlem yapılacak bebek / çocuk / ergen", "k.DogumTarihi > DATEADD(year,-19,CAST(GETDATE() AS date))");
                if (k != null && CocukFormlari.Izlem(null, k.Value)) Yukle();
            }));
            hizli.Children.Add(Gorsel.Buton("💊 Aile planlaması kaydı", () => { if (ApFormlari.Kayit(null)) Yukle(); }));
            hizli.Children.Add(Gorsel.Buton("👤 Yeni danışan", () => { if (KisiFormu.Ac(null) != null) Yukle(); }));
            hizli.Children.Add(Gorsel.Buton("🌐 DYS'ye git", DysPage.DysAc));
            ust.Children.Add(hizli);

            ust.Children.Add(Kartlar.Bolum("📋 Takip durumu"));
            ust.Children.Add(_kartlar);
            ust.Children.Add(Kartlar.Bolum($"📊 {AyAdlari.Ad(DateTime.Today.Month)} {DateTime.Today.Year} faaliyetleri"));
            ust.Children.Add(_kartlar2);
            ust.Children.Add(Kartlar.Bolum("⏰ Son günü bu hafta olan izlemler (çift tıklayınca kayıt açılır)"));
            DockPanel.SetDock(ust, Dock.Top);
            kok.Children.Add(ust);

            _bugun.Grid.MinHeight = 160;
            _bugun.Grid.MouseDoubleClick += (s, e) => IzlemAc();
            kok.Children.Add(_bugun);
            Content = kok;
            Loaded += (s, e) => Yukle();
        }

        static int Sayi(string sql, params (string, object)[] p) => Convert.ToInt32(Db.Deger(sql, p) ?? 0);

        static Border Kart(string baslik, int deger, string alt, string renk, Action tikla)
        {
            var k = Kartlar.Kart(baslik, deger.ToString("N0", Gorsel.Tr), alt, renk);
            if (tikla != null)
            {
                k.Cursor = Cursors.Hand;
                k.ToolTip = "Açmak için tıklayın";
                k.MouseLeftButtonUp += (s, e) => tikla();
            }
            return k;
        }

        static void Ac(string menu) => MainWindow.Ana?.MenuAc(menu);

        void Yukle()
        {
            try
            {
                _kartlar.Children.Clear();
                _kartlar2.Children.Clear();
                var takvim = TakvimServisi.Hesapla();
                int suresi = takvim.Count(x => x.Durum == TakvimServisi.SuresiIcinde);
                int kacan = takvim.Count(x => x.Durum == TakvimServisi.Kacirildi);
                int yaklasan = takvim.Count(x => x.Durum == TakvimServisi.Yaklasan);
                int dogumYok = takvim.Count(x => x.Durum == TakvimServisi.DogumBilgisiYok);

                var gebe = Sayi("SELECT COUNT(*) FROM Gebelik g JOIN Kisi k ON k.Id=g.KisiId WHERE g.Durum=N'Devam ediyor' AND k.Aktif=1");
                var riskli = Sayi("SELECT COUNT(*) FROM Gebelik g JOIN Kisi k ON k.Id=g.KisiId WHERE g.Durum=N'Devam ediyor' AND g.Riskli=1 AND k.Aktif=1");
                var buAyDogum = Sayi("SELECT COUNT(*) FROM Gebelik WHERE Durum=N'Devam ediyor' AND YEAR(TahminiDogumTarihi)=YEAR(GETDATE()) AND MONTH(TahminiDogumTarihi)=MONTH(GETDATE())");
                var lohusa = Sayi("SELECT COUNT(*) FROM Gebelik WHERE Durum=N'Doğum yaptı' AND SonucTarihi >= DATEADD(day,-42,CAST(GETDATE() AS date))");
                var bebek = Sayi("SELECT COUNT(*) FROM Kisi WHERE Aktif=1 AND DogumTarihi > DATEADD(year,-1,CAST(GETDATE() AS date))");
                var apKontrol = Sayi(@"WITH son AS (SELECT a.*, ROW_NUMBER() OVER (PARTITION BY a.KisiId ORDER BY a.Tarih DESC, a.Id DESC) rn FROM ApKayit a)
                    SELECT COUNT(*) FROM son s JOIN Kisi k ON k.Id=s.KisiId WHERE s.rn=1 AND s.Islem<>N'Bırakma' AND k.Aktif=1
                      AND s.SonrakiKontrol IS NOT NULL AND s.SonrakiKontrol <= DATEADD(day,14,CAST(GETDATE() AS date))");
                var kritik = Sayi(@"SELECT COUNT(*) FROM (SELECT m.Id FROM Malzeme m LEFT JOIN MalzemeHareket h ON h.MalzemeId=m.Id WHERE m.Aktif=1
                    GROUP BY m.Id, m.KritikSeviye HAVING ISNULL(SUM(CASE WHEN h.Tur=N'Çıkış' THEN -h.Miktar ELSE h.Miktar END),0) <= m.KritikSeviye) x");

                _kartlar.Children.Add(Kart("Takipteki gebe", gebe, riskli > 0 ? $"{riskli} riskli gebe" : "Riskli gebe yok", "#1F3A5F", () => Ac("Gebe")));
                _kartlar.Children.Add(Kart("Riskli gebe", riskli, "Kırmızı ile işaretli", riskli > 0 ? "#C8102E" : "#1F3A5F",
                    () => { if (MainWindow.Ana != null) MainWindow.Ana.Goster(new GebePage().Riskliler()); }));
                _kartlar.Children.Add(Kart("Bu ay doğum beklenen", buAyDogum, "Tahmini doğum tarihi bu ay", "#1F3A5F", () => Ac("Gebe")));
                _kartlar.Children.Add(Kart("Lohusa (son 42 gün)", lohusa, "Doğum sonu izlem dönemi", "#1F3A5F",
                    () => { if (MainWindow.Ana != null) MainWindow.Ana.Goster(new GebePage().Lohusalar()); }));
                _kartlar.Children.Add(Kart("0-11 aylık bebek", bebek, "Takipteki bebek", "#1F3A5F", () => Ac("Bebek")));
                _kartlar.Children.Add(Kart("Yapılması gereken izlem", suresi + dogumYok, $"Süresi içinde: {suresi}" + (dogumYok > 0 ? $" · doğum bilgisi bekleyen: {dogumYok}" : ""),
                    suresi + dogumYok > 0 ? "#B26A00" : "#1B7F3A", () => Ac("İzlem Takvimi")));
                _kartlar.Children.Add(Kart("Yaklaşan izlem", yaklasan, $"{AyarServisi.Sayi("YaklasanGun", 14):0} gün içinde başlayacak", "#1F3A5F", () => Ac("İzlem Takvimi")));
                _kartlar.Children.Add(Kart("Kaçırılan izlem", kacan, $"Son {AyarServisi.Sayi("KacirilanGun", 60):0} günde süresi geçen", kacan > 0 ? "#C8102E" : "#1B7F3A", () => Ac("İzlem Takvimi")));
                _kartlar.Children.Add(Kart("AP kontrolü gelen", apKontrol, "Kontrol tarihi geçmiş / 14 gün içinde", apKontrol > 0 ? "#B26A00" : "#1F3A5F", () => Ac("Aile Planlaması")));
                var sevk = Sayi("SELECT COUNT(*) FROM Sevk WHERE Durum=N'Dönüş bekleniyor'");
                var sevkGeciken = Sayi("SELECT COUNT(*) FROM Sevk WHERE Durum=N'Dönüş bekleniyor' AND Tarih < DATEADD(day,-14,CAST(GETDATE() AS date))");
                _kartlar.Children.Add(Kart("Dönüşü beklenen sevk", sevk, sevkGeciken > 0 ? $"{sevkGeciken} tanesi 14 günü geçti" : "Geciken yok",
                    sevkGeciken > 0 ? "#C8102E" : "#1F3A5F", () => Ac("Sevk")));
                var evrak = Sayi("SELECT COUNT(*) FROM DysEvrak WHERE KullaniciId=@k AND Durum=N'Açık'", ("@k", Oturum.KullaniciId));
                var evrakGec = Sayi("SELECT COUNT(*) FROM DysEvrak WHERE KullaniciId=@k AND Durum=N'Açık' AND SonTarih < CAST(GETDATE() AS date)", ("@k", Oturum.KullaniciId));
                _kartlar.Children.Add(Kart("Açık DYS evrakım", evrak, evrakGec > 0 ? $"{evrakGec} tanesinin son tarihi geçti" : "Yalnızca size ait",
                    evrakGec > 0 ? "#C8102E" : "#1F3A5F", () => Ac("DYS")));
                _kartlar.Children.Add(Kart("Kritik stok", kritik, "Kritik seviyede / altında malzeme", kritik > 0 ? "#C8102E" : "#1B7F3A", () => Ac("Stok")));

                var b = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                var e2 = b.AddMonths(1);
                (string, object)[] p = { ("@b", b), ("@e", e2) };
                _kartlar2.Children.Add(Kart("Gebe izlemi", Sayi("SELECT COUNT(*) FROM GebeIzlem WHERE Tarih>=@b AND Tarih<@e", p), "Bu ay yapılan", "#1F3A5F", null));
                _kartlar2.Children.Add(Kart("Lohusa izlemi", Sayi("SELECT COUNT(*) FROM LohusaIzlem WHERE Tarih>=@b AND Tarih<@e", p), "Bu ay yapılan", "#1F3A5F", null));
                _kartlar2.Children.Add(Kart("Bebek-çocuk-ergen izlemi", Sayi("SELECT COUNT(*) FROM CocukIzlem WHERE Tarih>=@b AND Tarih<@e", p), "Bu ay yapılan", "#1F3A5F", null));
                _kartlar2.Children.Add(Kart("Doğum", Sayi("SELECT COUNT(*) FROM Gebelik WHERE Durum=N'Doğum yaptı' AND SonucTarihi>=@b AND SonucTarihi<@e", p), "Bu ay", "#1F3A5F", null));
                _kartlar2.Children.Add(Kart("Aile planlaması işlemi", Sayi("SELECT COUNT(*) FROM ApKayit WHERE Tarih>=@b AND Tarih<@e", p), "Bu ay", "#1F3A5F", null));
                _kartlar2.Children.Add(Kart("Eğitim katılımcısı", Sayi("SELECT ISNULL(SUM(KatilimciKadin+KatilimciErkek),0) FROM Egitim WHERE Tarih>=@b AND Tarih<@e", p),
                    $"{Sayi("SELECT COUNT(*) FROM Egitim WHERE Tarih>=@b AND Tarih<@e", p)} eğitimde", "#1F3A5F", null));

                var dt = new DataTable();
                foreach (var c in new[] { "KisiId", "GebelikId", "TurHam", "Tür", "Ad Soyad", "Telefon", "Bilgi", "İzlem" }) dt.Columns.Add(c, c.EndsWith("Id") ? typeof(int) : typeof(string));
                dt.Columns.Add("Son Gün", typeof(DateTime));
                dt.Columns.Add("Kalan Gün", typeof(int));
                foreach (var x in takvim.Where(t => t.Durum == TakvimServisi.SuresiIcinde && t.KalanGun <= 7).OrderBy(t => t.KalanGun))
                    dt.Rows.Add(x.KisiId, (object)x.GebelikId ?? DBNull.Value, x.Tur, x.Tur, x.AdSoyad, x.Telefon, x.Bilgi, x.Izlem, x.Bitis, x.KalanGun);
                _bugun.Doldur(dt);
                _bugun.Bilgi.Text = dt.Rows.Count == 0 ? "Son günü bu hafta olan izlem yok 👍" : $"{dt.Rows.Count} izlemin süresi 7 gün içinde doluyor";
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void IzlemAc()
        {
            if (_bugun.Secili is not { } r) return;
            var tur = (string)r["TurHam"];
            bool ok = tur == "Gebe" ? GebeFormlari.GebeIzlem(null, (int)r["GebelikId"])
                    : tur == "Lohusa" ? GebeFormlari.LohusaIzlem(null, (int)r["GebelikId"])
                    : CocukFormlari.Izlem(null, (int)r["KisiId"]);
            if (ok) Yukle();
        }
    }

    // =====================================================================
    // RAPORLAR
    // =====================================================================
    public class RaporPage : UserControl
    {
        readonly ComboBox _yil = new() { Width = 80 };
        readonly ComboBox _ay = new() { Width = 110 };
        readonly ComboBox _tur = new() { Width = 130 };
        readonly TabControl _tab = new();

        public RaporPage()
        {
            var dp = Gorsel.Sayfa("Raporlar", "Aylık, üç aylık veya yıllık faaliyet özeti. Excel raporu; özet, aile planlaması yöntem dağılımı, malzeme hareketi, eğitim, mahalle ve personel " +
                                              "tablolarını (istenirse kişi kişi ayrıntı listeleriyle) imza bloklarıyla birlikte tek dosyada verir.");
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(Gorsel.Etiket("Dönem"));
            foreach (var t in new[] { "Aylık", "Üç aylık", "Yıllık" }) _tur.Items.Add(t);
            _tur.SelectedIndex = 0;
            ust.Children.Add(_tur);
            ust.Children.Add(_yil);
            ust.Children.Add(_ay);
            ust.Children.Add(Gorsel.Buton("Raporu göster", Goster, true));
            ust.Children.Add(Gorsel.Buton("📄 Excel raporu", () => Excel(false)));
            ust.Children.Add(Gorsel.Buton("📄 Excel raporu + ayrıntı listeleri", () => Excel(true)));
            Gorsel.Ust(dp, ust);
            Arayuz.DonemDoldur(_yil, _ay);
            dp.Children.Add(_tab);
            Content = dp;
            _tur.SelectionChanged += (s, e) => { _ay.Visibility = _tur.SelectedIndex == 2 ? Visibility.Collapsed : Visibility.Visible; };
            Loaded += (s, e) => Goster();
        }

        (DateTime Bas, DateTime Bit, string Ad) Donem()
        {
            int yil = (int)_yil.SelectedItem;
            int ay = _ay.SelectedIndex + 1;
            return _tur.SelectedIndex switch
            {
                2 => (new DateTime(yil, 1, 1), new DateTime(yil + 1, 1, 1), $"{yil} yılı"),
                1 => (new DateTime(yil, (ay - 1) / 3 * 3 + 1, 1), new DateTime(yil, (ay - 1) / 3 * 3 + 1, 1).AddMonths(3), $"{yil} {(ay - 1) / 3 + 1}. çeyrek"),
                _ => (new DateTime(yil, ay, 1), new DateTime(yil, ay, 1).AddMonths(1), $"{AyAdlari.Ad(ay)} {yil}")
            };
        }

        static DataGrid Grid(DataTable dt)
        {
            var g = new DataGrid { IsReadOnly = true, AutoGenerateColumns = true };
            Arayuz.GridAyarla(g);
            g.ItemsSource = dt.DefaultView;
            return g;
        }

        void Goster()
        {
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                var (b, e, ad) = Donem();
                _tab.Items.Clear();
                void Ekle(string baslik, DataTable dt) => _tab.Items.Add(new TabItem
                {
                    Header = baslik, Padding = new Thickness(12, 4, 12, 4),
                    Content = new Border { Padding = new Thickness(8), Child = Grid(dt) }
                });
                var ozet = RaporServisi.Ozet(b, e);
                var oz = Grid(ozet);
                oz.LoadingRow += (s, a) =>
                {
                    if (a.Row.Item is DataRowView r && !((string)r["Gösterge"]).StartsWith("  "))
                        a.Row.FontWeight = FontWeights.SemiBold;
                    else a.Row.ClearValue(FontWeightProperty);
                };
                _tab.Items.Add(new TabItem { Header = $"Özet · {ad}", Padding = new Thickness(12, 4, 12, 4), Content = new Border { Padding = new Thickness(8), Child = oz } });
                Ekle("AP yöntem dağılımı", RaporServisi.ApYontem(b, e));
                Ekle("Malzeme", RaporServisi.Malzeme(b, e));
                Ekle("Eğitim", RaporServisi.EgitimKonu(b, e));
                Ekle("Mahalle", RaporServisi.Mahalle(b, e));
                Ekle("Personel", RaporServisi.Personel(b, e));
                _tab.SelectedIndex = 0;
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
            finally { Mouse.OverrideCursor = null; }
        }

        void Excel(bool ayrinti)
        {
            var (b, e, ad) = Donem();
            if (ayrinti && !Arayuz.Onay("Ayrıntı listeleri kişi adları ve kimlik numaralarını içerir (özel nitelikli kişisel veri). " +
                                        "Dosyayı yalnızca yetkili kişilerle paylaşın ve işiniz bitince güvenli şekilde silin.\n\nDevam edilsin mi?")) return;
            Arayuz.ExcelKaydetVeAc($"CEKUS Raporu {ad}.xlsx", y =>
            {
                Mouse.OverrideCursor = Cursors.Wait;
                try { RaporServisi.ExcelPaketi(b, e, ad, y, ayrinti); }
                finally { Mouse.OverrideCursor = null; }
                Log.Yaz("Rapor", $"Excel raporu: {ad}" + (ayrinti ? " (ayrıntılı)" : ""));
            });
        }
    }

    // =====================================================================
    // TANIMLAR VE AYARLAR
    // =====================================================================
    public class TanimlarPage : UserControl
    {
        public TanimlarPage()
        {
            var dp = Gorsel.Sayfa("Tanımlar ve Ayarlar");
            var tab = new TabControl();

            var takvim = new TabloDuzenleyici(
                "Tür: Gebe (gün = son adet tarihinden itibaren), Lohusa / Bebek / Çocuk / Ergen (gün = doğum tarihinden itibaren). " +
                "Takip işaretli olmayanlar (ör. hastanede yapılan izlemler) İzlem Takvimi'nde gösterilmez. Varsayılanlar Sağlık Bakanlığı 2018 rehber ve protokollerinden alınmıştır; " +
                "güncel genelgeye göre düzeltebilirsiniz.",
                "SELECT Id, Tur, Sira, Ad, BaslangicGun, BitisGun, Takip FROM IzlemTakvimi ORDER BY CASE Tur WHEN N'Gebe' THEN 1 WHEN N'Lohusa' THEN 2 ELSE 3 END, Sira",
                new Dictionary<string, object> { ["Takip"] = true, ["Sira"] = 0, ["BaslangicGun"] = 0, ["BitisGun"] = 0 },
                new Dictionary<string, string> { ["Tur"] = "Tür", ["Sira"] = "Sıra", ["Ad"] = "İzlem", ["BaslangicGun"] = "Başlangıç (gün)", ["BitisGun"] = "Bitiş (gün)" },
                "İzlem Takvimi Tanımı");
            takvim.Dogrulama = dt =>
            {
                foreach (DataRow r in dt.Rows)
                {
                    if (r.RowState is DataRowState.Deleted or DataRowState.Unchanged) continue;
                    var t = (r["Tur"] as string ?? "").Trim();
                    if (!new[] { "Gebe", "Lohusa", "Bebek", "Çocuk", "Ergen" }.Contains(t)) return "Tür yalnızca Gebe, Lohusa, Bebek, Çocuk veya Ergen olabilir.";
                    if (string.IsNullOrWhiteSpace(r["Ad"] as string)) return "İzlem adı boş olamaz.";
                    if ((int)r["BitisGun"] < (int)r["BaslangicGun"]) return $"{r["Ad"]}: bitiş günü başlangıçtan küçük olamaz.";
                }
                return null;
            };
            tab.Items.Add(Sekme("İzlem Takvimi", takvim));

            tab.Items.Add(Sekme("AP Yöntemleri", new TabloDuzenleyici(
                "Kontrol günü: yöntem verildikten kaç gün sonra kontrol / yeni malzeme gerektiği (0 = önerme). Kullanılmayan yöntemin 'Aktif' kutusunu kaldırın.",
                "SELECT Id, Ad, KontrolGun, Aktif FROM ApYontem ORDER BY Id",
                new Dictionary<string, object> { ["KontrolGun"] = 0, ["Aktif"] = true },
                new Dictionary<string, string> { ["Ad"] = "Yöntem", ["KontrolGun"] = "Kontrol (gün)" },
                "AP Yöntem Tanımı")));

            tab.Items.Add(Sekme("Malzemeler", new TabloDuzenleyici(
                "Stok takibi yapılan malzemeler. Kritik seviye: stok bu miktara veya altına inince uyarı verilir. Hareketi olan malzemeyi silmek yerine 'Aktif' kutusunu kaldırın.",
                "SELECT Id, Ad, Birim, KritikSeviye, Aktif FROM Malzeme ORDER BY Ad",
                new Dictionary<string, object> { ["Birim"] = "Adet", ["KritikSeviye"] = 0m, ["Aktif"] = true },
                new Dictionary<string, string> { ["Ad"] = "Malzeme", ["KritikSeviye"] = "Kritik Seviye" },
                "Malzeme Tanımı")));

            tab.Items.Add(Sekme("Eğitim Konuları", new TabloDuzenleyici(
                "Eğitim kaydında seçilecek konular (listede olmayan konu elle de yazılabilir).",
                "SELECT Id, Ad FROM EgitimKonu ORDER BY Ad", null,
                new Dictionary<string, string> { ["Ad"] = "Konu" }, "Eğitim Konusu Tanımı")));

            var ayarlar = new TabloDuzenleyici(
                "Rapor başlıkları, imza blokları, kullanıcı sınırı, izlem takvimi ve uyarı eşikleri.",
                "SELECT Anahtar, Deger, Aciklama FROM Ayar ORDER BY Anahtar", null,
                new Dictionary<string, string> { ["Anahtar"] = "Ayar", ["Deger"] = "Değer", ["Aciklama"] = "Açıklama" },
                "Genel Ayarlar", false, new[] { "Anahtar", "Aciklama" });
            ayarlar.Kaydedildi += AyarServisi.Yukle;
            tab.Items.Add(Sekme("Genel Ayarlar", ayarlar));
            tab.Items.Add(Sekme("Kurum Logosu", LogoPaneli()));

            dp.Children.Add(tab);
            Content = dp;
        }

        static TabItem Sekme(string baslik, UIElement e) =>
            new() { Header = baslik, Padding = new Thickness(12, 4, 12, 4), Content = new Border { Padding = new Thickness(10), Child = e } };

        static UIElement LogoPaneli()
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left };
            sp.Children.Add(Gorsel.Aciklama("Program, T.C. Sağlık Bakanlığı logosuyla gelir. Farklı bir logo (PNG veya JPG, en fazla 3 MB) seçerseniz veritabanına kaydedilir " +
                                            "ve tüm bilgisayarlarda giriş ekranında ve üst bantta onun yerine görünür. Kaldırırsanız Bakanlık logosuna dönülür."));
            var img = new Image { Stretch = Stretch.Uniform };
            var kutu = new Border
            {
                Width = 180, Height = 180, BorderBrush = Gorsel.R("#C8CDD5"), BorderThickness = new Thickness(1),
                Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(10), Child = img
            };
            void Goster() => img.Source = LogoServisi.Getir();
            Goster();
            sp.Children.Add(kutu);
            var butonlar = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            butonlar.Children.Add(Gorsel.Buton("Logo seç...", () =>
            {
                var d = new OpenFileDialog { Filter = "Resim (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
                if (d.ShowDialog() != true) return;
                LogoServisi.Kaydet(d.FileName);
                Goster();
                Arayuz.Bilgi("Logo kaydedildi. Üst bantta bir sonraki açılışta görünür.");
            }, true));
            butonlar.Children.Add(Gorsel.Buton("Logoyu kaldır", () =>
            {
                if (!Arayuz.Onay("Yüklenen logo kaldırılıp Bakanlık logosuna dönülsün mü?")) return;
                LogoServisi.Sil();
                Goster();
            }));
            sp.Children.Add(butonlar);
            return sp;
        }
    }
}

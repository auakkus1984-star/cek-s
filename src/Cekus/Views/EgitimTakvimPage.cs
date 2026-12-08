using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Cekus.Data;
using Cekus.Services;

namespace Cekus.Views
{
    // =====================================================================
    // EĞİTİM FAALİYETLERİ
    // =====================================================================
    public class EgitimPage : UserControl
    {
        static readonly string[] HedefGruplar =
            { "Gebeler", "Anneler / lohusalar", "15-49 yaş kadınlar", "Evlenecek çiftler", "Ergenler", "Okul öğrencileri", "Veliler", "Toplum (genel)", "Sağlık personeli" };

        readonly ComboBox _yil = new() { Width = 80 };
        readonly ComboBox _ay = new() { Width = 110 };
        readonly CheckBox _tumYil = new() { Content = "Bütün yıl", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly Liste _liste = new(null, new[] { "Id" });

        public EgitimPage()
        {
            var dp = Gorsel.Sayfa("Eğitim Faaliyetleri", "Birimin yaptığı grup eğitimleri (gebe okulu, emzirme, aile planlaması, ergen sağlığı, okul eğitimleri...) ve katılımcı sayıları.");
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(Gorsel.Etiket("Dönem"));
            ust.Children.Add(_yil);
            ust.Children.Add(_ay);
            ust.Children.Add(_tumYil);
            Gorsel.Ust(dp, ust);
            Arayuz.DonemDoldur(_yil, _ay);
            _yil.SelectedItem = DateTime.Today.Year;
            _ay.SelectedIndex = DateTime.Today.Month - 1;

            var b = _liste.Butonlar.Children;
            b.Add(Gorsel.Buton("+ Yeni eğitim", () => { if (Form(null)) Listele(); }, true));
            b.Add(Gorsel.Buton("Düzenle", () => { if (_liste.SeciliYadaUyar() is { } r && Form((int)r["Id"])) Listele(); }));
            b.Add(Gorsel.Buton("Sil", Sil));
            b.Add(Gorsel.Buton("Excel'e aktar", () =>
            {
                var dt = ((DataView)_liste.Grid.ItemsSource).ToTable();
                dt.Columns.Remove("Id");
                Arayuz.ExcelKaydetVeAc($"Egitimler {Donem()}.xlsx", y => ExcelRapor.TabloAktar(dt, "Eğitimler", $"EĞİTİM FAALİYETLERİ · {Donem()}", y, "Kadın", "Erkek", "Toplam"));
            }));
            _liste.Grid.MouseDoubleClick += (s, e) => { if (_liste.Secili is { } r && Form((int)r["Id"])) Listele(); };
            dp.Children.Add(_liste);
            Content = dp;

            _yil.SelectionChanged += (s, e) => Listele();
            _ay.SelectionChanged += (s, e) => Listele();
            _tumYil.Checked += (s, e) => Listele();
            _tumYil.Unchecked += (s, e) => Listele();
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
                var dt = Db.Tablo(@"SELECT Id, Tarih, Konu, HedefGrup AS [Hedef Grup], Yer, KatilimciKadin AS [Kadın], KatilimciErkek AS [Erkek],
                        KatilimciKadin + KatilimciErkek AS [Toplam], SureDakika AS [Süre dk], Egitimci AS [Eğitimci], Notlar
                    FROM Egitim WHERE Tarih >= @b AND Tarih < @e ORDER BY Tarih DESC", ("@b", bas), ("@e", bit));
                _liste.Doldur(dt);
                var top = dt.Rows.Cast<DataRow>().Sum(r => (int)r["Toplam"]);
                _liste.Bilgi.Text = $"{dt.Rows.Count} eğitim · {top} katılımcı";
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        static bool Form(int? id)
        {
            DataRow r = id == null ? null : Db.Tablo("SELECT * FROM Egitim WHERE Id=@i", ("@i", id)).Rows.Cast<DataRow>().FirstOrDefault();
            object D(string a, object y = null) => r != null ? r[a] : y;
            var konular = Db.Tablo("SELECT Ad FROM EgitimKonu ORDER BY Ad").Rows.Cast<DataRow>().Select(x => (string)x[0]);
            var alanlar = new List<Alan>
            {
                new("Tarih", "Tarih", AlanTuru.Tarih, D("Tarih", DateTime.Today)) { Zorunlu = true },
                new("Konu", "Konu", AlanTuru.SecimYazilabilir, D("Konu")) { Secenekler = konular, Zorunlu = true },
                new("HedefGrup", "Hedef grup", AlanTuru.SecimYazilabilir, D("HedefGrup")) { Secenekler = HedefGruplar },
                new("Yer", "Yer", AlanTuru.SecimYazilabilir, D("Yer"))
                { Secenekler = Db.Tablo("SELECT DISTINCT Yer FROM Egitim WHERE Yer IS NOT NULL ORDER BY Yer").Rows.Cast<DataRow>().Select(x => (string)x[0]) },
                new("KatilimciKadin", "Katılımcı (kadın)", AlanTuru.Tamsayi, D("KatilimciKadin", 0)) { Zorunlu = true },
                new("KatilimciErkek", "Katılımcı (erkek)", AlanTuru.Tamsayi, D("KatilimciErkek", 0)) { Zorunlu = true },
                new("SureDakika", "Süre (dakika)", AlanTuru.Tamsayi, D("SureDakika")),
                new("Egitimci", "Eğitimi veren", AlanTuru.SecimYazilabilir, D("Egitimci", Oturum.AdSoyad)) { Secenekler = GebeFormlari.Kullanicilar() },
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            var f = new FormPenceresi(id == null ? "Yeni Eğitim Faaliyeti" : "Eğitim Faaliyeti", alanlar);
            f.Dogrulama = d =>
            {
                if ((DateTime)d["Tarih"] > DateTime.Today) return "Tarih bugünden ileri olamaz.";
                if ((int)d["KatilimciKadin"] < 0 || (int)d["KatilimciErkek"] < 0) return "Katılımcı sayısı eksi olamaz.";
                if ((int)d["KatilimciKadin"] + (int)d["KatilimciErkek"] == 0) return "En az bir katılımcı girin.";
                return null;
            };
            var v = f.Goster();
            if (v == null) return false;
            if (id == null) v["KayitEden"] = Oturum.KullaniciAdi;
            Db.Kaydet("Egitim", id, v);
            Log.Yaz(id == null ? "Eğitim Ekle" : "Eğitim Güncelle", $"{(DateTime)v["Tarih"]:dd.MM.yyyy} · {v["Konu"]}");
            return true;
        }

        void Sil()
        {
            if (_liste.SeciliYadaUyar() is not { } r) return;
            if (!Arayuz.Onay($"{(DateTime)r["Tarih"]:dd.MM.yyyy} · {r["Konu"]} eğitimi silinsin mi?")) return;
            Db.Calistir("DELETE FROM Egitim WHERE Id=@i", ("@i", r["Id"]));
            Log.Yaz("Eğitim Sil", $"{(DateTime)r["Tarih"]:dd.MM.yyyy} · {r["Konu"]}");
            Listele();
        }
    }

    // =====================================================================
    // İZLEM TAKVİMİ (yapılacak / yaklaşan / kaçırılan)
    // =====================================================================
    public class TakvimPage : UserControl
    {
        readonly ComboBox _tur = new() { Width = 150 };
        readonly ComboBox _durum = new() { Width = 190 };
        readonly TextBox _ara = new() { Width = 200, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly Liste _liste = new(null, new[] { "KisiId", "GebelikId", "IzlemSira", "TurHam" });
        List<TakvimSatiri> _tum = new();

        public TakvimPage(string durum = null)
        {
            var dp = Gorsel.Sayfa("İzlem Takvimi",
                "Gebe (SAT'a göre), lohusa (doğum tarihine göre) ve bebek-çocuk-ergen (doğum tarihine göre) izlemlerinden henüz yapılmamış olanlar. " +
                "Süre aralıkları Tanımlar → İzlem Takvimi'nden değiştirilebilir. Satıra çift tıklayınca o izlemin kayıt formu açılır; kaydedince listeden düşer.");
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(Gorsel.Etiket("Tür"));
            foreach (var t in new[] { "Tümü", "Gebe", "Lohusa", "Bebek", "Çocuk", "Ergen" }) _tur.Items.Add(t);
            _tur.SelectedIndex = 0;
            ust.Children.Add(_tur);
            ust.Children.Add(Gorsel.Etiket("Durum"));
            foreach (var t in new[] { "Yapılması gerekenler", TakvimServisi.SuresiIcinde, TakvimServisi.Yaklasan, TakvimServisi.Kacirildi, TakvimServisi.DogumBilgisiYok, "Tümü" }) _durum.Items.Add(t);
            _durum.SelectedItem = durum ?? "Yapılması gerekenler";
            ust.Children.Add(_durum);
            ust.Children.Add(Gorsel.Etiket("Ara:"));
            ust.Children.Add(_ara);
            Gorsel.Ust(dp, ust);

            _liste.Butonlar.Children.Add(Gorsel.Buton("🩺 İzlemi kaydet", IzlemAc, true));
            _liste.Butonlar.Children.Add(Gorsel.Buton("Yenile", Hesapla));
            _liste.Butonlar.Children.Add(Gorsel.Buton("Excel'e aktar (arama listesi)", () =>
            {
                var dt = ((DataView)_liste.Grid.ItemsSource).ToTable();
                foreach (var c in new[] { "KisiId", "GebelikId", "IzlemSira", "TurHam" }) dt.Columns.Remove(c);
                Arayuz.ExcelKaydetVeAc($"Izlem Takvimi {DateTime.Today:yyyy-MM-dd}.xlsx",
                    y => ExcelRapor.TabloAktar(dt, "İzlem Takvimi", $"İZLEM TAKVİMİ · {_durum.SelectedItem} · {DateTime.Today:dd.MM.yyyy}", y));
            }));
            _liste.Grid.MouseDoubleClick += (s, e) => { if (_liste.Secili != null) IzlemAc(); };
            _liste.Grid.LoadingRow += (s, e) =>
            {
                if (e.Row.Item is DataRowView r)
                {
                    var d = r["Durum"] as string;
                    e.Row.Background = d == TakvimServisi.Kacirildi || d == TakvimServisi.DogumBilgisiYok ? Gorsel.R("#FDE7E9")
                        : d == TakvimServisi.SuresiIcinde ? Gorsel.R("#FFF4D6") : Gorsel.R("#EAF3FB");
                }
            };
            dp.Children.Add(_liste);
            Content = dp;

            _tur.SelectionChanged += (s, e) => Filtrele();
            _durum.SelectionChanged += (s, e) => Filtrele();
            _ara.TextChanged += (s, e) => Filtrele();
            Loaded += (s, e) => Hesapla();
        }

        void Hesapla()
        {
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                _tum = TakvimServisi.Hesapla();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
            finally { Mouse.OverrideCursor = null; }
            Filtrele();
        }

        void Filtrele()
        {
            var tur = _tur.SelectedItem as string;
            var durum = _durum.SelectedItem as string;
            var a = (_ara.Text ?? "").Trim();
            var q = _tum.AsEnumerable();
            if (tur != null && tur != "Tümü") q = q.Where(x => x.Tur == tur);
            if (durum == "Yapılması gerekenler") q = q.Where(x => x.Durum == TakvimServisi.SuresiIcinde || x.Durum == TakvimServisi.DogumBilgisiYok);
            else if (durum != null && durum != "Tümü") q = q.Where(x => x.Durum == durum);
            if (a != "") q = q.Where(x => (x.AdSoyad ?? "").Contains(a, StringComparison.CurrentCultureIgnoreCase) || (x.TcKimlikNo ?? "").StartsWith(a)
                                         || (x.Mahalle ?? "").Contains(a, StringComparison.CurrentCultureIgnoreCase));

            var dt = new DataTable();
            dt.Columns.Add("KisiId", typeof(int));
            dt.Columns.Add("GebelikId", typeof(int));
            dt.Columns.Add("IzlemSira", typeof(int));
            dt.Columns.Add("TurHam", typeof(string));
            dt.Columns.Add("Durum", typeof(string));
            dt.Columns.Add("Tür", typeof(string));
            dt.Columns.Add("Ad Soyad", typeof(string));
            dt.Columns.Add("TC Kimlik No", typeof(string));
            dt.Columns.Add("Telefon", typeof(string));
            dt.Columns.Add("Mahalle", typeof(string));
            dt.Columns.Add("Bilgi", typeof(string));
            dt.Columns.Add("İzlem", typeof(string));
            dt.Columns.Add("Başlangıç", typeof(DateTime));
            dt.Columns.Add("Son Gün", typeof(DateTime));
            dt.Columns.Add("Kalan Gün", typeof(int));
            foreach (var x in q)
                dt.Rows.Add(x.KisiId, (object)x.GebelikId ?? DBNull.Value, x.IzlemSira, x.Tur, x.Durum, x.Tur, x.AdSoyad, x.TcKimlikNo, x.Telefon, x.Mahalle,
                    x.Bilgi, x.Izlem, x.Baslangic, x.Bitis, x.KalanGun);
            _liste.Doldur(dt);
            _liste.Bilgi.Text = $"{dt.Rows.Count} izlem · sarı: süresi içinde, mavi: yaklaşan, kırmızı: kaçırıldı / doğum bilgisi bekleniyor · " +
                                $"tümü: {_tum.Count(x => x.Durum == TakvimServisi.SuresiIcinde)} süresi içinde, {_tum.Count(x => x.Durum == TakvimServisi.Yaklasan)} yaklaşan, {_tum.Count(x => x.Durum == TakvimServisi.Kacirildi)} kaçırılan";
        }

        void IzlemAc()
        {
            if (_liste.SeciliYadaUyar("bir satır") is not { } r) return;
            var tur = (string)r["TurHam"];
            bool ok;
            if (tur == "Gebe")
                ok = (string)r["Durum"] == TakvimServisi.DogumBilgisiYok ? GebeFormlari.Sonuc((int)r["GebelikId"]) : GebeFormlari.GebeIzlem(null, (int)r["GebelikId"]);
            else if (tur == "Lohusa") ok = GebeFormlari.LohusaIzlem(null, (int)r["GebelikId"]);
            else ok = CocukFormlari.Izlem(null, (int)r["KisiId"]);
            if (ok) Hesapla();
        }
    }
}

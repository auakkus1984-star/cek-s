using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cekus.Data;
using Cekus.Services;

namespace Cekus.Views
{
    static class Gorsel
    {
        public static readonly CultureInfo Tr = new("tr-TR");
        public static Style Stil(string ad) => (Style)Application.Current.FindResource(ad);
        public static SolidColorBrush R(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }
        public static TextBlock Etiket(string s) => new() { Text = s, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };

        public static Button Buton(string yazi, Action is_, bool ana = false)
        {
            var b = new Button { Content = yazi };
            if (ana) b.Style = Stil("AnaButon");
            b.Click += (s, e) =>
            {
                try { is_(); }
                catch (Exception ex) { Mouse.OverrideCursor = null; Arayuz.Hata(ex); }
            };
            return b;
        }

        public static TextBlock Aciklama(string s) => new()
        {
            Text = s, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8)
        };

        /// <summary>Sayfa iskeleti: başlık + (isteğe bağlı) açıklama + içerik.</summary>
        public static DockPanel Sayfa(string baslik, string aciklama = null)
        {
            var dp = new DockPanel();
            var b = new TextBlock { Text = baslik, Style = Stil("SayfaBaslik") };
            DockPanel.SetDock(b, Dock.Top);
            dp.Children.Add(b);
            if (!string.IsNullOrEmpty(aciklama))
            {
                var a = Aciklama(aciklama);
                DockPanel.SetDock(a, Dock.Top);
                dp.Children.Add(a);
            }
            return dp;
        }

        public static void Ust(DockPanel dp, UIElement e)
        {
            DockPanel.SetDock(e, Dock.Top);
            dp.Children.Add(e);
        }

        public static string Temiz(string s) =>
            new string((s ?? "").Where(c => c != '\'' && c != '[' && c != ']' && c != '*' && c != '%').ToArray()).Trim();
    }

    public enum AlanTuru { Baslik, Metin, CokSatir, Tarih, Tamsayi, Ondalik, Secim, SecimYazilabilir, Onay }

    /// <summary>Form alanı tanımı.</summary>
    public class Alan
    {
        public string Ad { get; set; }
        public string Etiket { get; set; }
        public AlanTuru Tur { get; set; } = AlanTuru.Metin;
        public object Deger { get; set; }
        public IEnumerable<string> Secenekler { get; set; }
        public bool Zorunlu { get; set; }
        public bool Genis { get; set; }
        public int AzamiUzunluk { get; set; }
        public string Ipucu { get; set; }

        public Alan(string ad, string etiket, AlanTuru tur = AlanTuru.Metin, object deger = null)
        {
            Ad = ad; Etiket = etiket; Tur = tur; Deger = deger is DBNull ? null : deger;
        }
    }

    /// <summary>
    /// Alan listesinden kendiliğinden oluşan kayıt penceresi. Değerler: Metin → string (boşsa null), Tarih → DateTime?,
    /// Tamsayı → int?, Ondalık → decimal?, Onay → bool, Seçim → string.
    /// </summary>
    public class FormPenceresi : Window
    {
        readonly List<Alan> _alanlar;
        readonly Dictionary<string, FrameworkElement> _kontroller = new();
        readonly TextBlock _durum = new() { Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        public Dictionary<string, object> Degerler { get; private set; }

        /// <summary>Kaydet'e basıldığında çalışır; hata metni döndürürse pencere kapanmaz. Uyarı için Arayuz.Onay kullanılabilir.</summary>
        public Func<Dictionary<string, object>, string> Dogrulama { get; set; }

        /// <summary>Bir alan değiştiğinde (ör. tarih) diğer alanları güncellemek için.</summary>
        public event Action<string, FormPenceresi> AlanDegisti;

        public FormPenceresi(string baslik, IEnumerable<Alan> alanlar, string altBilgi = null)
        {
            _alanlar = alanlar.ToList();
            Title = baslik;
            Width = 640;
            SizeToContent = SizeToContent.Height;
            MaxHeight = SystemParameters.WorkArea.Height - 40;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Owner = AktifPencere();
            if (Owner == null) WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var dis = new DockPanel();
            var ust = new Border { Background = Gorsel.R("#1F3A5F"), Padding = new Thickness(18, 10, 18, 10) };
            ust.Child = new TextBlock { Text = baslik, Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeights.Bold };
            DockPanel.SetDock(ust, Dock.Top);
            dis.Children.Add(ust);

            var alt = new StackPanel { Margin = new Thickness(18, 0, 18, 14) };
            alt.Children.Add(_durum);
            var butonlar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            var vazgec = new Button { Content = "Vazgeç", IsCancel = true };
            var kaydet = new Button { Content = "Kaydet", IsDefault = true, Style = Gorsel.Stil("AnaButon"), Margin = new Thickness(0) };
            kaydet.Click += (s, e) => Kaydet();
            butonlar.Children.Add(vazgec);
            butonlar.Children.Add(kaydet);
            alt.Children.Add(butonlar);
            DockPanel.SetDock(alt, Dock.Bottom);
            dis.Children.Add(alt);

            var wp = new WrapPanel { Margin = new Thickness(18, 12, 6, 0) };
            if (!string.IsNullOrEmpty(altBilgi))
                wp.Children.Add(new TextBlock { Text = altBilgi, Width = 590, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8) });
            foreach (var a in _alanlar) wp.Children.Add(Olustur(a));
            dis.Children.Add(new ScrollViewer { Content = wp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = dis;

            Loaded += (s, e) =>
            {
                var ilk = _kontroller.Values.FirstOrDefault(k => k.IsEnabled);
                ilk?.Focus();
            };
        }

        /// <summary>Açık modal pencere varsa onu, yoksa ana pencereyi döndürür (iç içe pencerelerin doğru sırada açılması için).</summary>
        public static Window AktifPencere()
        {
            var aktif = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsLoaded);
            if (aktif != null) return aktif;
            var ana = Application.Current.MainWindow;
            return ana != null && ana.IsLoaded ? ana : null;
        }

        FrameworkElement Olustur(Alan a)
        {
            if (a.Tur == AlanTuru.Baslik)
                return new TextBlock
                {
                    Text = a.Etiket, Width = 590, FontWeight = FontWeights.Bold, Foreground = Gorsel.R("#1F3A5F"),
                    Margin = new Thickness(0, 6, 0, 6), FontSize = 13
                };

            var sp = new StackPanel { Width = a.Genis || a.Tur == AlanTuru.CokSatir ? 590 : 285, Margin = new Thickness(0, 0, 20, 10) };
            if (a.Tur != AlanTuru.Onay)
                sp.Children.Add(new TextBlock { Text = a.Etiket + (a.Zorunlu ? " *" : ""), Margin = new Thickness(0, 0, 0, 2) });

            FrameworkElement k;
            switch (a.Tur)
            {
                case AlanTuru.Tarih:
                    var dp = new DatePicker { SelectedDate = a.Deger as DateTime?, Margin = new Thickness(0) };
                    dp.SelectedDateChanged += (s, e) => AlanDegisti?.Invoke(a.Ad, this);
                    k = dp;
                    break;
                case AlanTuru.Onay:
                    var cb = new CheckBox { Content = a.Etiket, IsChecked = a.Deger is bool b && b, Margin = new Thickness(0, 18, 0, 0) };
                    cb.Checked += (s, e) => AlanDegisti?.Invoke(a.Ad, this);
                    cb.Unchecked += (s, e) => AlanDegisti?.Invoke(a.Ad, this);
                    k = cb;
                    break;
                case AlanTuru.Secim:
                case AlanTuru.SecimYazilabilir:
                    var co = new ComboBox { IsEditable = a.Tur == AlanTuru.SecimYazilabilir, Margin = new Thickness(0), MinHeight = 26 };
                    if (a.Secenekler != null) foreach (var x in a.Secenekler) co.Items.Add(x);
                    var dg = a.Deger?.ToString();
                    if (dg != null && !co.Items.Contains(dg) && dg != "") co.Items.Add(dg);
                    if (co.IsEditable) co.Text = dg ?? ""; else co.SelectedItem = dg;
                    co.SelectionChanged += (s, e) => AlanDegisti?.Invoke(a.Ad, this);
                    k = co;
                    break;
                case AlanTuru.CokSatir:
                    k = new TextBox
                    {
                        Text = a.Deger?.ToString() ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 54,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(3),
                        MaxLength = a.AzamiUzunluk > 0 ? a.AzamiUzunluk : 1000
                    };
                    break;
                default:
                    string metin = a.Deger switch
                    {
                        null => "",
                        decimal d => d.ToString("0.###", Gorsel.Tr),
                        _ => a.Deger.ToString()
                    };
                    var tb = new TextBox { Text = metin, Padding = new Thickness(3), MaxLength = a.AzamiUzunluk > 0 ? a.AzamiUzunluk : 300 };
                    tb.LostFocus += (s, e) => AlanDegisti?.Invoke(a.Ad, this);
                    k = tb;
                    break;
            }
            if (!string.IsNullOrEmpty(a.Ipucu)) k.ToolTip = a.Ipucu;
            _kontroller[a.Ad] = k;
            sp.Children.Add(k);
            if (!string.IsNullOrEmpty(a.Ipucu) && a.Tur != AlanTuru.Onay)
                sp.Children.Add(new TextBlock { Text = a.Ipucu, FontSize = 11, Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap });
            return sp;
        }

        /// <summary>Bir alanın o anki değerini okur (dönüştürme hatasında null).</summary>
        public object Oku(string ad)
        {
            var a = _alanlar.First(x => x.Ad == ad);
            try { return Donustur(a, out _); } catch { return null; }
        }

        /// <summary>Bir alanın değerini koddan değiştirir.</summary>
        public void Yaz(string ad, object deger)
        {
            if (!_kontroller.TryGetValue(ad, out var k)) return;
            switch (k)
            {
                case DatePicker dp: dp.SelectedDate = deger as DateTime?; break;
                case CheckBox cb: cb.IsChecked = deger is bool b && b; break;
                case ComboBox co:
                    var s = deger?.ToString() ?? "";
                    if (co.IsEditable) co.Text = s;
                    else { if (s != "" && !co.Items.Contains(s)) co.Items.Add(s); co.SelectedItem = s; }
                    break;
                case TextBox tb: tb.Text = deger is decimal d ? d.ToString("0.###", Gorsel.Tr) : deger?.ToString() ?? ""; break;
            }
        }

        object Donustur(Alan a, out string hata)
        {
            hata = null;
            var k = _kontroller[a.Ad];
            switch (a.Tur)
            {
                case AlanTuru.Tarih:
                    var dp = (DatePicker)k;
                    if (dp.SelectedDate == null && !string.IsNullOrWhiteSpace(dp.Text))
                    {
                        if (DateTime.TryParse(dp.Text, Gorsel.Tr, DateTimeStyles.None, out var t)) return t.Date;
                        hata = $"{a.Etiket}: tarih anlaşılamadı (gg.aa.yyyy yazın).";
                        return null;
                    }
                    return dp.SelectedDate?.Date;
                case AlanTuru.Onay:
                    return ((CheckBox)k).IsChecked == true;
                case AlanTuru.Secim:
                case AlanTuru.SecimYazilabilir:
                    var co = (ComboBox)k;
                    var s = (co.IsEditable ? co.Text : co.SelectedItem as string)?.Trim();
                    return string.IsNullOrEmpty(s) ? null : s;
                case AlanTuru.Tamsayi:
                    var ti = ((TextBox)k).Text.Trim();
                    if (ti == "") return null;
                    if (int.TryParse(ti, out var i)) return i;
                    hata = $"{a.Etiket}: tam sayı olmalı.";
                    return null;
                case AlanTuru.Ondalik:
                    var td = ((TextBox)k).Text.Trim();
                    if (td == "") return null;
                    var dd = Hesap.Sayi(td);
                    if (dd != null) return dd;
                    hata = $"{a.Etiket}: sayı olmalı (ör. 3,250).";
                    return null;
                default:
                    var m = ((TextBox)k).Text.Trim();
                    return m == "" ? null : m;
            }
        }

        void Kaydet()
        {
            _durum.Text = "";
            var sonuc = new Dictionary<string, object>();
            foreach (var a in _alanlar)
            {
                if (a.Tur == AlanTuru.Baslik) continue;
                var v = Donustur(a, out var hata);
                if (hata != null) { _durum.Text = hata; _kontroller[a.Ad].Focus(); return; }
                if (a.Zorunlu && v == null) { _durum.Text = $"{a.Etiket} boş bırakılamaz."; _kontroller[a.Ad].Focus(); return; }
                sonuc[a.Ad] = v;
            }
            try
            {
                var h = Dogrulama?.Invoke(sonuc);
                if (!string.IsNullOrEmpty(h)) { _durum.Text = h; return; }
            }
            catch (Exception ex) { _durum.Text = ex.Message; return; }
            Degerler = sonuc;
            DialogResult = true;
        }

        /// <summary>Kısayol: pencereyi açar, kaydedilirse değerleri döndürür.</summary>
        public Dictionary<string, object> Goster() => ShowDialog() == true ? Degerler : null;
    }

    /// <summary>Danışan arama ve seçme penceresi. "Yeni danışan" ile kayıt da açılabilir.</summary>
    public class KisiSecWindow : Window
    {
        readonly TextBox _ara = new() { Padding = new Thickness(4), MinWidth = 300 };
        readonly DataGrid _dg = new() { IsReadOnly = true, AutoGenerateColumns = true, SelectionMode = DataGridSelectionMode.Single, Height = 330 };
        readonly string _filtre;
        public int? SeciliId { get; private set; }

        /// <param name="filtre">Ek SQL koşulu (ör. "k.Cinsiyet = N'Kadın'"); kodun kendisinden gelir.</param>
        public KisiSecWindow(string baslik, string filtre = null, string varsayilanCinsiyet = null)
        {
            _filtre = filtre;
            Title = baslik;
            Width = 820;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            Owner = FormPenceresi.AktifPencere();
            WindowStartupLocation = Owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;

            var sp = new StackPanel { Margin = new Thickness(16) };
            sp.Children.Add(Gorsel.Aciklama("Ad, soyad, T.C. kimlik no veya telefonla arayın. Listede yoksa 'Yeni danışan' ile kaydedin."));
            var ust = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var yeni = Gorsel.Buton("+ Yeni danışan", () =>
            {
                var id = KisiFormu.Ac(null, varsayilanCinsiyet);
                if (id != null) { SeciliId = id; DialogResult = true; }
            });
            DockPanel.SetDock(yeni, Dock.Right);
            ust.Children.Add(yeni);
            ust.Children.Add(_ara);
            sp.Children.Add(ust);
            sp.Children.Add(_dg);
            var alt = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            alt.Children.Add(new Button { Content = "Vazgeç", IsCancel = true });
            var sec = Gorsel.Buton("Seç", Sec, true);
            sec.IsDefault = true;
            sec.Margin = new Thickness(0);
            alt.Children.Add(sec);
            sp.Children.Add(alt);
            Content = sp;

            Arayuz.GridAyarla(_dg, null, null, new[] { "Id" });
            _dg.MouseDoubleClick += (s, e) => { if (_dg.SelectedItem != null) Sec(); };
            _ara.TextChanged += (s, e) => Listele();
            Loaded += (s, e) => { Listele(); _ara.Focus(); };
        }

        void Listele()
        {
            var a = Gorsel.Temiz(_ara.Text);
            var dt = Db.Tablo($@"SELECT TOP 200 k.Id, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                    k.DogumTarihi AS [Doğum Tarihi], k.Cinsiyet, k.Telefon, k.Mahalle
                FROM Kisi k
                WHERE k.Aktif = 1 {(_filtre == null ? "" : "AND " + _filtre)}
                  AND (@a = N'' OR k.Ad + N' ' + k.Soyad LIKE N'%' + @a + N'%' OR k.TcKimlikNo LIKE @a + N'%' OR k.Telefon LIKE N'%' + @a + N'%')
                ORDER BY k.Ad, k.Soyad", ("@a", a));
            _dg.ItemsSource = dt.DefaultView;
            if (dt.Rows.Count == 1) _dg.SelectedIndex = 0;
        }

        void Sec()
        {
            if (_dg.SelectedItem is not DataRowView r) { Arayuz.Bilgi("Listeden bir kişi seçin."); return; }
            SeciliId = (int)r["Id"];
            DialogResult = true;
        }

        public static int? Ac(string baslik, string filtre = null, string varsayilanCinsiyet = null)
        {
            var w = new KisiSecWindow(baslik, filtre, varsayilanCinsiyet);
            return w.ShowDialog() == true ? w.SeciliId : null;
        }
    }

    /// <summary>Bir DataGrid + üstünde işlem butonları; alt listeler (izlemler vb.) için.</summary>
    public class Liste : DockPanel
    {
        public DataGrid Grid { get; } = new() { IsReadOnly = true, AutoGenerateColumns = true, SelectionMode = DataGridSelectionMode.Single };
        public WrapPanel Butonlar { get; } = new() { Margin = new Thickness(0, 0, 0, 8) };
        public TextBlock Bilgi { get; } = new() { Foreground = Brushes.DimGray, Margin = new Thickness(0, 6, 0, 0) };

        public Liste(Dictionary<string, string> basliklar = null, ICollection<string> gizli = null)
        {
            SetDock(Butonlar, Dock.Top);
            Children.Add(Butonlar);
            SetDock(Bilgi, Dock.Bottom);
            Children.Add(Bilgi);
            Arayuz.GridAyarla(Grid, basliklar, null, gizli);
            Children.Add(Grid);
        }

        public DataRowView Secili => Grid.SelectedItem as DataRowView;

        public DataRowView SeciliYadaUyar(string ne = "bir kayıt")
        {
            if (Grid.SelectedItem is DataRowView r) return r;
            Arayuz.Bilgi($"Önce listeden {ne} seçin.");
            return null;
        }

        public void Doldur(DataTable dt)
        {
            int? onceki = Secili != null && Secili.Row.Table.Columns.Contains("Id") && Secili["Id"] is int i ? i : null;
            Grid.ItemsSource = null;
            Grid.Columns.Clear();
            Grid.ItemsSource = dt.DefaultView;
            Bilgi.Text = $"{dt.Rows.Count} kayıt";
            if (onceki != null && dt.Columns.Contains("Id"))
                foreach (DataRowView r in dt.DefaultView)
                    if (r["Id"] is int x && x == onceki) { Grid.SelectedItem = r; Grid.ScrollIntoView(r); break; }
        }
    }
}

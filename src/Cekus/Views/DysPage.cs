using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Cekus.Data;
using Cekus.Services;

namespace Cekus.Views
{
    /// <summary>
    /// Bakanlık DYS (Doküman Yönetim Sistemi) kısayolu ve kişisel evrak takibi.
    /// Her kullanıcı yalnızca kendi DYS kullanıcı adını ve kendi evrak listesini görür.
    /// DYS şifresi programda SAKLANMAZ: giriş Bakanlık sayfasında, kullanıcının kendi şifresi veya e-imzasıyla yapılır.
    /// </summary>
    public class DysPage : UserControl
    {
        public static readonly string[] Turler = { "Gelen evrak", "Giden evrak", "Paraf bekleyen", "İmza bekleyen", "Cevap yazılacak", "Bilgi" };
        public const string Acik = "Açık";
        static readonly string[] Durumlar = { Acik, "Tamamlandı" };

        readonly TextBlock _hesap = new() { FontSize = 14, TextWrapping = TextWrapping.Wrap };
        readonly ComboBox _filtre = new() { Width = 180 };
        readonly Liste _liste = new(null, new[] { "Id" });

        public DysPage()
        {
            var dp = Gorsel.Sayfa("DYS — Doküman Yönetim Sistemi",
                "Bakanlık DYS'sine kendi hesabınızla buradan geçersiniz. Her kullanıcı yalnızca kendi kullanıcı adını ve kendi evrak listesini görür. " +
                "Güvenlik için DYS şifreniz bu programda saklanmaz; şifrenizi DYS sayfasında kendiniz girin (ya da e-imzanızla girin).");

            var kart = new Border
            {
                Background = Gorsel.R("#EEF3F9"), BorderBrush = Gorsel.R("#C8D6E8"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 12)
            };
            var ks = new StackPanel();
            ks.Children.Add(new TextBlock { Text = $"DYS hesabım — {Oturum.AdSoyad}", FontWeight = FontWeights.Bold, Foreground = Gorsel.R("#1F3A5F"), Margin = new Thickness(0, 0, 0, 6) });
            ks.Children.Add(_hesap);
            var kb = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            kb.Children.Add(Gorsel.Buton("🌐 DYS'yi aç", DysAc, true));
            kb.Children.Add(Gorsel.Buton("Kullanıcı adımı kopyala", () =>
            {
                var k = KullaniciAdi();
                if (string.IsNullOrEmpty(k)) { Arayuz.Bilgi("Önce DYS kullanıcı adınızı kaydedin."); return; }
                Clipboard.SetText(k);
                Arayuz.Bilgi("DYS kullanıcı adınız panoya kopyalandı; DYS giriş sayfasında Ctrl+V ile yapıştırabilirsiniz.");
            }));
            kb.Children.Add(Gorsel.Buton("DYS kullanıcı adımı kaydet / değiştir", KullaniciAdiDegistir));
            ks.Children.Add(kb);
            kart.Child = ks;
            Gorsel.Ust(dp, kart);

            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            ust.Children.Add(new TextBlock { Text = "Evrak takibim", FontWeight = FontWeights.Bold, Foreground = Gorsel.R("#1F3A5F"), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) });
            foreach (var f in new[] { "Açık evraklarım", "Tümü" }) _filtre.Items.Add(f);
            _filtre.SelectedIndex = 0;
            ust.Children.Add(_filtre);
            Gorsel.Ust(dp, ust);

            var b = _liste.Butonlar.Children;
            b.Add(Gorsel.Buton("+ Evrak ekle", () => { if (EvrakFormu(null)) Listele(); }, true));
            b.Add(Gorsel.Buton("Tamamlandı", Tamamla));
            b.Add(Gorsel.Buton("Düzenle", () => { if (_liste.SeciliYadaUyar("bir evrak") is { } r && EvrakFormu((int)r["Id"])) Listele(); }));
            b.Add(Gorsel.Buton("Sil", Sil));
            _liste.Grid.MouseDoubleClick += (s, e) => { if (_liste.Secili is { } r && EvrakFormu((int)r["Id"])) Listele(); };
            _liste.Grid.LoadingRow += (s, e) =>
            {
                if (e.Row.Item is DataRowView r && r["Durum"] as string == Acik && r["Son Tarih"] is DateTime st && st < DateTime.Today)
                    e.Row.Background = Gorsel.R("#FDE7E9");
                else if (e.Row.Item is DataRowView r2 && r2["Durum"] as string == Acik && r2["Son Tarih"] is DateTime st2 && st2 <= DateTime.Today.AddDays(2))
                    e.Row.Background = Gorsel.R("#FFF4D6");
                else e.Row.ClearValue(BackgroundProperty);
            };
            dp.Children.Add(_liste);
            Content = dp;

            _filtre.SelectionChanged += (s, e) => Listele();
            Loaded += (s, e) => { HesapGoster(); Listele(); };
        }

        static string KullaniciAdi() =>
            Db.Deger("SELECT DysKullaniciAdi FROM Kullanici WHERE Id=@i", ("@i", Oturum.KullaniciId)) as string;

        void HesapGoster()
        {
            var k = KullaniciAdi();
            _hesap.Text = string.IsNullOrEmpty(k)
                ? "DYS kullanıcı adınız henüz kaydedilmedi. 'DYS kullanıcı adımı kaydet' ile ekleyin (çoğunlukla T.C. kimlik numaranızdır)."
                : $"Kullanıcı adı: {k}\nAdres: {AyarServisi.Al("DysAdresi", "https://dys.saglik.gov.tr")}";
        }

        void KullaniciAdiDegistir()
        {
            var f = new FormPenceresi("DYS Kullanıcı Adım", new[]
            {
                new Alan("Ad", "DYS kullanıcı adı", AlanTuru.Metin, KullaniciAdi() ?? Db.Deger("SELECT TcKimlikNo FROM Kullanici WHERE Id=@i", ("@i", Oturum.KullaniciId)) as string) { AzamiUzunluk = 100, Genis = true,
                    Ipucu = "Yalnızca kullanıcı adı kaydedilir; DYS şifreniz bu programda tutulmaz." }
            });
            var v = f.Goster();
            if (v == null) return;
            Db.Calistir("UPDATE Kullanici SET DysKullaniciAdi=@d WHERE Id=@i", ("@d", v["Ad"]), ("@i", Oturum.KullaniciId));
            Log.Yaz("DYS Kullanıcı Adı", "DYS kullanıcı adı güncellendi");
            HesapGoster();
        }

        public static void DysAc()
        {
            var adres = AyarServisi.Al("DysAdresi", "https://dys.saglik.gov.tr");
            if (!Uri.TryCreate(adres, UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttps && u.Scheme != Uri.UriSchemeHttp))
            {
                Arayuz.Bilgi("DYS adresi geçersiz. Tanımlar → Genel Ayarlar → DysAdresi değerini düzeltin.");
                return;
            }
            var k = KullaniciAdi();
            if (!string.IsNullOrEmpty(k))
            {
                try { Clipboard.SetText(k); } catch { /* pano meşgulse önemli değil */ }
            }
            Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
        }

        void Listele()
        {
            try
            {
                var tumu = _filtre.SelectedIndex == 1;
                _liste.Doldur(Db.Tablo($@"SELECT Id, Tarih, Tur AS [Tür], Sayi AS [Evrak Sayısı], Konu, Ilgili AS [Kimden / Kime], SonTarih AS [Son Tarih], Durum, Notlar
                    FROM DysEvrak WHERE KullaniciId = @k {(tumu ? "" : "AND Durum = N'Açık'")}
                    ORDER BY CASE WHEN Durum = N'Açık' THEN 0 ELSE 1 END, ISNULL(SonTarih, '9999-12-31'), Tarih DESC",
                    ("@k", Oturum.KullaniciId)));
                _liste.Bilgi.Text = $"{_liste.Grid.Items.Count} evrak · yalnızca siz görürsünüz · kırmızı: son tarihi geçti, sarı: 2 gün içinde";
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        static bool EvrakFormu(int? id)
        {
            DataRow r = id == null ? null : Db.Tablo("SELECT * FROM DysEvrak WHERE Id=@i AND KullaniciId=@k", ("@i", id), ("@k", Oturum.KullaniciId)).Rows.Cast<DataRow>().FirstOrDefault();
            if (id != null && r == null) { Arayuz.Bilgi("Evrak bulunamadı."); return false; }
            object D(string a, object y = null) => r != null ? r[a] : y;
            var alanlar = new List<Alan>
            {
                new("Tarih", "Evrak tarihi", AlanTuru.Tarih, D("Tarih", DateTime.Today)) { Zorunlu = true },
                new("Tur", "Tür", AlanTuru.SecimYazilabilir, D("Tur", "Gelen evrak")) { Secenekler = Turler, Zorunlu = true },
                new("Sayi", "Evrak sayısı", AlanTuru.Metin, D("Sayi")) { AzamiUzunluk = 100, Ipucu = "ör. E-12345678-000-12345" },
                new("SonTarih", "Son tarih (cevap / işlem)", AlanTuru.Tarih, D("SonTarih")),
                new("Konu", "Konu", AlanTuru.Metin, D("Konu")) { Zorunlu = true, AzamiUzunluk = 300, Genis = true },
                new("Ilgili", "Kimden / kime", AlanTuru.Metin, D("Ilgili")) { AzamiUzunluk = 150, Genis = true },
                new("Durum", "Durum", AlanTuru.Secim, D("Durum", Acik)) { Secenekler = Durumlar, Zorunlu = true },
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            var v = new FormPenceresi(id == null ? "Evrak Ekle (DYS)" : "Evrak (DYS)", alanlar,
                "Bu liste yalnızca size aittir; evrakın kendisi DYS'de durur, burada hatırlatma için sayı ve konusunu tutarsınız.").Goster();
            if (v == null) return false;
            if (id == null) v["KullaniciId"] = Oturum.KullaniciId;
            Db.Kaydet("DysEvrak", id, v);
            return true;
        }

        void Tamamla()
        {
            if (_liste.SeciliYadaUyar("bir evrak") is not { } r) return;
            Db.Calistir("UPDATE DysEvrak SET Durum=N'Tamamlandı' WHERE Id=@i AND KullaniciId=@k", ("@i", r["Id"]), ("@k", Oturum.KullaniciId));
            Listele();
        }

        void Sil()
        {
            if (_liste.SeciliYadaUyar("bir evrak") is not { } r) return;
            if (!Arayuz.Onay($"'{r["Konu"]}' evrak kaydı listenizden silinsin mi? (DYS'deki evrak etkilenmez.)")) return;
            Db.Calistir("DELETE FROM DysEvrak WHERE Id=@i AND KullaniciId=@k", ("@i", r["Id"]), ("@k", Oturum.KullaniciId));
            Listele();
        }
    }
}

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
    /// <summary>Danışan (kişi) kayıt formu.</summary>
    public static class KisiFormu
    {
        static readonly string[] Uyruklar = { "T.C.", "Suriye", "Afganistan", "Irak", "İran", "Özbekistan", "Türkmenistan", "Diğer" };

        static IEnumerable<string> Farkli(string alan) =>
            Db.Tablo($"SELECT DISTINCT {alan} AS A FROM Kisi WHERE {alan} IS NOT NULL AND {alan} <> N'' ORDER BY {alan}")
              .Rows.Cast<DataRow>().Select(r => (string)r["A"]);

        /// <summary>Yeni (id null) veya mevcut kişiyi düzenler. Kaydedilirse Id döner.</summary>
        public static int? Ac(int? id, string varsayilanCinsiyet = null, Dictionary<string, object> onDeger = null)
        {
            DataRow r = null;
            if (id != null)
            {
                var dt = Db.Tablo("SELECT * FROM Kisi WHERE Id=@i", ("@i", id));
                if (dt.Rows.Count == 0) { Arayuz.Bilgi("Kayıt bulunamadı (silinmiş olabilir)."); return null; }
                r = dt.Rows[0];
            }
            object D(string ad, object yedek = null) => r != null ? r[ad] : onDeger != null && onDeger.TryGetValue(ad, out var v) ? v : yedek;

            var alanlar = new List<Alan>
            {
                new("TcKimlikNo", "T.C. kimlik / yabancı kimlik no", AlanTuru.Metin, D("TcKimlikNo")) { AzamiUzunluk = 11, Ipucu = "Bilinmiyorsa boş bırakılabilir" },
                new("Uyruk", "Uyruk", AlanTuru.SecimYazilabilir, D("Uyruk", "T.C.")) { Secenekler = Uyruklar },
                new("Ad", "Ad", AlanTuru.Metin, D("Ad")) { Zorunlu = true, AzamiUzunluk = 50 },
                new("Soyad", "Soyad", AlanTuru.Metin, D("Soyad")) { Zorunlu = true, AzamiUzunluk = 50 },
                new("DogumTarihi", "Doğum tarihi", AlanTuru.Tarih, D("DogumTarihi")),
                new("Cinsiyet", "Cinsiyet", AlanTuru.Secim, D("Cinsiyet", varsayilanCinsiyet)) { Secenekler = new[] { "Kadın", "Erkek" }, Zorunlu = true },
                new("Telefon", "Telefon", AlanTuru.Metin, D("Telefon")) { AzamiUzunluk = 20 },
                new("Mahalle", "Mahalle", AlanTuru.SecimYazilabilir, D("Mahalle")) { Secenekler = Farkli("Mahalle") },
                new("Adres", "Adres", AlanTuru.CokSatir, D("Adres")) { AzamiUzunluk = 300 },
                new("AileHekimligi", "Aile hekimliği birimi", AlanTuru.SecimYazilabilir, D("AileHekimligi")) { Secenekler = Farkli("AileHekimligi"), Genis = true },
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            if (r != null) alanlar.Add(new Alan("Aktif", "Aktif (takipte)", AlanTuru.Onay, r["Aktif"]));

            var f = new FormPenceresi(id == null ? "Yeni Danışan" : "Danışan Bilgileri", alanlar);
            f.Dogrulama = d =>
            {
                var tc = new string(((string)d["TcKimlikNo"] ?? "").Where(char.IsDigit).ToArray());
                if (tc != "" && !TcKimlik.Gecerli(tc)) return "Kimlik numarası geçersiz (11 hane ve doğrulama hanesi kontrolü).";
                d["TcKimlikNo"] = tc == "" ? null : tc;
                if (tc != "")
                {
                    var var_ = Db.Deger("SELECT TOP 1 Ad + N' ' + Soyad FROM Kisi WHERE TcKimlikNo=@t AND Id<>@i", ("@t", tc), ("@i", id ?? 0));
                    if (var_ != null) return $"Bu kimlik numarası zaten kayıtlı: {var_}";
                }
                if (d["DogumTarihi"] is DateTime dt && dt > DateTime.Today) return "Doğum tarihi bugünden ileri olamaz.";
                var tr = Gorsel.Tr;
                d["Ad"] = tr.TextInfo.ToTitleCase(((string)d["Ad"]).ToLower(tr));
                d["Soyad"] = ((string)d["Soyad"]).ToUpper(tr);
                if (d["Telefon"] is string tel) d["Telefon"] = new string(tel.Where(c => char.IsDigit(c) || c == '+').ToArray());
                if (id == null && tc == "" && d["DogumTarihi"] != null)
                {
                    var ayni = Db.Deger("SELECT COUNT(*) FROM Kisi WHERE Ad=@a AND Soyad=@s AND DogumTarihi=@d",
                        ("@a", d["Ad"]), ("@s", d["Soyad"]), ("@d", d["DogumTarihi"]));
                    if (Convert.ToInt32(ayni) > 0 && !Arayuz.Onay("Aynı ad, soyad ve doğum tarihiyle kayıtlı bir kişi var. Yine de yeni kayıt açılsın mı?"))
                        return "Kayıt yapılmadı.";
                }
                return null;
            };
            var deger = f.Goster();
            if (deger == null) return null;

            if (id == null) { deger["KayitEden"] = Oturum.KullaniciAdi; if (onDeger != null && onDeger.TryGetValue("AnneKisiId", out var anne)) deger["AnneKisiId"] = anne; }
            else { deger["Guncelleyen"] = Oturum.KullaniciAdi; deger["GuncellemeTarihi"] = DateTime.Now; }
            var yeniId = Db.Kaydet("Kisi", id, deger);
            Log.Yaz(id == null ? "Danışan Ekle" : "Danışan Güncelle", $"{deger["Ad"]} {deger["Soyad"]} (#{yeniId})");
            return yeniId;
        }

        public static string AdSoyad(int kisiId) => Db.Deger("SELECT Ad + N' ' + Soyad FROM Kisi WHERE Id=@i", ("@i", kisiId)) as string ?? "";
    }

    // =====================================================================
    // DANIŞANLAR
    // =====================================================================
    public class KisiPage : UserControl
    {
        readonly TextBox _ara = new() { Width = 240, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly ComboBox _filtre = new() { Width = 200 };
        readonly Liste _liste = new(null, new[] { "Id", "DogumTarihiHam" });
        readonly Liste _gecmis = new();
        readonly TextBlock _gecmisBaslik = new() { FontWeight = FontWeights.Bold, Foreground = Gorsel.R("#1F3A5F"), Margin = new Thickness(0, 4, 0, 6) };

        static readonly (string Ad, string Kosul)[] Filtreler =
        {
            ("Tüm aktif danışanlar", "k.Aktif = 1"),
            ("Kadınlar (15-49 yaş)", "k.Aktif = 1 AND k.Cinsiyet = N'Kadın' AND k.DogumTarihi BETWEEN DATEADD(year,-50,CAST(GETDATE() AS date)) AND DATEADD(year,-15,CAST(GETDATE() AS date))"),
            ("Gebeler", "k.Aktif = 1 AND EXISTS(SELECT 1 FROM Gebelik g WHERE g.KisiId = k.Id AND g.Durum = N'Devam ediyor')"),
            ("Bebekler (0-11 ay)", "k.Aktif = 1 AND k.DogumTarihi > DATEADD(year,-1,CAST(GETDATE() AS date))"),
            ("Çocuklar (1-9 yaş)", "k.Aktif = 1 AND k.DogumTarihi <= DATEADD(year,-1,CAST(GETDATE() AS date)) AND k.DogumTarihi > DATEADD(year,-10,CAST(GETDATE() AS date))"),
            ("Ergenler (10-18 yaş)", "k.Aktif = 1 AND k.DogumTarihi <= DATEADD(year,-10,CAST(GETDATE() AS date)) AND k.DogumTarihi > DATEADD(year,-19,CAST(GETDATE() AS date))"),
            ("Pasif (takipten çıkan)", "k.Aktif = 0"),
            ("Tümü", "1 = 1"),
        };

        public KisiPage()
        {
            var dp = Gorsel.Sayfa("Danışanlar", "Birimin takip ettiği bütün kişiler (gebe, lohusa, bebek, çocuk, ergen, aile planlaması danışanı) tek listede tutulur. " +
                                                "Bir kişiyi seçip alttaki geçmişinden bütün kayıtlarını görebilir, sağdaki butonlarla doğrudan işlem açabilirsiniz.");
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(Gorsel.Etiket("Ara:"));
            ust.Children.Add(_ara);
            ust.Children.Add(_filtre);
            foreach (var f in Filtreler) _filtre.Items.Add(f.Ad);
            _filtre.SelectedIndex = 0;
            Gorsel.Ust(dp, ust);

            _liste.Butonlar.Children.Add(Gorsel.Buton("+ Yeni danışan", () => { var id = KisiFormu.Ac(null); if (id != null) { Listele(); } }, true));
            _liste.Butonlar.Children.Add(Gorsel.Buton("Düzenle", Duzenle));
            _liste.Butonlar.Children.Add(Gorsel.Buton("🤰 Gebelik kaydı aç", () => { if (_liste.SeciliYadaUyar("bir kişi") is { } r) { GebeFormlari.YeniGebelik((int)r["Id"]); Listele(); } }));
            _liste.Butonlar.Children.Add(Gorsel.Buton("👶 Bebek/çocuk izlemi", () => { if (_liste.SeciliYadaUyar("bir kişi") is { } r) { CocukFormlari.Izlem(null, (int)r["Id"]); GecmisGoster(); } }));
            _liste.Butonlar.Children.Add(Gorsel.Buton("💊 Aile planlaması", () => { if (_liste.SeciliYadaUyar("bir kişi") is { } r) { ApFormlari.Kayit(null, (int)r["Id"]); GecmisGoster(); } }));
            _liste.Butonlar.Children.Add(Gorsel.Buton("🏥 Sevk", () => { if (_liste.SeciliYadaUyar("bir kişi") is { } r) { SevkFormlari.Kayit(null, (int)r["Id"]); GecmisGoster(); } }));
            _liste.Butonlar.Children.Add(Gorsel.Buton("🖨 Kişi kartı", KisiKarti));
            _liste.Butonlar.Children.Add(Gorsel.Buton("Sil", Sil));
            _liste.Butonlar.Children.Add(Gorsel.Buton("📥 Excel'den aktar", Aktar));
            _liste.Butonlar.Children.Add(Gorsel.Buton("Aktarım şablonu", () =>
                Arayuz.ExcelKaydetVeAc("Danisan Aktarim Sablonu.xlsx", DanisanAktarim.SablonYaz)));
            _liste.Butonlar.Children.Add(Gorsel.Buton("Excel'e aktar", () =>
                Arayuz.ExcelKaydetVeAc("Danisan Listesi.xlsx", y => ExcelRapor.TabloAktar(Disari(_liste), "Danışanlar", "DANIŞAN LİSTESİ", y))));
            _liste.Grid.MouseDoubleClick += (s, e) => { if (_liste.Secili != null) Duzenle(); };
            _liste.Grid.SelectionChanged += (s, e) => GecmisGoster();

            var alt = new DockPanel();
            Gorsel.Ust(alt, _gecmisBaslik);
            alt.Children.Add(_gecmis);

            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
            Grid.SetRow(_liste, 0);
            var ayirici = new GridSplitter { Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Gorsel.R("#E1E6EC") };
            Grid.SetRow(ayirici, 1);
            Grid.SetRow(alt, 2);
            g.Children.Add(_liste);
            g.Children.Add(ayirici);
            g.Children.Add(alt);
            dp.Children.Add(g);
            Content = dp;

            _ara.TextChanged += (s, e) => Listele();
            _filtre.SelectionChanged += (s, e) => Listele();
            Loaded += (s, e) => Listele();
        }

        static DataTable Disari(Liste l)
        {
            var dt = ((DataView)l.Grid.ItemsSource).ToTable();
            foreach (var c in new[] { "Id", "DogumTarihiHam" }) if (dt.Columns.Contains(c)) dt.Columns.Remove(c);
            return dt;
        }

        void Listele()
        {
            try
            {
                var a = Gorsel.Temiz(_ara.Text);
                var kosul = Filtreler[Math.Max(0, _filtre.SelectedIndex)].Kosul;
                var dt = Db.Tablo($@"SELECT TOP 3000 k.Id, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                        k.DogumTarihi AS [Doğum Tarihi], k.DogumTarihi AS DogumTarihiHam, CAST(N'' AS nvarchar(30)) AS [Yaş], k.Cinsiyet,
                        k.Telefon, k.Mahalle, k.AileHekimligi AS [Aile Hekimliği],
                        CASE WHEN EXISTS(SELECT 1 FROM Gebelik g WHERE g.KisiId=k.Id AND g.Durum=N'Devam ediyor') THEN N'Gebe'
                             WHEN EXISTS(SELECT 1 FROM Gebelik g WHERE g.KisiId=k.Id AND g.Durum=N'Doğum yaptı' AND g.SonucTarihi >= DATEADD(day,-42,CAST(GETDATE() AS date))) THEN N'Lohusa'
                             ELSE N'' END AS [Durum],
                        CASE WHEN k.Aktif = 1 THEN N'' ELSE N'Pasif' END AS [Takip]
                    FROM Kisi k
                    WHERE {kosul}
                      AND (@a = N'' OR k.Ad + N' ' + k.Soyad LIKE N'%' + @a + N'%' OR k.TcKimlikNo LIKE @a + N'%' OR k.Telefon LIKE N'%' + @a + N'%' OR k.Mahalle LIKE N'%' + @a + N'%')
                    ORDER BY k.Ad, k.Soyad", ("@a", a));
                dt.Columns["Yaş"].ReadOnly = false;
                foreach (DataRow r in dt.Rows)
                    r["Yaş"] = Hesap.YasYazi(r["DogumTarihiHam"] as DateTime?);
                _liste.Doldur(dt);
                _liste.Bilgi.Text = $"{dt.Rows.Count} kişi" + (dt.Rows.Count == 3000 ? " (ilk 3000 gösteriliyor, aramayı daraltın)" : "");
                GecmisGoster();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void GecmisGoster()
        {
            if (_liste.Secili is not { } r)
            {
                _gecmisBaslik.Text = "Geçmiş: listeden bir kişi seçin";
                _gecmis.Doldur(new DataTable());
                return;
            }
            try
            {
                _gecmisBaslik.Text = $"Geçmiş: {r["Ad Soyad"]}";
                _gecmis.Doldur(Gecmis((int)r["Id"]));
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        public static DataTable Gecmis(int kisiId) => Db.Tablo(@"
            SELECT Tarih, [Kayıt Türü], [Açıklama], [Yapan] FROM (
                SELECT CAST(g.KayitTarihi AS date) AS Tarih, N'Gebelik kaydı' AS [Kayıt Türü],
                       N'SAT ' + CONVERT(nvarchar(10), g.SonAdetTarihi, 104) + N' · TDT ' + CONVERT(nvarchar(10), g.TahminiDogumTarihi, 104)
                       + CASE WHEN g.Riskli = 1 THEN N' · RİSKLİ' ELSE N'' END + N' · ' + g.Durum AS [Açıklama], g.KayitEden AS Yapan
                FROM Gebelik g WHERE g.KisiId = @k
                UNION ALL
                SELECT i.Tarih, N'Gebe izlemi',
                       ISNULL(CAST(i.IzlemNo AS nvarchar(5)) + N'. izlem', N'') + ISNULL(N' · TA ' + i.Tansiyon, N'')
                       + ISNULL(N' · Hb ' + FORMAT(i.Hemoglobin, '0.#', 'tr-TR'), N'') + ISNULL(N' · ' + FORMAT(i.Kilo, '0.#', 'tr-TR') + N' kg', N'')
                       + ISNULL(N' · ⚠ ' + i.TehlikeIsareti, N''), i.Yapan
                FROM GebeIzlem i JOIN Gebelik g ON g.Id = i.GebelikId WHERE g.KisiId = @k
                UNION ALL
                SELECT g.SonucTarihi, N'Gebelik sonucu', g.Durum + ISNULL(N' · ' + g.DogumSekli, N'') + ISNULL(N' · ' + g.DogumYeri, N''), g.KayitEden
                FROM Gebelik g WHERE g.KisiId = @k AND g.SonucTarihi IS NOT NULL
                UNION ALL
                SELECT l.Tarih, N'Lohusa izlemi',
                       ISNULL(CAST(l.IzlemNo AS nvarchar(5)) + N'. izlem', N'') + ISNULL(N' · TA ' + l.Tansiyon, N'') + ISNULL(N' · ' + l.Emzirme, N'')
                       + ISNULL(N' · ⚠ ' + l.TehlikeIsareti, N''), l.Yapan
                FROM LohusaIzlem l JOIN Gebelik g ON g.Id = l.GebelikId WHERE g.KisiId = @k
                UNION ALL
                SELECT c.Tarih, N'Bebek/çocuk/ergen izlemi',
                       ISNULL(c.IzlemAdi, N'') + ISNULL(N' · ' + FORMAT(c.Kilo, '0.###', 'tr-TR') + N' kg', N'') + ISNULL(N' · ' + FORMAT(c.Boy, '0.#', 'tr-TR') + N' cm', N'')
                       + ISNULL(N' · ' + c.Beslenme, N''), c.Yapan
                FROM CocukIzlem c WHERE c.KisiId = @k
                UNION ALL
                SELECT a.Tarih, N'Aile planlaması', a.Islem + N' · ' + a.Yontem + ISNULL(N' · ' + FORMAT(a.Miktar, '0.##', 'tr-TR') + N' ' + m.Birim, N''), a.Yapan
                FROM ApKayit a LEFT JOIN Malzeme m ON m.Id = a.MalzemeId WHERE a.KisiId = @k
                UNION ALL
                SELECT s.Tarih, N'Sevk', s.Bolum + N' · ' + s.Neden + ISNULL(N' → ' + s.Kurum, N'') + N' · ' + s.Durum + ISNULL(N' · ' + s.Sonuc, N''), s.Yapan
                FROM Sevk s WHERE s.KisiId = @k
            ) x ORDER BY Tarih DESC", ("@k", kisiId));

        void KisiKarti()
        {
            if (_liste.SeciliYadaUyar("bir kişi") is not { } r) return;
            var id = (int)r["Id"];
            var k = Db.Tablo("SELECT * FROM Kisi WHERE Id=@i", ("@i", id)).Rows[0];
            var baslik = $"DANIŞAN İZLEM KARTI · {r["Ad Soyad"]}" +
                         (k["TcKimlikNo"] is string tc ? $" · T.C. {tc}" : "") +
                         (k["DogumTarihi"] is DateTime dt ? $" · Doğum {dt:dd.MM.yyyy} ({Hesap.YasYazi(dt)})" : "") +
                         (k["Telefon"] is string tel ? $" · Tel {tel}" : "");
            Arayuz.ExcelKaydetVeAc($"Kisi Karti {r["Ad Soyad"]}.xlsx", y => ExcelRapor.TabloAktar(Gecmis(id), "Kişi Kartı", baslik, y));
            Log.Yaz("Kişi Kartı", $"{r["Ad Soyad"]} (#{id})");
        }

        void Aktar()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", Title = "Danışan listesi seçin" };
            if (d.ShowDialog() != true) return;
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            DanisanAktarim.Sonuc s;
            try { s = DanisanAktarim.Oku(d.FileName); }
            finally { System.Windows.Input.Mouse.OverrideCursor = null; }
            var mesaj = $"Dosyada {s.Toplam} kişi bulundu.\n\n" +
                        $"• Aktarılacak yeni kişi: {s.Yeni.Count}\n" +
                        $"• Zaten kayıtlı (atlanacak): {s.Mevcut}\n" +
                        $"• Uyarı / hata: {s.Hatalar.Count}" +
                        (s.Hatalar.Count > 0 ? "\n\n" + string.Join("\n", s.Hatalar.Take(12)) + (s.Hatalar.Count > 12 ? $"\n… ve {s.Hatalar.Count - 12} satır daha" : "") : "");
            if (s.Yeni.Count == 0) { Arayuz.Bilgi(mesaj + "\n\nAktarılacak yeni kişi yok."); return; }
            if (!Arayuz.Onay(mesaj + $"\n\n{s.Yeni.Count} kişi aktarılsın mı?")) return;
            var n = DanisanAktarim.Yaz(s);
            Arayuz.Bilgi($"{n} danışan aktarıldı.");
            Listele();
        }

        void Duzenle()
        {
            if (_liste.SeciliYadaUyar("bir kişi") is not { } r) return;
            if (KisiFormu.Ac((int)r["Id"]) != null) Listele();
        }

        void Sil()
        {
            if (_liste.SeciliYadaUyar("bir kişi") is not { } r) return;
            var id = (int)r["Id"];
            var kayit = Convert.ToInt32(Db.Deger(@"SELECT (SELECT COUNT(*) FROM Gebelik WHERE KisiId=@k) + (SELECT COUNT(*) FROM CocukIzlem WHERE KisiId=@k)
                                                        + (SELECT COUNT(*) FROM ApKayit WHERE KisiId=@k) + (SELECT COUNT(*) FROM Kisi WHERE AnneKisiId=@k) + (SELECT COUNT(*) FROM Sevk WHERE KisiId=@k)", ("@k", id)));
            if (kayit > 0)
            {
                Arayuz.Bilgi("Bu kişiye bağlı kayıtlar (gebelik, izlem, aile planlaması, sevk veya bebek) olduğu için silinemez.\n" +
                             "Takibi bıraktıysanız 'Düzenle' penceresinden 'Aktif' kutusunu kaldırın.");
                return;
            }
            if (!Arayuz.Onay($"{r["Ad Soyad"]} kaydı kalıcı olarak silinsin mi?")) return;
            Db.Calistir("DELETE FROM Kisi WHERE Id=@i", ("@i", id));
            Log.Yaz("Danışan Sil", $"{r["Ad Soyad"]} (#{id})");
            Listele();
        }
    }
}

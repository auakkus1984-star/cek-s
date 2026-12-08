using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using ClosedXML.Excel;
using Cekus.Data;

namespace Cekus.Services
{
    /// <summary>
    /// Elde bulunan Excel listelerinden (gebe listesi, bebek listesi, AP listesi...) danışanları toplu aktarır.
    /// Sütunlar başlık adlarından tanınır; sıra önemli değildir. Kimlik numarası zaten kayıtlı olanlar atlanır.
    /// </summary>
    public static class DanisanAktarim
    {
        static readonly CultureInfo Tr = new("tr-TR");

        public class Sonuc
        {
            public List<Dictionary<string, object>> Yeni { get; } = new();
            public int Mevcut { get; set; }
            public List<string> Hatalar { get; } = new();
            public int Toplam { get; set; }
        }

        static string Normal(string s)
        {
            s = (s ?? "").Trim().ToLower(Tr);
            var harf = new Dictionary<char, char> { ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u', ['â'] = 'a', ['î'] = 'i' };
            return new string(s.Select(c => harf.TryGetValue(c, out var y) ? y : c).Where(char.IsLetterOrDigit).ToArray());
        }

        static readonly Dictionary<string, string> Basliklar = new()
        {
            ["tc"] = "TcKimlikNo", ["tckimlikno"] = "TcKimlikNo", ["tckimlik"] = "TcKimlikNo", ["kimlikno"] = "TcKimlikNo", ["tcno"] = "TcKimlikNo", ["ykn"] = "TcKimlikNo",
            ["ad"] = "Ad", ["adi"] = "Ad", ["isim"] = "Ad",
            ["soyad"] = "Soyad", ["soyadi"] = "Soyad",
            ["adsoyad"] = "AdSoyad", ["adisoyadi"] = "AdSoyad", ["adsoyadi"] = "AdSoyad",
            ["dogumtarihi"] = "DogumTarihi", ["dtarihi"] = "DogumTarihi", ["dogum"] = "DogumTarihi",
            ["cinsiyet"] = "Cinsiyet", ["cinsiyeti"] = "Cinsiyet",
            ["telefon"] = "Telefon", ["tel"] = "Telefon", ["gsm"] = "Telefon", ["ceptelefonu"] = "Telefon", ["telefonno"] = "Telefon",
            ["mahalle"] = "Mahalle", ["mahallesi"] = "Mahalle",
            ["adres"] = "Adres", ["adresi"] = "Adres",
            ["ailehekimligi"] = "AileHekimligi", ["asm"] = "AileHekimligi", ["ailehekimi"] = "AileHekimligi", ["birim"] = "AileHekimligi",
            ["uyruk"] = "Uyruk", ["uyrugu"] = "Uyruk",
        };

        public static void SablonYaz(string dosya)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Danışanlar");
            var b = new[] { "T.C. Kimlik No", "Ad", "Soyad", "Doğum Tarihi", "Cinsiyet", "Telefon", "Mahalle", "Adres", "Aile Hekimliği", "Uyruk" };
            for (int i = 0; i < b.Length; i++) ws.Cell(1, i + 1).Value = b[i];
            ws.Range(1, 1, 1, b.Length).Style.Font.Bold = true;
            ws.Range(1, 1, 1, b.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#DDEBF7");
            ws.Cell(2, 1).Value = "(T.C. no yoksa boş bırakın)";
            ws.Cell(2, 4).Value = "gg.aa.yyyy";
            ws.Cell(2, 5).Value = "Kadın / Erkek";
            ws.Row(2).Style.Font.Italic = true;
            ws.Row(2).Style.Font.FontColor = XLColor.Gray;
            ws.Columns().AdjustToContents();
            wb.SaveAs(dosya);
        }

        static string Metin(IXLCell c) => c.Value.IsBlank ? "" : c.GetFormattedString().Trim();

        static DateTime? Tarih(IXLCell c)
        {
            if (c.Value.IsBlank) return null;
            if (c.Value.IsDateTime) return c.Value.GetDateTime().Date;
            if (c.Value.IsNumber)
            {
                var n = c.Value.GetNumber();
                if (n > 1000 && n < 80000) return DateTime.FromOADate(n).Date;
            }
            var s = c.GetFormattedString().Trim();
            string[] bicim = { "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy", "dd.MM.yyyy HH:mm:ss" };
            return DateTime.TryParseExact(s, bicim, Tr, DateTimeStyles.None, out var t) ? t.Date : null;
        }

        /// <summary>Dosyayı okur, doğrular; veritabanına yazmaz.</summary>
        public static Sonuc Oku(string dosya)
        {
            var sonuc = new Sonuc();
            using var wb = new XLWorkbook(dosya);
            var ws = wb.Worksheets.First();
            var kullanilan = ws.RangeUsed();
            if (kullanilan == null) throw new InvalidOperationException("Excel'in ilk sayfası boş.");

            // Başlık satırı: ilk 10 satırda en çok tanınan başlığı olan satır
            int baslikSatiri = 0, enIyi = 0;
            var sutunlar = new Dictionary<string, int>();
            int ilkSatir = kullanilan.FirstRow().RowNumber(), sonSatir = kullanilan.LastRow().RowNumber();
            int ilkSutun = kullanilan.FirstColumn().ColumnNumber(), sonSutun = kullanilan.LastColumn().ColumnNumber();
            for (int r = ilkSatir; r <= Math.Min(ilkSatir + 9, sonSatir); r++)
            {
                var es = new Dictionary<string, int>();
                for (int c = ilkSutun; c <= sonSutun; c++)
                    if (Basliklar.TryGetValue(Normal(Metin(ws.Cell(r, c))), out var alan) && !es.ContainsKey(alan)) es[alan] = c;
                if (es.Count > enIyi) { enIyi = es.Count; baslikSatiri = r; sutunlar = es; }
            }
            bool adVar = sutunlar.ContainsKey("AdSoyad") || (sutunlar.ContainsKey("Ad") && sutunlar.ContainsKey("Soyad"));
            if (baslikSatiri == 0 || !adVar)
                throw new InvalidOperationException("Başlık satırı bulunamadı. En azından 'Ad' ve 'Soyad' (ya da 'Ad Soyad') sütunları olmalı. " +
                                                    "'Şablon indir' ile hazır şablonu kullanabilirsiniz.");

            var kayitliTc = new HashSet<string>(Db.Tablo("SELECT TcKimlikNo FROM Kisi WHERE TcKimlikNo IS NOT NULL").Rows.Cast<DataRow>().Select(x => (string)x[0]));
            var dosyadakiTc = new HashSet<string>();
            string Al(int r, string alan) => sutunlar.TryGetValue(alan, out var c) ? Metin(ws.Cell(r, c)) : "";

            for (int r = baslikSatiri + 1; r <= sonSatir; r++)
            {
                string ad = Al(r, "Ad"), soyad = Al(r, "Soyad");
                if (sutunlar.ContainsKey("AdSoyad") && (ad == "" || soyad == ""))
                {
                    var tam = Al(r, "AdSoyad");
                    var i = tam.LastIndexOf(' ');
                    if (i > 0) { ad = tam.Substring(0, i).Trim(); soyad = tam.Substring(i + 1).Trim(); }
                    else if (tam != "") { ad = tam; soyad = ""; }
                }
                var tc = new string(Al(r, "TcKimlikNo").Where(char.IsDigit).ToArray());
                if (ad == "" && soyad == "" && tc == "") continue; // boş satır
                if (ad.StartsWith("(")) continue;                   // şablondaki açıklama satırı
                sonuc.Toplam++;
                if (ad == "" || soyad == "") { sonuc.Hatalar.Add($"Satır {r}: ad veya soyad eksik."); continue; }
                if (tc != "" && !TcKimlik.Gecerli(tc)) { sonuc.Hatalar.Add($"Satır {r}: {ad} {soyad} — kimlik no geçersiz ({tc})."); continue; }
                if (tc != "" && (kayitliTc.Contains(tc) || !dosyadakiTc.Add(tc))) { sonuc.Mevcut++; continue; }

                DateTime? dogum = sutunlar.TryGetValue("DogumTarihi", out var dc) ? Tarih(ws.Cell(r, dc)) : null;
                if (sutunlar.ContainsKey("DogumTarihi") && dogum == null && Al(r, "DogumTarihi") != "")
                    sonuc.Hatalar.Add($"Satır {r}: {ad} {soyad} — doğum tarihi anlaşılamadı, boş bırakıldı.");
                if (dogum > DateTime.Today) dogum = null;

                var cins = Normal(Al(r, "Cinsiyet"));
                string cinsiyet = cins.StartsWith("k") || cins == "f" || cins.StartsWith("bayan") ? "Kadın"
                                : cins.StartsWith("e") || cins == "m" || cins.StartsWith("bay") ? "Erkek" : null;
                var tel = new string(Al(r, "Telefon").Where(ch => char.IsDigit(ch) || ch == '+').ToArray());

                string Kisalt(string s, int n) => string.IsNullOrEmpty(s) ? null : s.Length > n ? s.Substring(0, n) : s;
                sonuc.Yeni.Add(new Dictionary<string, object>
                {
                    ["TcKimlikNo"] = tc == "" ? null : tc,
                    ["Ad"] = Kisalt(Tr.TextInfo.ToTitleCase(ad.ToLower(Tr)), 50),
                    ["Soyad"] = Kisalt(soyad.ToUpper(Tr), 50),
                    ["DogumTarihi"] = dogum,
                    ["Cinsiyet"] = cinsiyet,
                    ["Telefon"] = Kisalt(tel, 20),
                    ["Mahalle"] = Kisalt(Al(r, "Mahalle"), 100),
                    ["Adres"] = Kisalt(Al(r, "Adres"), 300),
                    ["AileHekimligi"] = Kisalt(Al(r, "AileHekimligi"), 150),
                    ["Uyruk"] = Kisalt(Al(r, "Uyruk"), 30) ?? "T.C.",
                    ["KayitEden"] = Oturum.KullaniciAdi,
                });
            }
            return sonuc;
        }

        public static int Yaz(Sonuc s)
        {
            using var c = Db.Ac();
            using var tx = c.BeginTransaction();
            foreach (var k in s.Yeni) Db.Kaydet(c, tx, "Kisi", null, k);
            Log.Yaz(c, tx, "Danışan Aktarımı", $"Excel'den {s.Yeni.Count} danışan aktarıldı ({s.Mevcut} kayıtlı olduğu için atlandı, {s.Hatalar.Count} uyarı).");
            tx.Commit();
            return s.Yeni.Count;
        }
    }
}

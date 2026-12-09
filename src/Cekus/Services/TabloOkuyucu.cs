using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Cekus.Services
{
    /// <summary>Okunan tablonun bir satırı: kaynak satır/sayfa bilgisi + alan adı → metin.</summary>
    public class OkunanSatir
    {
        public string Kaynak { get; set; }
        public Dictionary<string, string> Alanlar { get; } = new();
        public string this[string alan] => Alanlar.TryGetValue(alan, out var v) ? v ?? "" : "";
        public bool Var(string alan) => Alanlar.ContainsKey(alan);
    }

    /// <summary>
    /// Excel (.xlsx) ya da metni seçilebilen PDF'ten tablo okur. Sütunlar başlık adlarından tanınır (sıra önemsiz).
    /// PDF'te her sayfadaki başlık satırı bulunur, kelimeler başlıkların yatay konumuna göre sütunlara yerleştirilir.
    /// </summary>
    public static class TabloOkuyucu
    {
        static readonly CultureInfo Tr = new("tr-TR");

        public static string Normal(string s)
        {
            s = (s ?? "").Trim().ToLower(Tr);
            var harf = new Dictionary<char, char> { ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u', ['â'] = 'a', ['î'] = 'i', ['û'] = 'u' };
            return new string(s.Select(c => harf.TryGetValue(c, out var y) ? y : c).Where(char.IsLetterOrDigit).ToArray());
        }

        /// <param name="basliklar">Normalleştirilmiş başlık → alan adı.</param>
        /// <param name="enAz">Başlık satırı sayılması için en az tanin sütun sayısı.</param>
        public static List<OkunanSatir> Oku(string dosya, IReadOnlyDictionary<string, string> basliklar, int enAz = 2)
        {
            var uz = Path.GetExtension(dosya).ToLowerInvariant();
            if (uz == ".pdf") return PdfOku(dosya, basliklar, enAz);
            if (uz == ".xlsx" || uz == ".xlsm") return ExcelOku(dosya, basliklar, enAz);
            throw new InvalidOperationException("Yalnızca Excel (.xlsx) ve PDF dosyaları okunabilir. Eski .xls dosyasını Excel'de açıp .xlsx olarak kaydedin.");
        }

        // ------------------------------------------------------------------ Excel

        static string Hucre(IXLCell c)
        {
            if (c.Value.IsBlank) return "";
            if (c.Value.IsDateTime) return c.Value.GetDateTime().ToString("dd.MM.yyyy", Tr);
            return c.GetFormattedString().Trim();
        }

        static List<OkunanSatir> ExcelOku(string dosya, IReadOnlyDictionary<string, string> basliklar, int enAz)
        {
            using var wb = new XLWorkbook(dosya);
            foreach (var ws in wb.Worksheets)
            {
                var alan = ws.RangeUsed();
                if (alan == null) continue;
                int r1 = alan.FirstRow().RowNumber(), r2 = alan.LastRow().RowNumber();
                int c1 = alan.FirstColumn().ColumnNumber(), c2 = alan.LastColumn().ColumnNumber();
                int baslikSatiri = 0, enIyi = 0;
                var sutun = new Dictionary<string, int>();
                for (int r = r1; r <= Math.Min(r1 + 14, r2); r++)
                {
                    var es = new Dictionary<string, int>();
                    for (int c = c1; c <= c2; c++)
                        if (basliklar.TryGetValue(Normal(Hucre(ws.Cell(r, c))), out var a) && !es.ContainsKey(a)) es[a] = c;
                    if (es.Count > enIyi) { enIyi = es.Count; baslikSatiri = r; sutun = es; }
                }
                if (enIyi < enAz) continue;
                var liste = new List<OkunanSatir>();
                for (int r = baslikSatiri + 1; r <= r2; r++)
                {
                    var s = new OkunanSatir { Kaynak = $"{ws.Name} satır {r}" };
                    foreach (var kv in sutun) s.Alanlar[kv.Key] = Hucre(ws.Cell(r, kv.Value));
                    if (s.Alanlar.Values.All(string.IsNullOrWhiteSpace)) continue;
                    liste.Add(s);
                }
                return liste;
            }
            throw new InvalidOperationException("Excel'de tanin bir başlık satırı bulunamadı. Sütun başlıklarını kontrol edin ya da 'Şablon indir' ile hazır şablonu kullanın.");
        }

        // ------------------------------------------------------------------ PDF

        sealed class Hucreler
        {
            public double Sol, Sag, Y;
            public string Metin;
        }

        /// <summary>Sayfadaki kelimeleri satırlara, satırları da (aradaki boşluğa göre) hücrelere ayırır.</summary>
        static List<List<Hucreler>> Satirlar(Page sayfa)
        {
            var kelimeler = sayfa.GetWords().Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
            var satirlar = new List<List<Word>>();
            foreach (var w in kelimeler.OrderByDescending(w => w.BoundingBox.Bottom).ThenBy(w => w.BoundingBox.Left))
            {
                var h = Math.Max(4, w.BoundingBox.Height);
                var s = satirlar.FirstOrDefault(x => Math.Abs(x[0].BoundingBox.Bottom - w.BoundingBox.Bottom) < h * 0.5);
                if (s == null) satirlar.Add(s = new List<Word>());
                s.Add(w);
            }
            var sonuc = new List<List<Hucreler>>();
            foreach (var s in satirlar)
            {
                var sirali = s.OrderBy(w => w.BoundingBox.Left).ToList();
                var hucreler = new List<Hucreler>();
                Hucreler son = null;
                foreach (var w in sirali)
                {
                    var bosluk = son == null ? double.MaxValue : w.BoundingBox.Left - son.Sag;
                    var esik = Math.Max(3.0, w.BoundingBox.Height * 0.6);
                    if (son != null && bosluk < esik)
                    {
                        son.Metin += " " + w.Text;
                        son.Sag = w.BoundingBox.Right;
                    }
                    else
                    {
                        son = new Hucreler { Sol = w.BoundingBox.Left, Sag = w.BoundingBox.Right, Y = w.BoundingBox.Bottom, Metin = w.Text };
                        hucreler.Add(son);
                    }
                }
                sonuc.Add(hucreler);
            }
            return sonuc; // yukarıdan aşağıya
        }

        static List<OkunanSatir> PdfOku(string dosya, IReadOnlyDictionary<string, string> basliklar, int enAz)
        {
            var liste = new List<OkunanSatir>();
            List<(double Sol, string Alan)> capalar = null; // önceki sayfanın başlıkları (başlık her sayfada tekrar etmeyebilir)
            bool metinVar = false;
            using var doc = PdfDocument.Open(dosya);
            foreach (var sayfa in doc.GetPages())
            {
                var satirlar = Satirlar(sayfa);
                if (satirlar.Count > 0) metinVar = true;
                int baslikIndex = -1, enIyi = 0;
                List<(double, string)> buSayfa = null;
                for (int i = 0; i < Math.Min(satirlar.Count, 30); i++)
                {
                    var tanin = satirlar[i].Count(h => basliklar.ContainsKey(Normal(h.Metin)));
                    if (tanin > enIyi)
                    {
                        enIyi = tanin; baslikIndex = i;
                        buSayfa = satirlar[i].Select(h => (h.Sol, basliklar.TryGetValue(Normal(h.Metin), out var a) ? a : null)).ToList();
                    }
                }
                int bas = 0;
                if (enIyi >= enAz) { capalar = buSayfa; bas = baslikIndex + 1; }
                else if (capalar == null) continue;

                for (int i = bas; i < satirlar.Count; i++)
                {
                    var s = new OkunanSatir { Kaynak = $"sayfa {sayfa.Number}, satır {i + 1}" };
                    foreach (var h in satirlar[i])
                    {
                        // hücreyi solu, kendi solundan en yakın (biraz tolerans) başlığa bağla
                        int idx = -1;
                        for (int k = 0; k < capalar.Count; k++)
                            if (capalar[k].Sol <= h.Sol + 8) idx = k;
                        if (idx < 0) idx = 0;
                        var alan = capalar[idx].Alan;
                        if (alan == null) continue;
                        s.Alanlar[alan] = s.Alanlar.TryGetValue(alan, out var onceki) && onceki != "" ? onceki + " " + h.Metin : h.Metin;
                    }
                    if (s.Alanlar.Count == 0 || s.Alanlar.Values.All(string.IsNullOrWhiteSpace)) continue;
                    // sayfa altı / toplam satırlarını ele: kişi bilgisi içermeyen tek hücreli satırlar
                    if (s.Alanlar.Count == 1 && satirlar[i].Count == 1) continue;
                    liste.Add(s);
                }
            }
            if (!metinVar)
                throw new InvalidOperationException("Bu PDF'te seçilebilir metin yok (taranmış / fotoğraf PDF). Bu tür PDF'ler okunamaz; " +
                                                    "listeyi kaynak sistemden Excel olarak ya da metin PDF'i olarak alın.");
            if (capalar == null)
                throw new InvalidOperationException("PDF'te tanin bir başlık satırı bulunamadı. Tablonun sütun başlıkları (ör. 'T.C. Kimlik No', 'Adı Soyadı', 'Doğum Tarihi') görünür olmalı.");
            return liste;
        }

        // ------------------------------------------------------------------ Değer çözümleme

        static readonly string[] TarihBicim = { "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy", "dd.MM.yy", "dd.MM.yyyy HH:mm", "dd.MM.yyyy HH:mm:ss" };

        public static DateTime? Tarih(string s)
        {
            s = (s ?? "").Trim();
            if (s == "") return null;
            if (DateTime.TryParseExact(s, TarihBicim, Tr, DateTimeStyles.None, out var t)) return t.Date;
            if (double.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) && n > 1000 && n < 80000) return DateTime.FromOADate(n).Date;
            return DateTime.TryParse(s, Tr, DateTimeStyles.None, out t) ? t.Date : null;
        }

        public static decimal? Sayi(string s) => string.IsNullOrWhiteSpace(s) ? null : Hesap.Sayi(s.Replace("kg", "").Replace("cm", "").Trim());

        public static int? Tam(string s) => int.TryParse(new string((s ?? "").Where(char.IsDigit).ToArray()), out var i) ? i : null;

        public static string Rakam(string s) => new((s ?? "").Where(char.IsDigit).ToArray());

        public static bool Evet(string s)
        {
            var n = Normal(s);
            return n is "evet" or "var" or "e" or "x" or "1" or "riskli" or "yuksek" or "yuksekrisk";
        }

        public static string Kisalt(string s, int n) => string.IsNullOrWhiteSpace(s) ? null : (s = s.Trim()).Length > n ? s.Substring(0, n) : s;
    }
}

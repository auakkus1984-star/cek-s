using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using ClosedXML.Excel;

namespace Cekus.Services
{
    public static class ExcelRapor
    {
        static readonly CultureInfo Tr = new("tr-TR");

        static XLColor Renk(string hex, string yedek = "#FFFFFF")
        {
            try { return XLColor.FromHtml(hex); } catch { return XLColor.FromHtml(yedek); }
        }

        static void Yaz(IXLCell c, object v)
        {
            switch (v)
            {
                case null:
                case DBNull _:
                    break;
                case decimal d: c.Value = (double)d; c.Style.NumberFormat.Format = "#,##0.##"; break;
                case double d2: c.Value = d2; break;
                case int i: c.Value = (double)i; break;
                case long l: c.Value = (double)l; break;
                case DateTime t: c.Value = t; c.Style.DateFormat.Format = "dd.MM.yyyy"; break;
                case bool b: c.Value = b ? "Evet" : "Hayır"; break;
                default: c.Value = v.ToString(); break;
            }
        }

        static string SayfaAdi(string s)
        {
            foreach (var ch in new[] { ':', '\\', '/', '?', '*', '[', ']' }) s = s.Replace(ch, ' ');
            return s.Length > 31 ? s.Substring(0, 31) : s;
        }

        static void Imzalar(IXLWorksheet ws, int satir, int sonSutun)
        {
            var konum = new[] { 2, Math.Max(3, sonSutun / 2), Math.Max(4, sonSutun - 2) };
            for (int i = 0; i < 3; i++)
            {
                var c = konum[i];
                ws.Cell(satir, c).Value = AyarServisi.Al($"Imza{i + 1}Baslik");
                ws.Cell(satir, c).Style.Font.Bold = true;
                ws.Cell(satir + 2, c).Value = AyarServisi.Al($"Imza{i + 1}Ad");
                ws.Cell(satir + 3, c).Value = AyarServisi.Al($"Imza{i + 1}Unvan");
                for (int r = satir; r <= satir + 3; r++)
                    ws.Cell(r, c).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }
        }

        static void Sayfa(IXLWorksheet ws)
        {
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.FitToPages(1, 0);
            ws.PageSetup.Margins.Left = 0.3;
            ws.PageSetup.Margins.Right = 0.3;
            ws.PageSetup.Margins.Top = 0.4;
            ws.PageSetup.Margins.Bottom = 0.4;
        }

        /// <summary>Herhangi bir tabloyu başlık, toplam satırı ve imza bloklarıyla Excel'e aktarır.</summary>
        public static void TabloAktar(DataTable dt, string sayfa, string baslik, string dosya, params string[] toplamSutunlari)
        {
            using var wb = new XLWorkbook();
            SayfaYaz(wb, dt, sayfa, baslik, toplamSutunlari, true);
            wb.SaveAs(dosya);
        }

        /// <summary>Birden çok tabloyu aynı Excel dosyasında ayrı sayfalara yazar (imza yalnızca ilk sayfada).</summary>
        public static void CokluAktar(IEnumerable<(DataTable Tablo, string Sayfa, string Baslik, string[] Toplam)> sayfalar, string dosya)
        {
            using var wb = new XLWorkbook();
            bool ilk = true;
            var adlar = new HashSet<string>();
            foreach (var (dt, sayfa, baslik, toplam) in sayfalar)
            {
                var ad = SayfaAdi(sayfa);
                int n = 2;
                while (!adlar.Add(ad)) ad = SayfaAdi(sayfa.Length > 27 ? sayfa.Substring(0, 27) : sayfa) + " " + n++;
                SayfaYaz(wb, dt, ad, baslik, toplam ?? Array.Empty<string>(), ilk);
                ilk = false;
            }
            wb.SaveAs(dosya);
        }

        static void SayfaYaz(XLWorkbook wb, DataTable dt, string sayfa, string baslik, string[] toplamSutunlari, bool imza)
        {
            var ws = wb.Worksheets.Add(SayfaAdi(sayfa));
            int sc = Math.Max(dt.Columns.Count, 3);

            ws.Cell(1, 1).Value = "T.C.";
            ws.Cell(2, 1).Value = AyarServisi.Al("KurumAdi", "İL SAĞLIK MÜDÜRLÜĞÜ");
            ws.Cell(3, 1).Value = AyarServisi.Al("BirimAdi", "ÇEKÜS BİRİMİ");
            ws.Cell(4, 1).Value = baslik;
            for (int i = 1; i <= 4; i++)
            {
                var rg = ws.Range(i, 1, i, sc).Merge();
                rg.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rg.Style.Font.Bold = true;
            }

            const int hr = 6;
            for (int c = 0; c < dt.Columns.Count; c++)
                ws.Cell(hr, c + 1).Value = dt.Columns[c].ColumnName;
            if (dt.Columns.Count == 0) { ws.Cell(hr, 1).Value = "(kayıt yok)"; return; }
            var bas = ws.Range(hr, 1, hr, dt.Columns.Count);
            bas.Style.Font.Bold = true;
            bas.Style.Fill.BackgroundColor = Renk("#DDEBF7");
            bas.Style.Alignment.WrapText = true;
            bas.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            bas.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            int r = hr + 1;
            foreach (DataRow row in dt.Rows)
            {
                for (int c = 0; c < dt.Columns.Count; c++) Yaz(ws.Cell(r, c + 1), row[c]);
                r++;
            }

            if (toplamSutunlari != null && toplamSutunlari.Length > 0)
            {
                ws.Cell(r, 1).Value = "TOPLAM";
                foreach (var ad in toplamSutunlari)
                {
                    if (!dt.Columns.Contains(ad)) continue;
                    var idx = dt.Columns.IndexOf(ad);
                    decimal top = 0;
                    foreach (DataRow row in dt.Rows)
                        if (row[idx] != DBNull.Value) top += Convert.ToDecimal(row[idx]);
                    Yaz(ws.Cell(r, idx + 1), top);
                }
                ws.Range(r, 1, r, dt.Columns.Count).Style.Font.Bold = true;
                ws.Range(r, 1, r, dt.Columns.Count).Style.Fill.BackgroundColor = Renk("#F2F2F2");
            }
            else r--;

            var tum = ws.Range(hr, 1, Math.Max(r, hr), dt.Columns.Count);
            tum.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            tum.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            ws.Columns(1, dt.Columns.Count).AdjustToContents(hr, Math.Max(r, hr));
            for (int c = 1; c <= dt.Columns.Count; c++)
                if (ws.Column(c).Width > 45) ws.Column(c).Width = 45;
            ws.Row(hr).Height = 32;

            if (imza) Imzalar(ws, Math.Max(r, hr) + 3, dt.Columns.Count);
            ws.SheetView.Freeze(hr, 0);
            Sayfa(ws);
        }
    }
}

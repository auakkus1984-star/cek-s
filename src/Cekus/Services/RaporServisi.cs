using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Cekus.Data;

namespace Cekus.Services
{
    /// <summary>Aylık / dönemsel ÇEKÜS faaliyet raporları. Dönem: [bas, bit) yarı açık aralık.</summary>
    public static class RaporServisi
    {
        // İzlem anındaki yaşa göre grup (CocukIzlem c, Kisi k)
        const string YasGrubu = @"CASE WHEN DATEDIFF(day, k.DogumTarihi, c.Tarih) < 365 THEN N'Bebek (0-11 ay)'
                  WHEN c.Tarih < DATEADD(year, 10, k.DogumTarihi) THEN N'Çocuk (1-9 yaş)'
                  WHEN c.Tarih < DATEADD(year, 19, k.DogumTarihi) THEN N'Ergen (10-18 yaş)'
                  ELSE N'19 yaş ve üstü' END";

        public static DataTable Ozet(DateTime bas, DateTime bit)
        {
            var son = bit.AddDays(-1);
            var dt = new DataTable();
            dt.Columns.Add("Bölüm", typeof(string));
            dt.Columns.Add("Gösterge", typeof(string));
            dt.Columns.Add("Sayı", typeof(int));

            using var c = Db.Ac();
            int S(string sql) => Convert.ToInt32(Db.Deger(c, null, sql, ("@b", bas), ("@e", bit), ("@s", son)) ?? 0);
            void E(string bolum, string gosterge, string sql) => dt.Rows.Add(bolum, gosterge, S(sql));

            const string G = "Gebe izlemi";
            E(G, "Yeni gebe kaydı", "SELECT COUNT(*) FROM Gebelik WHERE KayitTarihi >= @b AND KayitTarihi < @e");
            E(G, "Dönem sonunda takipteki gebe", "SELECT COUNT(*) FROM Gebelik WHERE CAST(KayitTarihi AS date) <= @s AND (SonucTarihi IS NULL OR SonucTarihi > @s) AND (Durum = N'Devam ediyor' OR SonucTarihi IS NOT NULL)");
            E(G, "  bunlardan riskli gebe", "SELECT COUNT(*) FROM Gebelik WHERE Riskli = 1 AND CAST(KayitTarihi AS date) <= @s AND (SonucTarihi IS NULL OR SonucTarihi > @s) AND (Durum = N'Devam ediyor' OR SonucTarihi IS NOT NULL)");
            E(G, "Yapılan gebe izlemi (toplam)", "SELECT COUNT(*) FROM GebeIzlem WHERE Tarih >= @b AND Tarih < @e");
            for (int i = 1; i <= 4; i++)
                E(G, $"  {i}. izlem", $"SELECT COUNT(*) FROM GebeIzlem WHERE Tarih >= @b AND Tarih < @e AND IzlemNo = {i}");
            E(G, "  ek / numarasız izlem", "SELECT COUNT(*) FROM GebeIzlem WHERE Tarih >= @b AND Tarih < @e AND (IzlemNo IS NULL OR IzlemNo NOT BETWEEN 1 AND 4)");
            E(G, "İzlenen gebe (kişi)", "SELECT COUNT(DISTINCT GebelikId) FROM GebeIzlem WHERE Tarih >= @b AND Tarih < @e");
            E(G, "Td aşısı yapılan izlem", "SELECT COUNT(*) FROM GebeIzlem WHERE Tarih >= @b AND Tarih < @e AND TdAsi LIKE N'Td[0-9]%'");
            E(G, "Demir desteği verilen izlem", "SELECT COUNT(*) FROM GebeIzlem WHERE Tarih >= @b AND Tarih < @e AND DemirDestegi = 1");
            E(G, "D vitamini verilen izlem", "SELECT COUNT(*) FROM GebeIzlem WHERE Tarih >= @b AND Tarih < @e AND DVitamini = 1");

            const string D = "Gebelik sonuçları";
            E(D, "Doğum (toplam)", "SELECT COUNT(*) FROM Gebelik WHERE Durum = N'Doğum yaptı' AND SonucTarihi >= @b AND SonucTarihi < @e");
            E(D, "  normal doğum", "SELECT COUNT(*) FROM Gebelik WHERE Durum = N'Doğum yaptı' AND DogumSekli = N'Normal doğum' AND SonucTarihi >= @b AND SonucTarihi < @e");
            E(D, "  sezaryen", "SELECT COUNT(*) FROM Gebelik WHERE Durum = N'Doğum yaptı' AND DogumSekli = N'Sezaryen' AND SonucTarihi >= @b AND SonucTarihi < @e");
            E(D, "  müdahaleli doğum", "SELECT COUNT(*) FROM Gebelik WHERE Durum = N'Doğum yaptı' AND DogumSekli = N'Müdahaleli doğum' AND SonucTarihi >= @b AND SonucTarihi < @e");
            E(D, "Düşük / kürtaj", "SELECT COUNT(*) FROM Gebelik WHERE Durum = N'Düşük / kürtaj' AND SonucTarihi >= @b AND SonucTarihi < @e");
            E(D, "Ölü doğum", "SELECT COUNT(*) FROM Gebelik WHERE Durum = N'Ölü doğum' AND SonucTarihi >= @b AND SonucTarihi < @e");
            E(D, "Nakil giden / takipten çıkan", "SELECT COUNT(*) FROM Gebelik WHERE Durum IN (N'Nakil gitti', N'Takipten çıktı') AND SonucTarihi >= @b AND SonucTarihi < @e");

            const string L = "Lohusa izlemi";
            E(L, "Yapılan lohusa izlemi (toplam)", "SELECT COUNT(*) FROM LohusaIzlem WHERE Tarih >= @b AND Tarih < @e");
            for (int i = 4; i <= 6; i++)
                E(L, $"  {i}. izlem", $"SELECT COUNT(*) FROM LohusaIzlem WHERE Tarih >= @b AND Tarih < @e AND IzlemNo = {i}");
            E(L, "İzlenen lohusa (kişi)", "SELECT COUNT(DISTINCT GebelikId) FROM LohusaIzlem WHERE Tarih >= @b AND Tarih < @e");
            E(L, "Aile planlaması danışmanlığı verilen", "SELECT COUNT(*) FROM LohusaIzlem WHERE Tarih >= @b AND Tarih < @e AND ApDanismanligi = 1");
            E(L, "Depresyon şüphesiyle sevk", "SELECT COUNT(*) FROM LohusaIzlem WHERE Tarih >= @b AND Tarih < @e AND RuhSagligi LIKE N'Depresyon%'");

            foreach (var grup in new[] { "Bebek (0-11 ay)", "Çocuk (1-9 yaş)", "Ergen (10-18 yaş)" })
            {
                var g = grup.Replace("'", "''");
                E("Bebek-çocuk-ergen izlemi", $"{grup}: izlem", $"SELECT COUNT(*) FROM CocukIzlem c JOIN Kisi k ON k.Id = c.KisiId WHERE c.Tarih >= @b AND c.Tarih < @e AND {YasGrubu} = N'{g}'");
                E("Bebek-çocuk-ergen izlemi", $"{grup}: kişi", $"SELECT COUNT(DISTINCT c.KisiId) FROM CocukIzlem c JOIN Kisi k ON k.Id = c.KisiId WHERE c.Tarih >= @b AND c.Tarih < @e AND {YasGrubu} = N'{g}'");
            }
            const string T = "Tarama ve destekler";
            E(T, "Kalça taraması yapılan", "SELECT COUNT(*) FROM CocukIzlem WHERE Tarih >= @b AND Tarih < @e AND KalcaTaramasi IN (N'Normal', N'Şüpheli (sevk edildi)')");
            E(T, "  şüpheli / sevk", "SELECT COUNT(*) FROM CocukIzlem WHERE Tarih >= @b AND Tarih < @e AND KalcaTaramasi = N'Şüpheli (sevk edildi)'");
            E(T, "İşitme taraması yapılan", "SELECT COUNT(*) FROM CocukIzlem WHERE Tarih >= @b AND Tarih < @e AND IsitmeTaramasi IN (N'Normal', N'Şüpheli (sevk edildi)')");
            E(T, "Topuk kanı alınan / sorgulanan", "SELECT COUNT(*) FROM CocukIzlem WHERE Tarih >= @b AND Tarih < @e AND TopukKani = 1");
            E(T, "D vitamini verilen", "SELECT COUNT(*) FROM CocukIzlem WHERE Tarih >= @b AND Tarih < @e AND DVitamini = 1");
            E(T, "Demir desteği verilen", "SELECT COUNT(*) FROM CocukIzlem WHERE Tarih >= @b AND Tarih < @e AND DemirDestegi = 1");

            const string A = "Aile planlaması";
            E(A, "Toplam işlem", "SELECT COUNT(*) FROM ApKayit WHERE Tarih >= @b AND Tarih < @e");
            E(A, "Hizmet alan kişi", "SELECT COUNT(DISTINCT KisiId) FROM ApKayit WHERE Tarih >= @b AND Tarih < @e");
            foreach (var islem in Views.ApFormlari.Islemler)
                E(A, "  " + islem, $"SELECT COUNT(*) FROM ApKayit WHERE Tarih >= @b AND Tarih < @e AND Islem = N'{islem.Replace("'", "''")}'");

            const string Sv = "Sevk";
            E(Sv, "Yapılan sevk", "SELECT COUNT(*) FROM Sevk WHERE Tarih >= @b AND Tarih < @e");
            foreach (var bolum in Views.SevkFormlari.Bolumler)
                E(Sv, "  " + bolum, $"SELECT COUNT(*) FROM Sevk WHERE Tarih >= @b AND Tarih < @e AND Bolum = N'{bolum.Replace("'", "''")}'");
            E(Sv, "Dönüşü alınan (dönemde)", "SELECT COUNT(*) FROM Sevk WHERE DonusTarihi >= @b AND DonusTarihi < @e AND Durum = N'Döndü'");
            E(Sv, "Dönem sonunda dönüşü beklenen", "SELECT COUNT(*) FROM Sevk WHERE Tarih <= @s AND (DonusTarihi IS NULL OR DonusTarihi > @s) AND Durum IN (N'Dönüş bekleniyor', N'Döndü')");

            const string Eg = "Eğitim";
            E(Eg, "Eğitim faaliyeti", "SELECT COUNT(*) FROM Egitim WHERE Tarih >= @b AND Tarih < @e");
            E(Eg, "Katılımcı (kadın)", "SELECT ISNULL(SUM(KatilimciKadin), 0) FROM Egitim WHERE Tarih >= @b AND Tarih < @e");
            E(Eg, "Katılımcı (erkek)", "SELECT ISNULL(SUM(KatilimciErkek), 0) FROM Egitim WHERE Tarih >= @b AND Tarih < @e");
            return dt;
        }

        static DataTable T(string sql, DateTime bas, DateTime bit) => Db.Tablo(sql, ("@b", bas), ("@e", bit));

        public static DataTable ApYontem(DateTime bas, DateTime bit) => T(@"SELECT Yontem AS [Yöntem],
                SUM(CASE WHEN Islem = N'Yeni kabul' THEN 1 ELSE 0 END) AS [Yeni Kabul],
                SUM(CASE WHEN Islem LIKE N'Devam%' THEN 1 ELSE 0 END) AS [Devam],
                SUM(CASE WHEN Islem = N'Yöntem değişikliği' THEN 1 ELSE 0 END) AS [Yöntem Değişikliği],
                SUM(CASE WHEN Islem = N'Bırakma' THEN 1 ELSE 0 END) AS [Bırakma],
                SUM(CASE WHEN Islem = N'Yalnız danışmanlık' THEN 1 ELSE 0 END) AS [Danışmanlık],
                COUNT(*) AS [Toplam], COUNT(DISTINCT KisiId) AS [Kişi]
            FROM ApKayit WHERE Tarih >= @b AND Tarih < @e GROUP BY Yontem ORDER BY COUNT(*) DESC", bas, bit);

        public static DataTable Malzeme(DateTime bas, DateTime bit) => T(@"SELECT m.Ad AS [Malzeme], m.Birim,
                ISNULL(SUM(CASE WHEN h.Tarih < @b THEN CASE WHEN h.Tur = N'Çıkış' THEN -h.Miktar ELSE h.Miktar END END), 0) AS [Dönem Başı],
                ISNULL(SUM(CASE WHEN h.Tarih >= @b AND h.Tarih < @e AND h.Tur = N'Giriş' THEN h.Miktar END), 0) AS [Giriş],
                ISNULL(SUM(CASE WHEN h.Tarih >= @b AND h.Tarih < @e AND h.Tur = N'Çıkış' AND h.ApKayitId IS NOT NULL THEN h.Miktar END), 0) AS [Danışana Verilen],
                ISNULL(SUM(CASE WHEN h.Tarih >= @b AND h.Tarih < @e AND h.Tur = N'Çıkış' AND h.ApKayitId IS NULL THEN h.Miktar END), 0) AS [Diğer Çıkış],
                ISNULL(SUM(CASE WHEN h.Tarih >= @b AND h.Tarih < @e AND h.Tur = N'Sayım farkı' THEN h.Miktar END), 0) AS [Sayım Farkı],
                ISNULL(SUM(CASE WHEN h.Tarih < @e THEN CASE WHEN h.Tur = N'Çıkış' THEN -h.Miktar ELSE h.Miktar END END), 0) AS [Dönem Sonu]
            FROM Malzeme m LEFT JOIN MalzemeHareket h ON h.MalzemeId = m.Id
            GROUP BY m.Id, m.Ad, m.Birim ORDER BY m.Ad", bas, bit);

        public static DataTable EgitimKonu(DateTime bas, DateTime bit) => T(@"SELECT Konu, COUNT(*) AS [Eğitim Sayısı],
                SUM(KatilimciKadin) AS [Kadın], SUM(KatilimciErkek) AS [Erkek], SUM(KatilimciKadin + KatilimciErkek) AS [Toplam]
            FROM Egitim WHERE Tarih >= @b AND Tarih < @e GROUP BY Konu ORDER BY COUNT(*) DESC", bas, bit);

        public static DataTable Mahalle(DateTime bas, DateTime bit) => T(@"SELECT ISNULL(k.Mahalle, N'(belirtilmemiş)') AS [Mahalle],
                SUM(CASE WHEN x.Tur = 'G' THEN 1 ELSE 0 END) AS [Gebe İzlemi],
                SUM(CASE WHEN x.Tur = 'L' THEN 1 ELSE 0 END) AS [Lohusa İzlemi],
                SUM(CASE WHEN x.Tur = 'C' THEN 1 ELSE 0 END) AS [Bebek-Çocuk-Ergen İzlemi],
                SUM(CASE WHEN x.Tur = 'A' THEN 1 ELSE 0 END) AS [AP İşlemi],
                COUNT(*) AS [Toplam]
            FROM (
                SELECT 'G' AS Tur, g.KisiId FROM GebeIzlem i JOIN Gebelik g ON g.Id = i.GebelikId WHERE i.Tarih >= @b AND i.Tarih < @e
                UNION ALL SELECT 'L', g.KisiId FROM LohusaIzlem l JOIN Gebelik g ON g.Id = l.GebelikId WHERE l.Tarih >= @b AND l.Tarih < @e
                UNION ALL SELECT 'C', c.KisiId FROM CocukIzlem c WHERE c.Tarih >= @b AND c.Tarih < @e
                UNION ALL SELECT 'A', a.KisiId FROM ApKayit a WHERE a.Tarih >= @b AND a.Tarih < @e
            ) x JOIN Kisi k ON k.Id = x.KisiId
            GROUP BY ISNULL(k.Mahalle, N'(belirtilmemiş)') ORDER BY COUNT(*) DESC", bas, bit);

        public static DataTable Personel(DateTime bas, DateTime bit) => T(@"SELECT ISNULL(x.Yapan, N'(belirtilmemiş)') AS [Personel],
                SUM(CASE WHEN x.Tur = 'G' THEN 1 ELSE 0 END) AS [Gebe İzlemi],
                SUM(CASE WHEN x.Tur = 'L' THEN 1 ELSE 0 END) AS [Lohusa İzlemi],
                SUM(CASE WHEN x.Tur = 'C' THEN 1 ELSE 0 END) AS [Bebek-Çocuk-Ergen İzlemi],
                SUM(CASE WHEN x.Tur = 'A' THEN 1 ELSE 0 END) AS [AP İşlemi],
                SUM(CASE WHEN x.Tur = 'E' THEN 1 ELSE 0 END) AS [Eğitim],
                COUNT(*) AS [Toplam]
            FROM (
                SELECT 'G' AS Tur, Yapan FROM GebeIzlem WHERE Tarih >= @b AND Tarih < @e
                UNION ALL SELECT 'L', Yapan FROM LohusaIzlem WHERE Tarih >= @b AND Tarih < @e
                UNION ALL SELECT 'C', Yapan FROM CocukIzlem WHERE Tarih >= @b AND Tarih < @e
                UNION ALL SELECT 'A', Yapan FROM ApKayit WHERE Tarih >= @b AND Tarih < @e
                UNION ALL SELECT 'E', Egitimci FROM Egitim WHERE Tarih >= @b AND Tarih < @e
            ) x GROUP BY ISNULL(x.Yapan, N'(belirtilmemiş)') ORDER BY COUNT(*) DESC", bas, bit);

        // ---------------- Ayrıntı listeleri (Excel'in ek sayfaları)
        public static DataTable GebeIzlemListesi(DateTime bas, DateTime bit) => T(@"SELECT i.Tarih, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                i.IzlemNo AS [İzlem], CAST(DATEDIFF(day, g.SonAdetTarihi, i.Tarih) / 7 AS nvarchar(5)) + N'+' + CAST(DATEDIFF(day, g.SonAdetTarihi, i.Tarih) % 7 AS nvarchar(5)) AS [Hafta],
                i.Tansiyon, i.Hemoglobin, i.Kilo, i.TdAsi AS [Td], CASE WHEN g.Riskli = 1 THEN N'Riskli' ELSE N'' END AS [Risk], i.TehlikeIsareti AS [Tehlike İşareti], i.Yapan
            FROM GebeIzlem i JOIN Gebelik g ON g.Id = i.GebelikId JOIN Kisi k ON k.Id = g.KisiId
            WHERE i.Tarih >= @b AND i.Tarih < @e ORDER BY i.Tarih, k.Ad", bas, bit);

        public static DataTable DogumListesi(DateTime bas, DateTime bit) => T(@"SELECT g.SonucTarihi AS [Tarih], k.Ad + N' ' + k.Soyad AS [Anne], k.TcKimlikNo AS [TC Kimlik No],
                g.Durum, g.DogumSekli AS [Doğum Şekli], g.DogumYeri AS [Doğum Yeri], g.DogumHaftasi AS [Hafta], g.BebekSayisi AS [Bebek Sayısı]
            FROM Gebelik g JOIN Kisi k ON k.Id = g.KisiId
            WHERE g.Durum <> N'Devam ediyor' AND g.SonucTarihi >= @b AND g.SonucTarihi < @e ORDER BY g.SonucTarihi", bas, bit);

        public static DataTable LohusaIzlemListesi(DateTime bas, DateTime bit) => T(@"SELECT l.Tarih, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                l.IzlemNo AS [İzlem], DATEDIFF(day, g.SonucTarihi, l.Tarih) AS [Doğum Sonrası Gün], l.Tansiyon, l.Emzirme, l.RuhSagligi AS [Ruhsal Durum], l.Yapan
            FROM LohusaIzlem l JOIN Gebelik g ON g.Id = l.GebelikId JOIN Kisi k ON k.Id = g.KisiId
            WHERE l.Tarih >= @b AND l.Tarih < @e ORDER BY l.Tarih, k.Ad", bas, bit);

        public static DataTable CocukIzlemListesi(DateTime bas, DateTime bit) => T($@"SELECT c.Tarih, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                k.DogumTarihi AS [Doğum Tarihi], {YasGrubu} AS [Grup], c.IzlemAdi AS [İzlem], c.Kilo AS [Ağırlık kg], c.Boy AS [Boy cm], c.Beslenme, c.Yapan
            FROM CocukIzlem c JOIN Kisi k ON k.Id = c.KisiId
            WHERE c.Tarih >= @b AND c.Tarih < @e ORDER BY c.Tarih, k.Ad", bas, bit);

        public static DataTable ApListesi(DateTime bas, DateTime bit) => T(@"SELECT a.Tarih, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                a.Islem AS [İşlem], a.Yontem AS [Yöntem], m.Ad AS [Malzeme], a.Miktar, a.Yapan
            FROM ApKayit a JOIN Kisi k ON k.Id = a.KisiId LEFT JOIN Malzeme m ON m.Id = a.MalzemeId
            WHERE a.Tarih >= @b AND a.Tarih < @e ORDER BY a.Tarih, k.Ad", bas, bit);

        public static DataTable SevkListesi(DateTime bas, DateTime bit) => T(@"SELECT s.Tarih, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                s.Bolum AS [Bölüm], s.Neden, s.Kurum, s.Aciliyet, s.Durum, s.DonusTarihi AS [Dönüş Tarihi], s.Sonuc AS [Sonuç], s.Yapan AS [Sevk Eden]
            FROM Sevk s JOIN Kisi k ON k.Id = s.KisiId
            WHERE s.Tarih >= @b AND s.Tarih < @e ORDER BY s.Tarih, k.Ad", bas, bit);

        public static DataTable EgitimListesi(DateTime bas, DateTime bit) => T(@"SELECT Tarih, Konu, HedefGrup AS [Hedef Grup], Yer,
                KatilimciKadin AS [Kadın], KatilimciErkek AS [Erkek], KatilimciKadin + KatilimciErkek AS [Toplam], Egitimci AS [Eğitimci]
            FROM Egitim WHERE Tarih >= @b AND Tarih < @e ORDER BY Tarih", bas, bit);

        /// <summary>Dönem raporunun tamamını (özet + tablolar + ayrıntı listeleri) tek Excel dosyasına yazar.</summary>
        public static void ExcelPaketi(DateTime bas, DateTime bit, string donemAdi, string dosya, bool ayrinti)
        {
            var d = donemAdi.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            var sayfalar = new List<(DataTable, string, string, string[])>
            {
                (Ozet(bas, bit), "Özet", $"ÇEKÜS AYLIK FAALİYET RAPORU · {d}", null),
                (ApYontem(bas, bit), "AP Yöntem", $"AİLE PLANLAMASI YÖNTEM DAĞILIMI · {d}", new[] { "Yeni Kabul", "Devam", "Yöntem Değişikliği", "Bırakma", "Danışmanlık", "Toplam" }),
                (Malzeme(bas, bit), "Malzeme", $"MALZEME HAREKET TABLOSU · {d}", null),
                (EgitimKonu(bas, bit), "Eğitim Konu", $"EĞİTİM FAALİYETLERİ (KONU) · {d}", new[] { "Eğitim Sayısı", "Kadın", "Erkek", "Toplam" }),
                (Mahalle(bas, bit), "Mahalle", $"MAHALLEYE GÖRE HİZMET · {d}", new[] { "Gebe İzlemi", "Lohusa İzlemi", "Bebek-Çocuk-Ergen İzlemi", "AP İşlemi", "Toplam" }),
                (Personel(bas, bit), "Personel", $"PERSONELE GÖRE HİZMET · {d}", new[] { "Gebe İzlemi", "Lohusa İzlemi", "Bebek-Çocuk-Ergen İzlemi", "AP İşlemi", "Eğitim", "Toplam" }),
            };
            if (ayrinti)
            {
                sayfalar.Add((GebeIzlemListesi(bas, bit), "Gebe İzlemleri", $"GEBE İZLEM LİSTESİ · {d}", null));
                sayfalar.Add((DogumListesi(bas, bit), "Gebelik Sonuçları", $"GEBELİK SONUÇLARI · {d}", null));
                sayfalar.Add((LohusaIzlemListesi(bas, bit), "Lohusa İzlemleri", $"LOHUSA İZLEM LİSTESİ · {d}", null));
                sayfalar.Add((CocukIzlemListesi(bas, bit), "Çocuk İzlemleri", $"BEBEK-ÇOCUK-ERGEN İZLEM LİSTESİ · {d}", null));
                sayfalar.Add((ApListesi(bas, bit), "AP Kayıtları", $"AİLE PLANLAMASI KAYITLARI · {d}", null));
                sayfalar.Add((SevkListesi(bas, bit), "Sevkler", $"SEVK LİSTESİ · {d}", null));
                sayfalar.Add((EgitimListesi(bas, bit), "Eğitimler", $"EĞİTİM FAALİYETLERİ · {d}", new[] { "Kadın", "Erkek", "Toplam" }));
            }
            ExcelRapor.CokluAktar(sayfalar, dosya);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using Cekus.Data;

namespace Cekus.Services
{
    public static class AyAdlari
    {
        public static readonly string[] Liste =
            { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
        public static string Ad(int ay) => Liste[ay - 1];
    }

    /// <summary>Yaş, gebelik haftası ve benzeri tarih hesapları.</summary>
    public static class Hesap
    {
        static readonly CultureInfo Tr = new("tr-TR");

        /// <summary>Son adet tarihine göre gebelik haftası, ör. "24+3".</summary>
        public static string GebelikHaftasi(DateTime sat, DateTime tarih)
        {
            var g = (tarih.Date - sat.Date).Days;
            if (g < 0) return "";
            return $"{g / 7}+{g % 7}";
        }

        /// <summary>Naegele kuralı: SAT + 280 gün.</summary>
        public static DateTime TahminiDogum(DateTime sat) => sat.Date.AddDays(280);

        public static int TamYas(DateTime dogum, DateTime tarih)
        {
            int y = tarih.Year - dogum.Year;
            if (tarih.Date < dogum.Date.AddYears(y)) y--;
            return Math.Max(0, y);
        }

        /// <summary>Okunaklı yaş: "12 günlük", "5 aylık", "3 yaş 2 ay", "34 yaş".</summary>
        public static string YasYazi(DateTime? dogum, DateTime? tarih = null)
        {
            if (dogum == null) return "";
            var t = (tarih ?? DateTime.Today).Date;
            var d = dogum.Value.Date;
            if (t < d) return "";
            var gun = (t - d).Days;
            if (gun < 60) return $"{gun} günlük";
            int ay = (t.Year - d.Year) * 12 + t.Month - d.Month;
            if (t.Day < d.Day) ay--;
            if (ay < 24) return $"{ay} aylık";
            int yas = ay / 12;
            if (yas < 7 && ay % 12 > 0) return $"{yas} yaş {ay % 12} ay";
            return $"{yas} yaş";
        }

        /// <summary>Doğum tarihine göre izlem grubu: Bebek (0-11 ay), Çocuk (1-9 yaş), Ergen (10-18 yaş), Yetişkin.</summary>
        public static string Grup(DateTime? dogum, DateTime tarih)
        {
            if (dogum == null) return "";
            var gun = (tarih.Date - dogum.Value.Date).Days;
            if (gun < 365) return "Bebek";
            var yas = TamYas(dogum.Value, tarih);
            if (yas < 10) return "Çocuk";
            if (yas < 19) return "Ergen";
            return "Yetişkin";
        }

        /// <summary>"130/85" biçimindeki tansiyonu (büyük, küçük) olarak çözer.</summary>
        public static (int Buyuk, int Kucuk)? Tansiyon(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            var p = s.Replace(" ", "").Split('/', '-', '\\');
            if (p.Length != 2 || !int.TryParse(p[0], out var b) || !int.TryParse(p[1], out var k)) return null;
            // 13/8 gibi cmHg yazımlarını mmHg'ye çevir
            if (b < 30) b *= 10;
            if (k < 20) k *= 10;
            return (b, k);
        }

        public static bool TansiyonYuksek(string s)
        {
            var t = Tansiyon(s);
            var sinir = Tansiyon(AyarServisi.Al("YuksekTansiyon", "140/90")) ?? (140, 90);
            return t != null && (t.Value.Buyuk >= sinir.Buyuk || t.Value.Kucuk >= sinir.Kucuk);
        }

        public static decimal? Sayi(object o)
        {
            if (o == null || o is DBNull) return null;
            if (o is decimal d) return d;
            var s = o.ToString().Trim().Replace('.', ',');
            return decimal.TryParse(s, NumberStyles.Number, Tr, out var x) ? x : null;
        }
    }

    public class TakvimSatiri
    {
        public string Tur { get; set; }
        public int KisiId { get; set; }
        public int? GebelikId { get; set; }
        public string AdSoyad { get; set; }
        public string TcKimlikNo { get; set; }
        public string Telefon { get; set; }
        public string Mahalle { get; set; }
        public string Bilgi { get; set; }
        public string Izlem { get; set; }
        public int IzlemSira { get; set; }
        public DateTime Baslangic { get; set; }
        public DateTime Bitis { get; set; }
        public int KalanGun { get; set; }
        public string Durum { get; set; }
    }

    /// <summary>
    /// İzlem takvimini hesaplar: aktif gebeler (SAT'a göre), lohusalar ve bebek-çocuk-ergenler (doğum tarihine göre)
    /// için her izlem penceresinde kayıt var mı bakar; olmayanları "Süresi içinde", "Yaklaşan" veya "Kaçırıldı" olarak listeler.
    /// </summary>
    public static class TakvimServisi
    {
        public const string SuresiIcinde = "Süresi içinde";
        public const string Yaklasan = "Yaklaşan";
        public const string Kacirildi = "Kaçırıldı";
        public const string DogumBilgisiYok = "Doğum bilgisi bekleniyor";

        sealed class Pencere
        {
            public string Tur; public int Sira; public string Ad; public int Bas; public int Bit;
        }

        static List<Pencere> Pencereler()
        {
            return Db.Tablo("SELECT Tur, Sira, Ad, BaslangicGun, BitisGun FROM IzlemTakvimi WHERE Takip=1 ORDER BY Tur, Sira").Rows.Cast<DataRow>()
                .Select(r => new Pencere
                {
                    Tur = (string)r["Tur"], Sira = (int)r["Sira"], Ad = (string)r["Ad"],
                    Bas = (int)r["BaslangicGun"], Bit = (int)r["BitisGun"]
                }).ToList();
        }

        static Dictionary<int, List<DateTime>> Tarihler(string sql, string anahtar)
        {
            var d = new Dictionary<int, List<DateTime>>();
            foreach (DataRow r in Db.Tablo(sql).Rows)
            {
                var k = (int)r[anahtar];
                if (!d.TryGetValue(k, out var l)) d[k] = l = new List<DateTime>();
                l.Add(((DateTime)r["Tarih"]).Date);
            }
            return d;
        }

        static string DurumBul(DateTime bugun, DateTime bas, DateTime bit, int yaklasan)
        {
            if (bugun > bit) return Kacirildi;
            if (bugun >= bas) return SuresiIcinde;
            if ((bas - bugun).Days <= yaklasan) return Yaklasan;
            return null;
        }

        public static List<TakvimSatiri> Hesapla(DateTime? tarih = null)
        {
            var bugun = (tarih ?? DateTime.Today).Date;
            int yaklasan = (int)AyarServisi.Sayi("YaklasanGun", 14);
            int kacirilan = (int)AyarServisi.Sayi("KacirilanGun", 60);
            var altSinir = bugun.AddDays(-kacirilan);
            var pencereler = Pencereler();
            var liste = new List<TakvimSatiri>();

            // ---------------- Gebeler
            var gebeIzlem = Tarihler("SELECT GebelikId, Tarih FROM GebeIzlem", "GebelikId");
            var gebeler = Db.Tablo(@"SELECT g.Id, g.KisiId, g.SonAdetTarihi, g.TahminiDogumTarihi, g.Riskli,
                    k.Ad + N' ' + k.Soyad AS AdSoyad, k.TcKimlikNo, k.Telefon, k.Mahalle
                FROM Gebelik g JOIN Kisi k ON k.Id = g.KisiId
                WHERE g.Durum = N'Devam ediyor' AND k.Aktif = 1");
            foreach (DataRow r in gebeler.Rows)
            {
                var gid = (int)r["Id"];
                var sat = ((DateTime)r["SonAdetTarihi"]).Date;
                var tdt = ((DateTime)r["TahminiDogumTarihi"]).Date;
                gebeIzlem.TryGetValue(gid, out var yapilan);
                string bilgi = $"{Hesap.GebelikHaftasi(sat, bugun)}. hafta" + ((bool)r["Riskli"] ? " · RİSKLİ" : "");
                foreach (var p in pencereler.Where(x => x.Tur == "Gebe"))
                    Ekle(liste, r, "Gebe", gid, bilgi, p, sat, yapilan, bugun, altSinir, yaklasan);
                if (bugun > tdt.AddDays(14))
                    liste.Add(Satir(r, "Gebe", gid, bilgi, "Doğum / sonuç bilgisi girilmedi", 99, tdt, tdt.AddDays(14), bugun, DogumBilgisiYok));
            }

            // ---------------- Lohusalar (doğumdan sonraki ilk 60 gün)
            var lohusaIzlem = Tarihler("SELECT GebelikId, Tarih FROM LohusaIzlem", "GebelikId");
            var lohusalar = Db.Tablo(@"SELECT g.Id, g.KisiId, g.SonucTarihi, g.DogumSekli,
                    k.Ad + N' ' + k.Soyad AS AdSoyad, k.TcKimlikNo, k.Telefon, k.Mahalle
                FROM Gebelik g JOIN Kisi k ON k.Id = g.KisiId
                WHERE g.Durum = N'Doğum yaptı' AND g.SonucTarihi IS NOT NULL AND g.SonucTarihi >= @t AND k.Aktif = 1",
                ("@t", bugun.AddDays(-60)));
            foreach (DataRow r in lohusalar.Rows)
            {
                var gid = (int)r["Id"];
                var dogum = ((DateTime)r["SonucTarihi"]).Date;
                lohusaIzlem.TryGetValue(gid, out var yapilan);
                var bilgi = $"Doğum: {dogum:dd.MM.yyyy} ({(bugun - dogum).Days}. gün)" + (r["DogumSekli"] is string ds ? " · " + ds : "");
                foreach (var p in pencereler.Where(x => x.Tur == "Lohusa"))
                    Ekle(liste, r, "Lohusa", gid, bilgi, p, dogum, yapilan, bugun, altSinir, yaklasan);
            }

            // ---------------- Bebek / çocuk / ergen (19 yaşından küçükler)
            var cocukIzlem = Tarihler("SELECT KisiId, Tarih FROM CocukIzlem", "KisiId");
            var cocuklar = Db.Tablo(@"SELECT k.Id AS KisiId, k.DogumTarihi, k.Ad + N' ' + k.Soyad AS AdSoyad, k.TcKimlikNo, k.Telefon, k.Mahalle,
                    a.Ad + N' ' + a.Soyad AS Anne
                FROM Kisi k LEFT JOIN Kisi a ON a.Id = k.AnneKisiId
                WHERE k.Aktif = 1 AND k.DogumTarihi IS NOT NULL AND k.DogumTarihi > @t",
                ("@t", bugun.AddYears(-19)));
            foreach (DataRow r in cocuklar.Rows)
            {
                var kid = (int)r["KisiId"];
                var dogum = ((DateTime)r["DogumTarihi"]).Date;
                cocukIzlem.TryGetValue(kid, out var yapilan);
                var bilgi = Hesap.YasYazi(dogum, bugun) + (r["Anne"] is string anne ? " · Anne: " + anne : "");
                foreach (var p in pencereler.Where(x => x.Tur == "Bebek" || x.Tur == "Çocuk" || x.Tur == "Ergen"))
                    Ekle(liste, r, p.Tur, null, bilgi, p, dogum, yapilan, bugun, altSinir, yaklasan);
            }

            return liste
                .OrderBy(x => x.Durum == Kacirildi ? 2 : x.Durum == Yaklasan ? 1 : 0)
                .ThenBy(x => x.Durum == Kacirildi ? -x.KalanGun : x.KalanGun)
                .ToList();
        }

        static void Ekle(List<TakvimSatiri> liste, DataRow r, string tur, int? gebelikId, string bilgi, Pencere p,
            DateTime referans, List<DateTime> yapilan, DateTime bugun, DateTime altSinir, int yaklasan)
        {
            var bas = referans.AddDays(p.Bas);
            var bit = referans.AddDays(p.Bit);
            if (bit < altSinir) return;
            if (yapilan != null && yapilan.Any(t => t >= bas && t <= bit)) return;
            var durum = DurumBul(bugun, bas, bit, yaklasan);
            if (durum == null) return;
            liste.Add(Satir(r, tur, gebelikId, bilgi, p.Ad, p.Sira, bas, bit, bugun, durum));
        }

        static TakvimSatiri Satir(DataRow r, string tur, int? gebelikId, string bilgi, string izlem, int sira,
            DateTime bas, DateTime bit, DateTime bugun, string durum) => new()
        {
            Tur = tur,
            KisiId = (int)r["KisiId"],
            GebelikId = gebelikId,
            AdSoyad = r["AdSoyad"] as string,
            TcKimlikNo = r["TcKimlikNo"] as string,
            Telefon = r["Telefon"] as string,
            Mahalle = r["Mahalle"] as string,
            Bilgi = bilgi,
            Izlem = izlem,
            IzlemSira = sira,
            Baslangic = bas,
            Bitis = bit,
            KalanGun = (bit - bugun).Days,
            Durum = durum
        };

        /// <summary>Verilen tarihin hangi izlem penceresine düştüğünü bulur (izlem formunda öneri için).</summary>
        public static (int Sira, string Ad)? PencereBul(string tur, DateTime referans, DateTime tarih)
        {
            var gun = (tarih.Date - referans.Date).Days;
            var turler = tur == "Çocuk" ? new[] { "Bebek", "Çocuk", "Ergen" } : new[] { tur };
            var dt = Db.Tablo("SELECT Tur, Sira, Ad, BaslangicGun, BitisGun FROM IzlemTakvimi ORDER BY Sira");
            foreach (DataRow r in dt.Rows)
                if (turler.Contains((string)r["Tur"]) && gun >= (int)r["BaslangicGun"] && gun <= (int)r["BitisGun"])
                    return ((int)r["Sira"], (string)r["Ad"]);
            return null;
        }
    }
}

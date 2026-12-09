using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using ClosedXML.Excel;
using Cekus.Data;
using Microsoft.Data.SqlClient;

namespace Cekus.Services
{
    /// <summary>Önizlemede gösterilen, aktarıma hazırlanmış bir satır.</summary>
    public class AktarimSatiri
    {
        public OkunanSatir Kaynak { get; set; }
        public string AdSoyad { get; set; }
        public string Bilgi { get; set; }
        public string Hata { get; set; }
        public bool Gecerli => Hata == null;
    }

    /// <summary>Bir aktarım türü: hangi başlıkları tanır, satırı nasıl doğrular ve veritabanına nasıl yazar.</summary>
    public abstract class AktarimTuru
    {
        static readonly System.Globalization.CultureInfo Tr = new("tr-TR");
        public abstract string Ad { get; }
        public abstract string Aciklama { get; }
        public abstract string[] SablonBasliklari { get; }
        protected abstract Dictionary<string, string> OzelBasliklar { get; }

        /// <summary>Satırı denetler; hata yoksa önizleme bilgisi döner.</summary>
        public abstract AktarimSatiri Hazirla(OkunanSatir s);

        /// <summary>Satırı yazar. Dönüş: null = eklendi, metin = atlanma nedeni.</summary>
        public abstract string Yaz(SqlConnection c, SqlTransaction tx, OkunanSatir s);

        // --------------------------------------------------------------- ortak: kişi sütunları
        static readonly Dictionary<string, string> KisiBasliklari = new()
        {
            ["tc"] = "TcKimlikNo", ["tckimlikno"] = "TcKimlikNo", ["tckimlik"] = "TcKimlikNo", ["kimlikno"] = "TcKimlikNo", ["tcno"] = "TcKimlikNo",
            ["ykn"] = "TcKimlikNo", ["tckn"] = "TcKimlikNo", ["kimliknumarasi"] = "TcKimlikNo", ["tckimliknumarasi"] = "TcKimlikNo",
            ["ad"] = "Ad", ["adi"] = "Ad", ["isim"] = "Ad", ["ismi"] = "Ad",
            ["soyad"] = "Soyad", ["soyadi"] = "Soyad",
            ["adsoyad"] = "AdSoyad", ["adisoyadi"] = "AdSoyad", ["adsoyadi"] = "AdSoyad", ["hastaadi"] = "AdSoyad", ["hastaadisoyadi"] = "AdSoyad",
            ["kisi"] = "AdSoyad", ["danisan"] = "AdSoyad",
            ["dogumtarihi"] = "DogumTarihi", ["dtarihi"] = "DogumTarihi", ["dogumt"] = "DogumTarihi", ["dt"] = "DogumTarihi",
            ["cinsiyet"] = "Cinsiyet", ["cinsiyeti"] = "Cinsiyet",
            ["telefon"] = "Telefon", ["tel"] = "Telefon", ["gsm"] = "Telefon", ["ceptelefonu"] = "Telefon", ["telefonno"] = "Telefon", ["iletisim"] = "Telefon",
            ["mahalle"] = "Mahalle", ["mahallesi"] = "Mahalle",
            ["adres"] = "Adres", ["adresi"] = "Adres",
            ["ailehekimligi"] = "AileHekimligi", ["asm"] = "AileHekimligi", ["ailehekimi"] = "AileHekimligi", ["birim"] = "AileHekimligi", ["ahb"] = "AileHekimligi",
            ["uyruk"] = "Uyruk", ["uyrugu"] = "Uyruk",
        };

        public Dictionary<string, string> Basliklar
        {
            get
            {
                var d = new Dictionary<string, string>(KisiBasliklari);
                foreach (var kv in OzelBasliklar) d[kv.Key] = kv.Value;
                return d;
            }
        }

        protected static (string Ad, string Soyad) AdBol(OkunanSatir s)
        {
            string ad = s["Ad"].Trim(), soyad = s["Soyad"].Trim();
            if ((ad == "" || soyad == "") && s["AdSoyad"].Trim() is var tam && tam != "")
            {
                var i = tam.LastIndexOf(' ');
                if (i > 0) { ad = tam.Substring(0, i).Trim(); soyad = tam.Substring(i + 1).Trim(); }
            }
            var tr = Tr;
            return (ad == "" ? "" : tr.TextInfo.ToTitleCase(ad.ToLower(tr)), soyad.ToUpper(tr));
        }

        /// <summary>Kişi sütunlarını denetler; hata metni ya da null.</summary>
        protected static string KisiDenetle(OkunanSatir s, out string adSoyad)
        {
            var (ad, soyad) = AdBol(s);
            adSoyad = $"{ad} {soyad}".Trim();
            var tc = TabloOkuyucu.Rakam(s["TcKimlikNo"]);
            if (tc == "" && (ad == "" || soyad == "")) return "Ad-soyad ya da T.C. kimlik no yok";
            if (tc != "" && !TcKimlik.Gecerli(tc)) return $"Kimlik no geçersiz ({tc})";
            if (s["DogumTarihi"] != "" && TabloOkuyucu.Tarih(s["DogumTarihi"]) == null) return $"Doğum tarihi anlaşılamadı ({s["DogumTarihi"]})";
            return null;
        }

        /// <summary>Kişiyi (aynı işlem içinde) bulur, yoksa oluşturur. Kimlik no varsa ona, yoksa ad+soyad+doğum tarihine göre eşleşir.</summary>
        protected static int? KisiBulYaDaEkle(SqlConnection c, SqlTransaction tx, OkunanSatir s, string varsayilanCinsiyet, out bool yeni, bool ekle = true)
        {
            yeni = false;
            var tc = TabloOkuyucu.Rakam(s["TcKimlikNo"]);
            var (ad, soyad) = AdBol(s);
            var dogum = TabloOkuyucu.Tarih(s["DogumTarihi"]);
            object id = null;
            if (tc != "") id = Db.Deger(c, tx, "SELECT Id FROM Kisi WHERE TcKimlikNo=@t", ("@t", tc));
            if (id == null && ad != "" && soyad != "")
                id = dogum != null
                    ? Db.Deger(c, tx, "SELECT TOP 1 Id FROM Kisi WHERE Ad=@a AND Soyad=@s AND DogumTarihi=@d", ("@a", ad), ("@s", soyad), ("@d", dogum))
                    : tc == "" ? Db.Deger(c, tx, "SELECT CASE WHEN COUNT(*)=1 THEN MIN(Id) END FROM Kisi WHERE Ad=@a AND Soyad=@s", ("@a", ad), ("@s", soyad)) : null;
            if (id != null)
            {
                // eksik bilgileri tamamla (var olanın üzerine yazma)
                Db.Calistir(c, tx, @"UPDATE Kisi SET
                        DogumTarihi = ISNULL(DogumTarihi, @d), Telefon = ISNULL(Telefon, @tel), Mahalle = ISNULL(Mahalle, @m),
                        Adres = ISNULL(Adres, @adr), AileHekimligi = ISNULL(AileHekimligi, @ah), TcKimlikNo = ISNULL(TcKimlikNo, @tc)
                    WHERE Id=@i",
                    ("@d", dogum), ("@tel", TabloOkuyucu.Kisalt(Telefon(s), 20)), ("@m", TabloOkuyucu.Kisalt(s["Mahalle"], 100)),
                    ("@adr", TabloOkuyucu.Kisalt(s["Adres"], 300)), ("@ah", TabloOkuyucu.Kisalt(s["AileHekimligi"], 150)),
                    ("@tc", tc == "" || Db.Deger(c, tx, "SELECT Id FROM Kisi WHERE TcKimlikNo=@t", ("@t", tc)) != null ? null : tc), ("@i", id));
                return (int)id;
            }
            if (!ekle || ad == "" || soyad == "") return null;
            var cins = TabloOkuyucu.Normal(s["Cinsiyet"]);
            string cinsiyet = cins.StartsWith("k") || cins == "f" || cins.StartsWith("bayan") ? "Kadın"
                            : cins.StartsWith("e") || cins == "m" || cins == "bay" ? "Erkek" : varsayilanCinsiyet;
            yeni = true;
            return Db.Kaydet(c, tx, "Kisi", null, new Dictionary<string, object>
            {
                ["TcKimlikNo"] = tc == "" ? null : tc,
                ["Ad"] = TabloOkuyucu.Kisalt(ad, 50),
                ["Soyad"] = TabloOkuyucu.Kisalt(soyad, 50),
                ["DogumTarihi"] = dogum > DateTime.Today ? null : dogum,
                ["Cinsiyet"] = cinsiyet,
                ["Telefon"] = TabloOkuyucu.Kisalt(Telefon(s), 20),
                ["Mahalle"] = TabloOkuyucu.Kisalt(s["Mahalle"], 100),
                ["Adres"] = TabloOkuyucu.Kisalt(s["Adres"], 300),
                ["AileHekimligi"] = TabloOkuyucu.Kisalt(s["AileHekimligi"], 150),
                ["Uyruk"] = TabloOkuyucu.Kisalt(s["Uyruk"], 30) ?? "T.C.",
                ["KayitEden"] = Oturum.KullaniciAdi,
                ["Notlar"] = "Toplu aktarımla eklendi",
            });
        }

        static string Telefon(OkunanSatir s) => new(s["Telefon"].Where(ch => char.IsDigit(ch) || ch == '+').ToArray());

        public void SablonYaz(string dosya)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Aktarım");
            for (int i = 0; i < SablonBasliklari.Length; i++) ws.Cell(1, i + 1).Value = SablonBasliklari[i];
            var r = ws.Range(1, 1, 1, SablonBasliklari.Length);
            r.Style.Font.Bold = true;
            r.Style.Fill.BackgroundColor = XLColor.FromHtml("#DDEBF7");
            ws.Columns().AdjustToContents();
            ws.Cell(3, 1).Value = "Tarihleri gg.aa.yyyy yazın. Kimlik no yoksa ad, soyad ve doğum tarihi yeterlidir. Bu satırı silebilirsiniz.";
            ws.Cell(3, 1).Style.Font.Italic = true;
            ws.Cell(3, 1).Style.Font.FontColor = XLColor.Gray;
            wb.SaveAs(dosya);
        }

        public static readonly AktarimTuru[] Hepsi = { new DanisanAktarimi(), new GebeAktarimi(), new GebeIzlemAktarimi(), new CocukIzlemAktarimi(), new ApAktarimi() };
    }

    // =====================================================================
    public class DanisanAktarimi : AktarimTuru
    {
        public override string Ad => "Danışan listesi";
        public override string Aciklama => "Kişi kayıtları (T.C., ad-soyad, doğum tarihi, telefon, adres...). Kayıtlı kişiler atlanır, eksik bilgileri tamamlanır.";
        public override string[] SablonBasliklari => new[] { "T.C. Kimlik No", "Ad", "Soyad", "Doğum Tarihi", "Cinsiyet", "Telefon", "Mahalle", "Adres", "Aile Hekimliği", "Uyruk" };
        protected override Dictionary<string, string> OzelBasliklar => new();

        public override AktarimSatiri Hazirla(OkunanSatir s)
        {
            var h = KisiDenetle(s, out var ad);
            if (h == null && AdBol(s).Ad == "") h = "Ad-soyad yok (yeni kişi için gerekli)";
            return new AktarimSatiri { Kaynak = s, AdSoyad = ad, Bilgi = $"{s["DogumTarihi"]} {s["Telefon"]}".Trim(), Hata = h };
        }

        public override string Yaz(SqlConnection c, SqlTransaction tx, OkunanSatir s)
        {
            KisiBulYaDaEkle(c, tx, s, null, out var yeni);
            return yeni ? null : "Zaten kayıtlı (eksik bilgileri tamamlandı)";
        }
    }

    // =====================================================================
    public class GebeAktarimi : AktarimTuru
    {
        public override string Ad => "Gebe listesi";
        public override string Aciklama => "Kişi + gebelik kaydı (SAT veya tahmini doğum tarihi gerekli). Devam eden gebeliği olan kişiye ikinci gebelik açılmaz.";
        public override string[] SablonBasliklari => new[] { "T.C. Kimlik No", "Ad", "Soyad", "Doğum Tarihi", "Telefon", "Mahalle", "SAT", "TDT", "Gravida", "Parite", "Abortus", "Yaşayan Çocuk", "Kan Grubu", "Riskli", "Risk Nedeni" };
        protected override Dictionary<string, string> OzelBasliklar => new()
        {
            ["sat"] = "SAT", ["sonadettarihi"] = "SAT", ["sonadet"] = "SAT", ["sonadettar"] = "SAT",
            ["tdt"] = "TDT", ["tahminidogumtarihi"] = "TDT", ["tahminidogum"] = "TDT", ["beklenendogumtarihi"] = "TDT", ["edd"] = "TDT",
            ["gravida"] = "Gravida", ["g"] = "Gravida", ["gebeliksayisi"] = "Gravida",
            ["parite"] = "Parite", ["p"] = "Parite", ["dogumsayisi"] = "Parite",
            ["abortus"] = "Abortus", ["a"] = "Abortus", ["dusuksayisi"] = "Abortus",
            ["yasayancocuk"] = "YasayanCocuk", ["yasayan"] = "YasayanCocuk", ["y"] = "YasayanCocuk",
            ["kangrubu"] = "KanGrubu", ["kan"] = "KanGrubu",
            ["riskli"] = "Riskli", ["risk"] = "Riskli", ["riskdurumu"] = "Riskli", ["riskligebe"] = "Riskli",
            ["risknedeni"] = "RiskNedeni", ["riskfaktoru"] = "RiskNedeni", ["riskfaktorleri"] = "RiskNedeni",
        };

        static DateTime? Sat(OkunanSatir s)
        {
            var sat = TabloOkuyucu.Tarih(s["SAT"]);
            if (sat == null && TabloOkuyucu.Tarih(s["TDT"]) is DateTime tdt) sat = tdt.AddDays(-280);
            return sat;
        }

        public override AktarimSatiri Hazirla(OkunanSatir s)
        {
            var h = KisiDenetle(s, out var ad);
            var sat = Sat(s);
            if (h == null && sat == null) h = "SAT / tahmini doğum tarihi yok veya anlaşılamadı";
            if (h == null && sat > DateTime.Today) h = "SAT bugünden ileri";
            return new AktarimSatiri { Kaynak = s, AdSoyad = ad, Hata = h,
                Bilgi = sat == null ? "" : $"SAT {sat:dd.MM.yyyy} · {Hesap.GebelikHaftasi(sat.Value, DateTime.Today)}. hafta" + (TabloOkuyucu.Evet(s["Riskli"]) ? " · riskli" : "") };
        }

        public override string Yaz(SqlConnection c, SqlTransaction tx, OkunanSatir s)
        {
            var kid = KisiBulYaDaEkle(c, tx, s, "Kadın", out _);
            if (kid == null) return "Kişi bulunamadı / eklenemedi";
            var sat = Sat(s).Value;
            var devam = Db.Tablo(c, tx, "SELECT Id, SonAdetTarihi FROM Gebelik WHERE KisiId=@k AND Durum=N'Devam ediyor'", ("@k", kid));
            if (devam.Rows.Count > 0)
            {
                var eskiSat = (DateTime)devam.Rows[0]["SonAdetTarihi"];
                return Math.Abs((eskiSat - sat).Days) <= 21 ? "Bu gebelik zaten kayıtlı" : $"Devam eden başka gebelik kaydı var (SAT {eskiSat:dd.MM.yyyy})";
            }
            var tdt = TabloOkuyucu.Tarih(s["TDT"]) ?? Hesap.TahminiDogum(sat);
            Db.Kaydet(c, tx, "Gebelik", null, new Dictionary<string, object>
            {
                ["KisiId"] = kid, ["SonAdetTarihi"] = sat, ["TahminiDogumTarihi"] = tdt,
                ["Gravida"] = TabloOkuyucu.Tam(s["Gravida"]), ["Parite"] = TabloOkuyucu.Tam(s["Parite"]),
                ["Abortus"] = TabloOkuyucu.Tam(s["Abortus"]), ["YasayanCocuk"] = TabloOkuyucu.Tam(s["YasayanCocuk"]),
                ["KanGrubu"] = TabloOkuyucu.Kisalt(s["KanGrubu"], 10),
                ["Riskli"] = TabloOkuyucu.Evet(s["Riskli"]) || s["RiskNedeni"].Trim() != "",
                ["RiskNedeni"] = TabloOkuyucu.Kisalt(s["RiskNedeni"], 400),
                ["Notlar"] = "Toplu aktarımla eklendi", ["KayitEden"] = Oturum.KullaniciAdi,
            });
            return null;
        }
    }

    // =====================================================================
    public class GebeIzlemAktarimi : AktarimTuru
    {
        public override string Ad => "Gebe izlem listesi";
        public override string Aciklama => "Gebe izlemleri. Kişinin o tarihi kapsayan gebeliği bulunur; yoksa ve satırda SAT varsa gebelik de açılır. Aynı gün izlemi olanlar atlanır.";
        public override string[] SablonBasliklari => new[] { "T.C. Kimlik No", "Ad", "Soyad", "Doğum Tarihi", "SAT", "İzlem Tarihi", "İzlem No", "Kilo", "Tansiyon", "Hemoglobin", "Td Aşısı", "Yapan" };
        protected override Dictionary<string, string> OzelBasliklar => new()
        {
            ["sat"] = "SAT", ["sonadettarihi"] = "SAT", ["sonadet"] = "SAT",
            ["izlemtarihi"] = "Tarih", ["tarih"] = "Tarih", ["muayenetarihi"] = "Tarih", ["islemtarihi"] = "Tarih", ["ziyarettarihi"] = "Tarih", ["izlemtar"] = "Tarih",
            ["izlemno"] = "IzlemNo", ["kacinciizlem"] = "IzlemNo", ["izlemsirasi"] = "IzlemNo", ["izlem"] = "IzlemNo", ["izlemsayisi"] = "IzlemNo",
            ["kilo"] = "Kilo", ["agirlik"] = "Kilo", ["kg"] = "Kilo", ["agirlikkg"] = "Kilo",
            ["tansiyon"] = "Tansiyon", ["ta"] = "Tansiyon", ["kanbasinci"] = "Tansiyon",
            ["hb"] = "Hemoglobin", ["hemoglobin"] = "Hemoglobin", ["hgb"] = "Hemoglobin",
            ["td"] = "TdAsi", ["tdasi"] = "TdAsi", ["tdasisi"] = "TdAsi",
            ["yapan"] = "Yapan", ["izlemiyapan"] = "Yapan", ["personel"] = "Yapan", ["ebe"] = "Yapan",
        };

        public override AktarimSatiri Hazirla(OkunanSatir s)
        {
            var h = KisiDenetle(s, out var ad);
            var t = TabloOkuyucu.Tarih(s["Tarih"]);
            if (h == null && t == null) h = "İzlem tarihi yok veya anlaşılamadı";
            if (h == null && t > DateTime.Today) h = "İzlem tarihi bugünden ileri";
            if (h == null && s["Tansiyon"] != "" && Hesap.Tansiyon(s["Tansiyon"]) == null) h = $"Tansiyon anlaşılamadı ({s["Tansiyon"]})";
            return new AktarimSatiri { Kaynak = s, AdSoyad = ad, Hata = h, Bilgi = $"{t:dd.MM.yyyy} {s["IzlemNo"]}. izlem {s["Tansiyon"]}".Trim() };
        }

        public override string Yaz(SqlConnection c, SqlTransaction tx, OkunanSatir s)
        {
            var t = TabloOkuyucu.Tarih(s["Tarih"]).Value;
            var satSatir = TabloOkuyucu.Tarih(s["SAT"]);
            var kid = KisiBulYaDaEkle(c, tx, s, "Kadın", out _, ekle: satSatir != null);
            if (kid == null) return "Kişi kayıtlı değil (önce gebe listesini aktarın ya da satıra SAT ekleyin)";
            var gid = Db.Deger(c, tx, @"SELECT TOP 1 Id FROM Gebelik WHERE KisiId=@k AND SonAdetTarihi <= @t AND DATEADD(day, 310, SonAdetTarihi) >= @t
                                        ORDER BY SonAdetTarihi DESC", ("@k", kid), ("@t", t));
            if (gid == null)
            {
                if (satSatir == null || satSatir > t) return "Bu tarihi kapsayan gebelik kaydı yok (satıra SAT ekleyin)";
                var devam = Db.Deger(c, tx, "SELECT Id FROM Gebelik WHERE KisiId=@k AND Durum=N'Devam ediyor'", ("@k", kid));
                if (devam != null) return "Devam eden başka gebelik var; SAT'ı kontrol edin";
                gid = Db.Kaydet(c, tx, "Gebelik", null, new Dictionary<string, object>
                {
                    ["KisiId"] = kid, ["SonAdetTarihi"] = satSatir, ["TahminiDogumTarihi"] = Hesap.TahminiDogum(satSatir.Value),
                    ["Notlar"] = "Toplu aktarımla eklendi", ["KayitEden"] = Oturum.KullaniciAdi,
                });
            }
            if (Convert.ToInt32(Db.Deger(c, tx, "SELECT COUNT(*) FROM GebeIzlem WHERE GebelikId=@g AND Tarih=@t", ("@g", gid), ("@t", t))) > 0)
                return "Bu tarihte izlem zaten kayıtlı";
            var sat = (DateTime)Db.Deger(c, tx, "SELECT SonAdetTarihi FROM Gebelik WHERE Id=@g", ("@g", gid));
            var no = TabloOkuyucu.Tam(s["IzlemNo"]) ?? TakvimServisi.PencereBul("Gebe", sat, t)?.Sira;
            var td = TabloOkuyucu.Normal(s["TdAsi"]);
            Db.Kaydet(c, tx, "GebeIzlem", null, new Dictionary<string, object>
            {
                ["GebelikId"] = gid, ["Tarih"] = t, ["IzlemNo"] = no,
                ["Kilo"] = TabloOkuyucu.Sayi(s["Kilo"]), ["Tansiyon"] = TabloOkuyucu.Kisalt(s["Tansiyon"], 10),
                ["Hemoglobin"] = TabloOkuyucu.Sayi(s["Hemoglobin"]),
                ["TdAsi"] = td.StartsWith("td") ? TabloOkuyucu.Kisalt("Td" + td.Substring(2), 10) : null,
                ["Yapan"] = TabloOkuyucu.Kisalt(s["Yapan"], 100), ["Notlar"] = "Toplu aktarımla eklendi", ["KayitEden"] = Oturum.KullaniciAdi,
            });
            return null;
        }
    }

    // =====================================================================
    public class CocukIzlemAktarimi : AktarimTuru
    {
        public override string Ad => "Bebek / çocuk / ergen izlem listesi";
        public override string Aciklama => "İzlemler (tarih, kilo, boy, baş çevresi...). Kişi yoksa eklenir (doğum tarihi gerekli). Aynı gün izlemi olanlar atlanır.";
        public override string[] SablonBasliklari => new[] { "T.C. Kimlik No", "Ad", "Soyad", "Doğum Tarihi", "Cinsiyet", "Telefon", "İzlem Tarihi", "Kilo", "Boy", "Baş Çevresi", "Beslenme", "Yapan" };
        protected override Dictionary<string, string> OzelBasliklar => new()
        {
            ["izlemtarihi"] = "Tarih", ["tarih"] = "Tarih", ["muayenetarihi"] = "Tarih", ["islemtarihi"] = "Tarih", ["ziyarettarihi"] = "Tarih",
            ["izlem"] = "IzlemAdi", ["izlemadi"] = "IzlemAdi", ["izlemdonemi"] = "IzlemAdi",
            ["kilo"] = "Kilo", ["agirlik"] = "Kilo", ["kg"] = "Kilo", ["agirlikkg"] = "Kilo", ["agirlikgr"] = "Kilo", ["kilogr"] = "Kilo",
            ["boy"] = "Boy", ["boycm"] = "Boy", ["boyu"] = "Boy", ["boyuzunlugu"] = "Boy",
            ["bascevresi"] = "BasCevresi", ["bc"] = "BasCevresi", ["bascevresicm"] = "BasCevresi",
            ["beslenme"] = "Beslenme", ["beslenmesekli"] = "Beslenme",
            ["yapan"] = "Yapan", ["izlemiyapan"] = "Yapan", ["personel"] = "Yapan",
        };

        public override AktarimSatiri Hazirla(OkunanSatir s)
        {
            var h = KisiDenetle(s, out var ad);
            var t = TabloOkuyucu.Tarih(s["Tarih"]);
            if (h == null && t == null) h = "İzlem tarihi yok veya anlaşılamadı";
            if (h == null && t > DateTime.Today) h = "İzlem tarihi bugünden ileri";
            if (h == null && TabloOkuyucu.Tarih(s["DogumTarihi"]) is DateTime d && t < d) h = "İzlem tarihi doğumdan önce";
            return new AktarimSatiri { Kaynak = s, AdSoyad = ad, Hata = h, Bilgi = $"{t:dd.MM.yyyy} · {s["Kilo"]} kg · {s["Boy"]} cm" };
        }

        public override string Yaz(SqlConnection c, SqlTransaction tx, OkunanSatir s)
        {
            var t = TabloOkuyucu.Tarih(s["Tarih"]).Value;
            var kid = KisiBulYaDaEkle(c, tx, s, null, out _);
            if (kid == null) return "Kişi bulunamadı / eklenemedi (ad-soyad gerekli)";
            if (Db.Deger(c, tx, "SELECT DogumTarihi FROM Kisi WHERE Id=@k", ("@k", kid)) is not DateTime dogum) return "Kişinin doğum tarihi yok";
            if (Convert.ToInt32(Db.Deger(c, tx, "SELECT COUNT(*) FROM CocukIzlem WHERE KisiId=@k AND Tarih=@t", ("@k", kid), ("@t", t))) > 0)
                return "Bu tarihte izlem zaten kayıtlı";
            var kilo = TabloOkuyucu.Sayi(s["Kilo"]);
            if (kilo > 300) kilo /= 1000m;
            Db.Kaydet(c, tx, "CocukIzlem", null, new Dictionary<string, object>
            {
                ["KisiId"] = kid, ["Tarih"] = t,
                ["IzlemAdi"] = TabloOkuyucu.Kisalt(s["IzlemAdi"], 60) ?? TakvimServisi.PencereBul("Çocuk", dogum, t)?.Ad,
                ["Kilo"] = kilo, ["Boy"] = TabloOkuyucu.Sayi(s["Boy"]), ["BasCevresi"] = TabloOkuyucu.Sayi(s["BasCevresi"]),
                ["Beslenme"] = TabloOkuyucu.Kisalt(s["Beslenme"], 40),
                ["Yapan"] = TabloOkuyucu.Kisalt(s["Yapan"], 100), ["Notlar"] = "Toplu aktarımla eklendi", ["KayitEden"] = Oturum.KullaniciAdi,
            });
            return null;
        }
    }

    // =====================================================================
    public class ApAktarimi : AktarimTuru
    {
        public override string Ad => "Aile planlaması kayıtları";
        public override string Aciklama => "AP işlemleri (tarih, yöntem, işlem, miktar). Geçmiş kayıtlar olduğu için stoktan düşülmez. Aynı gün aynı yöntem kaydı olanlar atlanır.";
        public override string[] SablonBasliklari => new[] { "T.C. Kimlik No", "Ad", "Soyad", "Doğum Tarihi", "Telefon", "Tarih", "Yöntem", "İşlem", "Miktar", "Sonraki Kontrol", "Yapan" };
        protected override Dictionary<string, string> OzelBasliklar => new()
        {
            ["tarih"] = "Tarih", ["islemtarihi"] = "Tarih", ["basvurutarihi"] = "Tarih", ["ziyarettarihi"] = "Tarih",
            ["yontem"] = "Yontem", ["apyontemi"] = "Yontem", ["kullanilanyontem"] = "Yontem", ["yontemi"] = "Yontem", ["metod"] = "Yontem",
            ["islem"] = "Islem", ["islemturu"] = "Islem", ["durum"] = "Islem", ["basvurutipi"] = "Islem",
            ["miktar"] = "Miktar", ["adet"] = "Miktar", ["verilenmiktar"] = "Miktar", ["verilen"] = "Miktar",
            ["sonrakikontrol"] = "SonrakiKontrol", ["kontroltarihi"] = "SonrakiKontrol", ["randevu"] = "SonrakiKontrol",
            ["yapan"] = "Yapan", ["personel"] = "Yapan",
        };

        static string IslemCoz(string s)
        {
            var n = TabloOkuyucu.Normal(s);
            if (n == "") return null;
            if (n.StartsWith("yeni") || n.Contains("kabul") || n.Contains("basla")) return "Yeni kabul";
            if (n.Contains("birak")) return "Bırakma";
            if (n.Contains("degis")) return "Yöntem değişikliği";
            if (n.Contains("danis")) return "Yalnız danışmanlık";
            return "Devam (kontrol / malzeme)";
        }

        public override AktarimSatiri Hazirla(OkunanSatir s)
        {
            var h = KisiDenetle(s, out var ad);
            var t = TabloOkuyucu.Tarih(s["Tarih"]);
            if (h == null && t == null) h = "Tarih yok veya anlaşılamadı";
            if (h == null && t > DateTime.Today) h = "Tarih bugünden ileri";
            if (h == null && s["Yontem"].Trim() == "") h = "Yöntem yok";
            return new AktarimSatiri { Kaynak = s, AdSoyad = ad, Hata = h, Bilgi = $"{t:dd.MM.yyyy} · {s["Yontem"]} · {IslemCoz(s["Islem"]) ?? "işlem tahmin edilecek"}" };
        }

        public override string Yaz(SqlConnection c, SqlTransaction tx, OkunanSatir s)
        {
            var t = TabloOkuyucu.Tarih(s["Tarih"]).Value;
            var kid = KisiBulYaDaEkle(c, tx, s, "Kadın", out _);
            if (kid == null) return "Kişi bulunamadı / eklenemedi (ad-soyad gerekli)";
            // yöntem adını tanımlı yöntemlerle eşleştir (büyük/küçük harf, Türkçe karakter farkı gözetmeden)
            var ham = s["Yontem"].Trim();
            var yontem = Db.Tablo(c, tx, "SELECT Ad FROM ApYontem").Rows.Cast<DataRow>().Select(r => (string)r[0])
                .FirstOrDefault(a => TabloOkuyucu.Normal(a) == TabloOkuyucu.Normal(ham) || TabloOkuyucu.Normal(a).StartsWith(TabloOkuyucu.Normal(ham)))
                ?? TabloOkuyucu.Kisalt(ham, 80);
            if (Convert.ToInt32(Db.Deger(c, tx, "SELECT COUNT(*) FROM ApKayit WHERE KisiId=@k AND Tarih=@t AND Yontem=@y", ("@k", kid), ("@t", t), ("@y", yontem))) > 0)
                return "Bu tarihte aynı yöntem kaydı zaten var";
            var islem = IslemCoz(s["Islem"]) ??
                (Convert.ToInt32(Db.Deger(c, tx, "SELECT COUNT(*) FROM ApKayit WHERE KisiId=@k AND Tarih < @t", ("@k", kid), ("@t", t))) == 0 ? "Yeni kabul" : "Devam (kontrol / malzeme)");
            Db.Kaydet(c, tx, "ApKayit", null, new Dictionary<string, object>
            {
                ["KisiId"] = kid, ["Tarih"] = t, ["Yontem"] = yontem, ["Islem"] = islem,
                ["Miktar"] = TabloOkuyucu.Sayi(s["Miktar"]), ["SonrakiKontrol"] = TabloOkuyucu.Tarih(s["SonrakiKontrol"]),
                ["Yapan"] = TabloOkuyucu.Kisalt(s["Yapan"], 100), ["Notlar"] = "Toplu aktarımla eklendi (stoktan düşülmedi)", ["KayitEden"] = Oturum.KullaniciAdi,
            });
            return null;
        }
    }
}

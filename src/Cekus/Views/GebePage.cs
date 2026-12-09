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
    /// <summary>Gebelik, gebe izlemi, doğum/sonuç ve lohusa izlemi formları.</summary>
    public static class GebeFormlari
    {
        public static readonly string[] Durumlar = { "Devam ediyor", "Doğum yaptı", "Düşük / kürtaj", "Ölü doğum", "Nakil gitti", "Takipten çıktı" };
        static readonly string[] KanGruplari = { "0 Rh+", "0 Rh-", "A Rh+", "A Rh-", "B Rh+", "B Rh-", "AB Rh+", "AB Rh-" };
        static readonly string[] DogumSekilleri = { "Normal doğum", "Sezaryen", "Müdahaleli doğum" };
        static readonly string[] Protein = { "Negatif", "Eser", "+", "++", "+++" };
        static readonly string[] TdDozlari = { "Td1", "Td2", "Td3", "Td4", "Td5", "Yapılmadı (bağışık)" };
        static readonly string[] Kanamalar = { "Normal", "Fazla (sevk edildi)", "Kötü kokulu akıntı" };
        static readonly string[] Emzirmeler = { "Yalnız anne sütü", "Anne sütü + mama", "Emzirmiyor" };
        static readonly string[] RuhHalleri = { "Normal", "Hüzünlü (lohusa hüznü)", "Depresyon şüphesi (sevk edildi)" };

        /// <summary>Kişi seçip (ya da verilen kişi için) yeni gebelik kaydı açar.</summary>
        public static int? YeniGebelik(int? kisiId = null)
        {
            kisiId ??= KisiSecWindow.Ac("Gebe seçin", "k.Cinsiyet = N'Kadın'", "Kadın");
            if (kisiId == null) return null;
            var devam = Db.Deger("SELECT TOP 1 Id FROM Gebelik WHERE KisiId=@k AND Durum=N'Devam ediyor'", ("@k", kisiId));
            if (devam != null)
            {
                Arayuz.Bilgi("Bu kişinin devam eden bir gebelik kaydı zaten var. Önce o gebeliğin sonucunu girin.");
                return null;
            }
            return Gebelik(null, kisiId.Value);
        }

        public static int? Gebelik(int? id, int kisiId)
        {
            DataRow r = id == null ? null : Db.Tablo("SELECT * FROM Gebelik WHERE Id=@i", ("@i", id)).Rows.Cast<DataRow>().FirstOrDefault();
            object D(string a, object y = null) => r != null ? r[a] : y;
            var ad = KisiFormu.AdSoyad(kisiId);
            var alanlar = new List<Alan>
            {
                new("SonAdetTarihi", "Son adet tarihi (SAT)", AlanTuru.Tarih, D("SonAdetTarihi")) { Zorunlu = true },
                new("TahminiDogumTarihi", "Tahmini doğum tarihi (TDT)", AlanTuru.Tarih, D("TahminiDogumTarihi")) { Ipucu = "Boş bırakılırsa SAT + 280 gün hesaplanır" },
                new("Gravida", "Gravida (toplam gebelik)", AlanTuru.Tamsayi, D("Gravida")),
                new("Parite", "Parite (doğum sayısı)", AlanTuru.Tamsayi, D("Parite")),
                new("Abortus", "Abortus (düşük/kürtaj)", AlanTuru.Tamsayi, D("Abortus")),
                new("YasayanCocuk", "Yaşayan çocuk", AlanTuru.Tamsayi, D("YasayanCocuk")),
                new("KanGrubu", "Kan grubu", AlanTuru.SecimYazilabilir, D("KanGrubu")) { Secenekler = KanGruplari },
                new("Riskli", "Riskli gebelik", AlanTuru.Onay, D("Riskli", false)),
                new("RiskNedeni", "Risk nedeni", AlanTuru.CokSatir, D("RiskNedeni")) { Ipucu = "ör. 35 yaş üstü, preeklampsi öyküsü, anemi, çoğul gebelik, kronik hastalık..." },
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            var f = new FormPenceresi((id == null ? "Yeni Gebelik Kaydı — " : "Gebelik Bilgileri — ") + ad, alanlar);
            f.AlanDegisti += (alan, p) =>
            {
                if (alan == "SonAdetTarihi" && p.Oku("SonAdetTarihi") is DateTime sat)
                    p.Yaz("TahminiDogumTarihi", Hesap.TahminiDogum(sat));
            };
            f.Dogrulama = d =>
            {
                var sat = (DateTime)d["SonAdetTarihi"];
                if (sat > DateTime.Today) return "SAT bugünden ileri olamaz.";
                if (id == null && (DateTime.Today - sat).Days > 300) return "SAT 300 günden eski; tarihi kontrol edin.";
                d["TahminiDogumTarihi"] ??= Hesap.TahminiDogum(sat);
                return null;
            };
            var v = f.Goster();
            if (v == null) return null;
            if (id == null) { v["KisiId"] = kisiId; v["KayitEden"] = Oturum.KullaniciAdi; }
            var gid = Db.Kaydet("Gebelik", id, v);
            Log.Yaz(id == null ? "Gebelik Kaydı" : "Gebelik Güncelle", $"{ad} · SAT {(DateTime)v["SonAdetTarihi"]:dd.MM.yyyy}");
            return gid;
        }

        public static bool GebeIzlem(int? id, int gebelikId)
        {
            var g = Db.Tablo(@"SELECT g.SonAdetTarihi, g.Riskli, g.RiskNedeni, k.Ad + N' ' + k.Soyad AS AdSoyad FROM Gebelik g JOIN Kisi k ON k.Id=g.KisiId WHERE g.Id=@g",
                ("@g", gebelikId)).Rows[0];
            var sat = (DateTime)g["SonAdetTarihi"];
            DataRow r = id == null ? null : Db.Tablo("SELECT * FROM GebeIzlem WHERE Id=@i", ("@i", id)).Rows.Cast<DataRow>().FirstOrDefault();
            object D(string a, object y = null) => r != null ? r[a] : y;
            var bugun = DateTime.Today;
            int? oneriNo = r == null ? TakvimServisi.PencereBul("Gebe", sat, bugun)?.Sira : null;
            var alanlar = new List<Alan>
            {
                new("Tarih", "İzlem tarihi", AlanTuru.Tarih, D("Tarih", bugun)) { Zorunlu = true },
                new("IzlemNo", "Kaçıncı izlem", AlanTuru.Tamsayi, D("IzlemNo", oneriNo)) { Ipucu = "Tarihe göre önerilir: 1 (≤14. hf), 2 (18-24), 3 (28-32), 4 (36-38)" },
                new("Kilo", "Kilo (kg)", AlanTuru.Ondalik, D("Kilo")),
                new("Tansiyon", "Tansiyon (ör. 120/80)", AlanTuru.Metin, D("Tansiyon")) { AzamiUzunluk = 10 },
                new("Hemoglobin", "Hemoglobin (g/dL)", AlanTuru.Ondalik, D("Hemoglobin")),
                new("IdrarProtein", "İdrarda protein", AlanTuru.Secim, D("IdrarProtein")) { Secenekler = Protein },
                new("TdAsi", "Td aşısı", AlanTuru.Secim, D("TdAsi")) { Secenekler = TdDozlari },
                new("Yapan", "İzlemi yapan", AlanTuru.SecimYazilabilir, D("Yapan", Oturum.AdSoyad)) { Secenekler = Kullanicilar() },
                new("DemirDestegi", "Demir desteği verildi", AlanTuru.Onay, D("DemirDestegi", false)),
                new("DVitamini", "D vitamini desteği verildi", AlanTuru.Onay, D("DVitamini", false)),
                new("TehlikeIsareti", "Tehlike işareti / yakınma", AlanTuru.CokSatir, D("TehlikeIsareti")) { Ipucu = "ör. vajinal kanama, şiddetli baş ağrısı, bulanık görme, ödem, bebek hareketlerinde azalma" },
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            var f = new FormPenceresi($"Gebe İzlemi — {g["AdSoyad"]}", alanlar, $"SAT: {sat:dd.MM.yyyy} · Bugün {Hesap.GebelikHaftasi(sat, bugun)}. gebelik haftası");
            f.AlanDegisti += (alan, p) =>
            {
                if (alan == "Tarih" && r == null && p.Oku("Tarih") is DateTime t)
                    p.Yaz("IzlemNo", TakvimServisi.PencereBul("Gebe", sat, t)?.Sira);
            };
            bool riskIsaretle = false;
            string riskNedeni = null;
            f.Dogrulama = d =>
            {
                var t = (DateTime)d["Tarih"];
                if (t > DateTime.Today) return "İzlem tarihi bugünden ileri olamaz.";
                if (t < sat) return "İzlem tarihi SAT'tan önce olamaz.";
                if (d["Tansiyon"] is string ta && Hesap.Tansiyon(ta) == null) return "Tansiyonu 120/80 biçiminde yazın.";
                var uyarilar = new List<string>();
                if (Hesap.TansiyonYuksek(d["Tansiyon"] as string)) uyarilar.Add($"tansiyon yüksek ({d["Tansiyon"]})");
                if (d["Hemoglobin"] is decimal hb && hb < AyarServisi.Sayi("DusukHemoglobin", 11)) uyarilar.Add($"anemi (Hb {hb:0.#})");
                if (d["IdrarProtein"] is string pr && pr.StartsWith("+")) uyarilar.Add($"idrarda protein ({pr})");
                if (uyarilar.Count > 0 && !(bool)g["Riskli"])
                {
                    riskNedeni = string.Join(", ", uyarilar);
                    riskIsaretle = Arayuz.Onay($"Dikkat: {riskNedeni}.\n\nBu gebelik 'riskli' olarak işaretlensin mi?");
                }
                return null;
            };
            var v = f.Goster();
            if (v == null) return false;
            if (id == null) { v["GebelikId"] = gebelikId; v["KayitEden"] = Oturum.KullaniciAdi; }
            Db.Kaydet("GebeIzlem", id, v);
            if (riskIsaretle)
                Db.Calistir("UPDATE Gebelik SET Riskli=1, RiskNedeni = ISNULL(RiskNedeni + N'; ', N'') + @n WHERE Id=@g",
                    ("@n", $"{(DateTime)v["Tarih"]:dd.MM.yyyy}: {riskNedeni}"), ("@g", gebelikId));
            Log.Yaz(id == null ? "Gebe İzlemi" : "Gebe İzlemi Güncelle", $"{g["AdSoyad"]} · {(DateTime)v["Tarih"]:dd.MM.yyyy}");
            if (riskNedeni != null && id == null)
                SevkFormlari.Oner(GebelikKisi(gebelikId), "Gebe", $"Gebe izleminde: {riskNedeni}.");
            return true;
        }

        public static bool Sonuc(int gebelikId)
        {
            var r = Db.Tablo(@"SELECT g.*, k.Ad + N' ' + k.Soyad AS AdSoyad, k.Soyad AS AnneSoyad, k.Telefon, k.Mahalle, k.Adres, k.AileHekimligi
                               FROM Gebelik g JOIN Kisi k ON k.Id=g.KisiId WHERE g.Id=@g", ("@g", gebelikId)).Rows[0];
            object D(string a, object y = null) => r[a] is DBNull ? y : r[a];
            var bebekVar = Convert.ToInt32(Db.Deger("SELECT COUNT(*) FROM Kisi WHERE AnneKisiId=@k AND DogumTarihi=@d",
                ("@k", r["KisiId"]), ("@d", r["SonucTarihi"] is DateTime st ? st : new DateTime(1900, 1, 1)))) > 0;
            var alanlar = new List<Alan>
            {
                new("Durum", "Gebeliğin durumu", AlanTuru.Secim, D("Durum")) { Secenekler = Durumlar, Zorunlu = true },
                new("SonucTarihi", "Doğum / sonuç tarihi", AlanTuru.Tarih, D("SonucTarihi", DateTime.Today)),
                new("DogumSekli", "Doğum şekli", AlanTuru.Secim, D("DogumSekli")) { Secenekler = DogumSekilleri },
                new("DogumYeri", "Doğum yeri (hastane)", AlanTuru.SecimYazilabilir, D("DogumYeri"))
                { Secenekler = Db.Tablo("SELECT DISTINCT DogumYeri FROM Gebelik WHERE DogumYeri IS NOT NULL ORDER BY DogumYeri").Rows.Cast<DataRow>().Select(x => (string)x[0]) },
                new("DogumHaftasi", "Doğum haftası", AlanTuru.Tamsayi, D("DogumHaftasi")),
                new("BebekSayisi", "Bebek sayısı", AlanTuru.Tamsayi, D("BebekSayisi", 1)),
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            if (!bebekVar)
            {
                alanlar.Add(new Alan("_b", "Bebeği danışan olarak kaydet (bebek izlemleri için)", AlanTuru.Baslik));
                alanlar.Add(new Alan("_BebekKaydet", "Bebeği şimdi kaydet", AlanTuru.Onay, true));
                alanlar.Add(new Alan("_BebekAd", "Bebeğin adı", AlanTuru.Metin) { AzamiUzunluk = 50, Ipucu = "Ad henüz konmadıysa 'Bebek' yazılabilir" });
                alanlar.Add(new Alan("_BebekSoyad", "Bebeğin soyadı", AlanTuru.Metin, r["AnneSoyad"]) { AzamiUzunluk = 50 });
                alanlar.Add(new Alan("_BebekCinsiyet", "Bebeğin cinsiyeti", AlanTuru.Secim) { Secenekler = new[] { "Kız", "Erkek" } });
                alanlar.Add(new Alan("_BebekTc", "Bebeğin T.C. kimlik no", AlanTuru.Metin) { AzamiUzunluk = 11 });
            }
            var f = new FormPenceresi($"Doğum / Gebelik Sonucu — {r["AdSoyad"]}", alanlar,
                $"SAT {(DateTime)r["SonAdetTarihi"]:dd.MM.yyyy} · TDT {(DateTime)r["TahminiDogumTarihi"]:dd.MM.yyyy}");
            f.AlanDegisti += (alan, p) =>
            {
                if (alan == "SonucTarihi" && p.Oku("SonucTarihi") is DateTime t)
                    p.Yaz("DogumHaftasi", (t - (DateTime)r["SonAdetTarihi"]).Days / 7);
            };
            f.Dogrulama = d =>
            {
                var durum = (string)d["Durum"];
                if (durum != "Devam ediyor" && d["SonucTarihi"] == null) return "Sonuç tarihi girin.";
                if (d["SonucTarihi"] is DateTime t && t > DateTime.Today) return "Sonuç tarihi bugünden ileri olamaz.";
                if (durum == "Doğum yaptı" && d["DogumSekli"] == null) return "Doğum şeklini seçin.";
                if (durum == "Devam ediyor") { d["SonucTarihi"] = null; }
                if (d.TryGetValue("_BebekKaydet", out var bk) && bk is true && durum == "Doğum yaptı")
                {
                    if (d["_BebekAd"] == null || d["_BebekSoyad"] == null || d["_BebekCinsiyet"] == null)
                        return "Bebeği kaydetmek için ad, soyad ve cinsiyet girin (ya da 'Bebeği şimdi kaydet' işaretini kaldırın).";
                    var tc = new string(((string)d["_BebekTc"] ?? "").Where(char.IsDigit).ToArray());
                    if (tc != "" && !TcKimlik.Gecerli(tc)) return "Bebeğin kimlik numarası geçersiz.";
                    if (tc != "" && Db.Deger("SELECT Id FROM Kisi WHERE TcKimlikNo=@t", ("@t", tc)) != null) return "Bebeğin kimlik numarası başka bir kayıtta var.";
                    d["_BebekTc"] = tc == "" ? null : tc;
                }
                return null;
            };
            var v = f.Goster();
            if (v == null) return false;

            using var c = Db.Ac();
            using var tx = c.BeginTransaction();
            var kaydet = v.Where(kv => !kv.Key.StartsWith("_")).ToDictionary(kv => kv.Key, kv => kv.Value);
            Db.Kaydet(c, tx, "Gebelik", gebelikId, kaydet);
            string ek = "";
            if (v.TryGetValue("_BebekKaydet", out var bebek) && bebek is true && (string)v["Durum"] == "Doğum yaptı")
            {
                var tr = Gorsel.Tr;
                var bebekId = Db.Kaydet(c, tx, "Kisi", null, new Dictionary<string, object>
                {
                    ["TcKimlikNo"] = v["_BebekTc"],
                    ["Ad"] = tr.TextInfo.ToTitleCase(((string)v["_BebekAd"]).ToLower(tr)),
                    ["Soyad"] = ((string)v["_BebekSoyad"]).ToUpper(tr),
                    ["DogumTarihi"] = v["SonucTarihi"],
                    ["Cinsiyet"] = (string)v["_BebekCinsiyet"] == "Kız" ? "Kadın" : "Erkek",
                    ["Telefon"] = r["Telefon"], ["Mahalle"] = r["Mahalle"], ["Adres"] = r["Adres"], ["AileHekimligi"] = r["AileHekimligi"],
                    ["Uyruk"] = "T.C.", ["AnneKisiId"] = r["KisiId"], ["KayitEden"] = Oturum.KullaniciAdi
                });
                ek = $" · bebek danışan olarak kaydedildi (#{bebekId})";
            }
            Log.Yaz(c, tx, "Gebelik Sonucu", $"{r["AdSoyad"]} · {v["Durum"]}{ek}");
            tx.Commit();
            return true;
        }

        public static bool LohusaIzlem(int? id, int gebelikId)
        {
            var g = Db.Tablo(@"SELECT g.SonucTarihi, k.Ad + N' ' + k.Soyad AS AdSoyad FROM Gebelik g JOIN Kisi k ON k.Id=g.KisiId WHERE g.Id=@g",
                ("@g", gebelikId)).Rows[0];
            if (g["SonucTarihi"] is not DateTime dogum) { Arayuz.Bilgi("Önce doğum tarihini girin (Doğum / Sonuç)."); return false; }
            DataRow r = id == null ? null : Db.Tablo("SELECT * FROM LohusaIzlem WHERE Id=@i", ("@i", id)).Rows.Cast<DataRow>().FirstOrDefault();
            object D(string a, object y = null) => r != null ? r[a] : y;
            var bugun = DateTime.Today;
            var alanlar = new List<Alan>
            {
                new("Tarih", "İzlem tarihi", AlanTuru.Tarih, D("Tarih", bugun)) { Zorunlu = true },
                new("IzlemNo", "Kaçıncı izlem", AlanTuru.Tamsayi, D("IzlemNo", r == null ? TakvimServisi.PencereBul("Lohusa", dogum, bugun)?.Sira : null))
                    { Ipucu = "Tarihe göre önerilir: 4 (2-5. gün), 5 (13-17. gün), 6 (30-42. gün)" },
                new("Tansiyon", "Tansiyon (ör. 120/80)", AlanTuru.Metin, D("Tansiyon")) { AzamiUzunluk = 10 },
                new("Ates", "Ateş (°C)", AlanTuru.Ondalik, D("Ates")),
                new("Kanama", "Kanama / akıntı", AlanTuru.Secim, D("Kanama")) { Secenekler = Kanamalar },
                new("Emzirme", "Emzirme", AlanTuru.Secim, D("Emzirme")) { Secenekler = Emzirmeler },
                new("RuhSagligi", "Ruhsal durum", AlanTuru.Secim, D("RuhSagligi")) { Secenekler = RuhHalleri },
                new("Yapan", "İzlemi yapan", AlanTuru.SecimYazilabilir, D("Yapan", Oturum.AdSoyad)) { Secenekler = Kullanicilar() },
                new("ApDanismanligi", "Aile planlaması danışmanlığı verildi", AlanTuru.Onay, D("ApDanismanligi", false)),
                new("DemirDestegi", "Demir desteği verildi", AlanTuru.Onay, D("DemirDestegi", false)),
                new("DVitamini", "D vitamini desteği verildi", AlanTuru.Onay, D("DVitamini", false)),
                new("TehlikeIsareti", "Tehlike işareti / yakınma", AlanTuru.CokSatir, D("TehlikeIsareti")),
                new("Notlar", "Notlar", AlanTuru.CokSatir, D("Notlar")),
            };
            var f = new FormPenceresi($"Lohusa İzlemi — {g["AdSoyad"]}", alanlar, $"Doğum tarihi: {dogum:dd.MM.yyyy} · bugün doğum sonrası {(bugun - dogum).Days}. gün");
            f.AlanDegisti += (alan, p) =>
            {
                if (alan == "Tarih" && r == null && p.Oku("Tarih") is DateTime t)
                    p.Yaz("IzlemNo", TakvimServisi.PencereBul("Lohusa", dogum, t)?.Sira);
            };
            f.Dogrulama = d =>
            {
                var t = (DateTime)d["Tarih"];
                if (t > DateTime.Today) return "İzlem tarihi bugünden ileri olamaz.";
                if (t < dogum) return "İzlem tarihi doğumdan önce olamaz.";
                if (d["Tansiyon"] is string ta && Hesap.Tansiyon(ta) == null) return "Tansiyonu 120/80 biçiminde yazın.";
                var u = new List<string>();
                if (Hesap.TansiyonYuksek(d["Tansiyon"] as string)) u.Add("tansiyon yüksek");
                if (d["Ates"] is decimal at && at >= 38) u.Add("ateş 38 °C ve üstü");
                if (u.Count > 0) Arayuz.Bilgi("Dikkat: " + string.Join(", ", u) + ". Gerekirse sevk edin ve notlara yazın.");
                return null;
            };
            var v = f.Goster();
            if (v == null) return false;
            if (id == null) { v["GebelikId"] = gebelikId; v["KayitEden"] = Oturum.KullaniciAdi; }
            Db.Kaydet("LohusaIzlem", id, v);
            Log.Yaz(id == null ? "Lohusa İzlemi" : "Lohusa İzlemi Güncelle", $"{g["AdSoyad"]} · {(DateTime)v["Tarih"]:dd.MM.yyyy}");
            if (id == null)
            {
                var sevk = new List<string>();
                if (v["Kanama"] is string kn && kn.Contains("sevk")) sevk.Add("fazla kanama");
                if (v["RuhSagligi"] is string rs && rs.Contains("sevk")) sevk.Add("depresyon şüphesi");
                if (sevk.Count > 0) SevkFormlari.Oner(GebelikKisi(gebelikId), "Lohusa", "Lohusa izleminde: " + string.Join(", ", sevk) + ".");
            }
            return true;
        }

        static int GebelikKisi(int gebelikId) => Convert.ToInt32(Db.Deger("SELECT KisiId FROM Gebelik WHERE Id=@g", ("@g", gebelikId)));

        public static IEnumerable<string> Kullanicilar() =>
            Db.Tablo("SELECT AdSoyad FROM Kullanici WHERE Aktif=1 ORDER BY AdSoyad").Rows.Cast<DataRow>().Select(x => (string)x[0]);
    }

    // =====================================================================
    // GEBE & LOHUSA SAYFASI
    // =====================================================================
    public class GebePage : UserControl
    {
        readonly ComboBox _filtre = new() { Width = 260 };
        readonly TextBox _ara = new() { Width = 220, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly Liste _liste = new(null, new[] { "Id", "KisiId", "SAT" });
        readonly Liste _gebeIzlem = new(null, new[] { "Id" });
        readonly Liste _lohusaIzlem = new(null, new[] { "Id" });
        readonly TabControl _altTab = new();

        static readonly (string Ad, string Kosul)[] Filtreler =
        {
            ("Devam eden gebelikler", "g.Durum = N'Devam ediyor'"),
            ("Riskli gebeler", "g.Durum = N'Devam ediyor' AND g.Riskli = 1"),
            ("Bu ay doğum beklenenler", "g.Durum = N'Devam ediyor' AND YEAR(g.TahminiDogumTarihi) = YEAR(GETDATE()) AND MONTH(g.TahminiDogumTarihi) = MONTH(GETDATE())"),
            ("Lohusalar (son 42 gün doğum)", "g.Durum = N'Doğum yaptı' AND g.SonucTarihi >= DATEADD(day,-42,CAST(GETDATE() AS date))"),
            ("Sonuçlanan gebelikler", "g.Durum <> N'Devam ediyor'"),
            ("Tümü", "1 = 1"),
        };

        public GebePage()
        {
            var dp = Gorsel.Sayfa("Gebe ve Lohusa İzlem",
                "Gebelik kaydı SAT ile açılır; tahmini doğum tarihi ve gebelik haftası kendiliğinden hesaplanır. Doğumdan sonra 'Doğum / Sonuç' ile sonucu girip " +
                "bebeği de danışan olarak kaydedebilirsiniz; lohusa ve bebek izlemleri İzlem Takvimi'ne kendiliğinden düşer.");
            var ust = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            ust.Children.Add(Gorsel.Etiket("Ara:"));
            ust.Children.Add(_ara);
            foreach (var f in Filtreler) _filtre.Items.Add(f.Ad);
            _filtre.SelectedIndex = 0;
            ust.Children.Add(_filtre);
            Gorsel.Ust(dp, ust);

            var b = _liste.Butonlar.Children;
            b.Add(Gorsel.Buton("+ Yeni gebe kaydı", () => { if (GebeFormlari.YeniGebelik() != null) Listele(); }, true));
            b.Add(Gorsel.Buton("Gebelik bilgileri", () => { if (Sec() is { } r && GebeFormlari.Gebelik((int)r["Id"], (int)r["KisiId"]) != null) Listele(); }));
            b.Add(Gorsel.Buton("🩺 Gebe izlemi ekle", () => { if (Sec() is { } r && GebeFormlari.GebeIzlem(null, (int)r["Id"])) Listele(); }, true));
            b.Add(Gorsel.Buton("👶 Doğum / sonuç", () => { if (Sec() is { } r && GebeFormlari.Sonuc((int)r["Id"])) Listele(); }));
            b.Add(Gorsel.Buton("🤱 Lohusa izlemi ekle", () => { if (Sec() is { } r && GebeFormlari.LohusaIzlem(null, (int)r["Id"])) Listele(); }, true));
            b.Add(Gorsel.Buton("Danışan bilgileri", () => { if (Sec() is { } r && KisiFormu.Ac((int)r["KisiId"]) != null) Listele(); }));
            b.Add(Gorsel.Buton("Gebeliği sil", Sil));
            b.Add(Gorsel.Buton("📥 Excel / PDF'den aktar", () => MainWindow.Ana?.Goster(new AktarimPage(1))));
            b.Add(Gorsel.Buton("Excel'e aktar", () =>
            {
                var dt = ((DataView)_liste.Grid.ItemsSource).ToTable();
                foreach (var c in new[] { "Id", "KisiId", "SAT" }) dt.Columns.Remove(c);
                Arayuz.ExcelKaydetVeAc("Gebe Listesi.xlsx", y => ExcelRapor.TabloAktar(dt, "Gebeler", _filtre.SelectedItem.ToString().ToUpper(Gorsel.Tr), y));
            }));
            _liste.Grid.MouseDoubleClick += (s, e) => { if (Sec() is { } r && GebeFormlari.GebeIzlem(null, (int)r["Id"])) Listele(); };
            _liste.Grid.SelectionChanged += (s, e) => AltListele();
            _liste.Grid.LoadingRow += (s, e) =>
            {
                if (e.Row.Item is DataRowView r && r["Risk"] as string == "RİSKLİ")
                    e.Row.Background = Gorsel.R("#FDE7E9");
                else e.Row.ClearValue(BackgroundProperty);
            };

            _gebeIzlem.Butonlar.Children.Add(Gorsel.Buton("Düzenle", () =>
            { if (_gebeIzlem.SeciliYadaUyar("bir izlem") is { } r && Sec() is { } g && GebeFormlari.GebeIzlem((int)r["Id"], (int)g["Id"])) Listele(); }));
            _gebeIzlem.Butonlar.Children.Add(Gorsel.Buton("Sil", () => IzlemSil(_gebeIzlem, "GebeIzlem", "Gebe İzlemi Sil")));
            _gebeIzlem.Grid.MouseDoubleClick += (s, e) =>
            { if (_gebeIzlem.Secili is { } r && Sec() is { } g && GebeFormlari.GebeIzlem((int)r["Id"], (int)g["Id"])) Listele(); };
            _lohusaIzlem.Butonlar.Children.Add(Gorsel.Buton("Düzenle", () =>
            { if (_lohusaIzlem.SeciliYadaUyar("bir izlem") is { } r && Sec() is { } g && GebeFormlari.LohusaIzlem((int)r["Id"], (int)g["Id"])) Listele(); }));
            _lohusaIzlem.Butonlar.Children.Add(Gorsel.Buton("Sil", () => IzlemSil(_lohusaIzlem, "LohusaIzlem", "Lohusa İzlemi Sil")));
            _lohusaIzlem.Grid.MouseDoubleClick += (s, e) =>
            { if (_lohusaIzlem.Secili is { } r && Sec() is { } g && GebeFormlari.LohusaIzlem((int)r["Id"], (int)g["Id"])) Listele(); };

            _altTab.Items.Add(new TabItem { Header = "Gebe izlemleri", Padding = new Thickness(12, 4, 12, 4), Content = _gebeIzlem });
            _altTab.Items.Add(new TabItem { Header = "Lohusa izlemleri", Padding = new Thickness(12, 4, 12, 4), Content = _lohusaIzlem });

            var g2 = new Grid();
            g2.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
            g2.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            g2.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
            Grid.SetRow(_liste, 0);
            var ayirici = new GridSplitter { Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Gorsel.R("#E1E6EC") };
            Grid.SetRow(ayirici, 1);
            Grid.SetRow(_altTab, 2);
            g2.Children.Add(_liste); g2.Children.Add(ayirici); g2.Children.Add(_altTab);
            dp.Children.Add(g2);
            Content = dp;

            _ara.TextChanged += (s, e) => Listele();
            _filtre.SelectionChanged += (s, e) => Listele();
            Loaded += (s, e) => Listele();
        }

        /// <summary>Lohusa listesini açar (ana sayfadan geçiş için).</summary>
        public GebePage Lohusalar() { _filtre.SelectedIndex = 3; return this; }
        public GebePage Riskliler() { _filtre.SelectedIndex = 1; return this; }

        DataRowView Sec() => _liste.SeciliYadaUyar("bir gebelik");

        void Listele()
        {
            try
            {
                var a = Gorsel.Temiz(_ara.Text);
                var dt = Db.Tablo($@"SELECT g.Id, g.KisiId, k.Ad + N' ' + k.Soyad AS [Ad Soyad], k.TcKimlikNo AS [TC Kimlik No],
                        CASE WHEN k.DogumTarihi IS NULL THEN NULL ELSE DATEDIFF(year, k.DogumTarihi, GETDATE()) -
                             CASE WHEN DATEADD(year, DATEDIFF(year, k.DogumTarihi, GETDATE()), k.DogumTarihi) > GETDATE() THEN 1 ELSE 0 END END AS [Yaş],
                        k.Telefon, k.Mahalle, g.SonAdetTarihi AS SAT, g.SonAdetTarihi AS [Son Adet], g.TahminiDogumTarihi AS [Tahmini Doğum],
                        CASE WHEN g.Durum = N'Devam ediyor' THEN CAST(DATEDIFF(day, g.SonAdetTarihi, GETDATE()) / 7 AS nvarchar(5)) + N'+' + CAST(DATEDIFF(day, g.SonAdetTarihi, GETDATE()) % 7 AS nvarchar(5)) ELSE N'' END AS [Hafta],
                        N'G' + ISNULL(CAST(g.Gravida AS nvarchar(3)), N'?') + N' P' + ISNULL(CAST(g.Parite AS nvarchar(3)), N'?') + N' A' + ISNULL(CAST(g.Abortus AS nvarchar(3)), N'?') AS [G P A],
                        CASE WHEN g.Riskli = 1 THEN N'RİSKLİ' ELSE N'' END AS [Risk], g.RiskNedeni AS [Risk Nedeni],
                        (SELECT COUNT(*) FROM GebeIzlem i WHERE i.GebelikId = g.Id) AS [Gebe İzlem],
                        (SELECT MAX(i.Tarih) FROM GebeIzlem i WHERE i.GebelikId = g.Id) AS [Son İzlem],
                        g.Durum, g.SonucTarihi AS [Sonuç Tarihi], g.DogumSekli AS [Doğum Şekli],
                        (SELECT COUNT(*) FROM LohusaIzlem l WHERE l.GebelikId = g.Id) AS [Lohusa İzlem]
                    FROM Gebelik g JOIN Kisi k ON k.Id = g.KisiId
                    WHERE {Filtreler[Math.Max(0, _filtre.SelectedIndex)].Kosul}
                      AND (@a = N'' OR k.Ad + N' ' + k.Soyad LIKE N'%' + @a + N'%' OR k.TcKimlikNo LIKE @a + N'%' OR k.Telefon LIKE N'%' + @a + N'%')
                    ORDER BY CASE WHEN g.Durum = N'Devam ediyor' THEN 0 ELSE 1 END, g.TahminiDogumTarihi", ("@a", a));
                _liste.Doldur(dt);
                _liste.Bilgi.Text = $"{dt.Rows.Count} gebelik · çift tıklayınca gebe izlemi eklenir · riskli gebeler kırmızı";
                AltListele();
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void AltListele()
        {
            var r = _liste.Secili;
            var gid = r == null ? 0 : (int)r["Id"];
            try
            {
                _gebeIzlem.Doldur(Db.Tablo(@"SELECT i.Id, i.Tarih, i.IzlemNo AS [İzlem],
                        CAST(DATEDIFF(day, g.SonAdetTarihi, i.Tarih) / 7 AS nvarchar(5)) + N'+' + CAST(DATEDIFF(day, g.SonAdetTarihi, i.Tarih) % 7 AS nvarchar(5)) AS [Gebelik Haftası],
                        i.Kilo, i.Tansiyon, i.Hemoglobin, i.IdrarProtein AS [İdrar Protein], i.TdAsi AS [Td],
                        i.DemirDestegi AS [Demir], i.DVitamini AS [D Vit], i.TehlikeIsareti AS [Tehlike İşareti], i.Yapan, i.Notlar
                    FROM GebeIzlem i JOIN Gebelik g ON g.Id = i.GebelikId WHERE i.GebelikId = @g ORDER BY i.Tarih", ("@g", gid)));
                _lohusaIzlem.Doldur(Db.Tablo(@"SELECT l.Id, l.Tarih, l.IzlemNo AS [İzlem], DATEDIFF(day, g.SonucTarihi, l.Tarih) AS [Doğum Sonrası Gün],
                        l.Tansiyon, l.Ates AS [Ateş], l.Kanama, l.Emzirme, l.RuhSagligi AS [Ruhsal Durum], l.ApDanismanligi AS [AP Danışmanlığı],
                        l.DemirDestegi AS [Demir], l.DVitamini AS [D Vit], l.TehlikeIsareti AS [Tehlike İşareti], l.Yapan, l.Notlar
                    FROM LohusaIzlem l JOIN Gebelik g ON g.Id = l.GebelikId WHERE l.GebelikId = @g ORDER BY l.Tarih", ("@g", gid)));
                ((TabItem)_altTab.Items[0]).Header = $"Gebe izlemleri ({_gebeIzlem.Grid.Items.Count})";
                ((TabItem)_altTab.Items[1]).Header = $"Lohusa izlemleri ({_lohusaIzlem.Grid.Items.Count})";
            }
            catch (Exception ex) { Arayuz.Hata(ex); }
        }

        void IzlemSil(Liste l, string tablo, string log)
        {
            if (l.SeciliYadaUyar("bir izlem") is not { } r) return;
            if (!Arayuz.Onay($"{(DateTime)r["Tarih"]:dd.MM.yyyy} tarihli izlem silinsin mi?")) return;
            Db.Calistir($"DELETE FROM {tablo} WHERE Id=@i", ("@i", r["Id"]));
            Log.Yaz(log, $"{_liste.Secili?["Ad Soyad"]} · {(DateTime)r["Tarih"]:dd.MM.yyyy}");
            Listele();
        }

        void Sil()
        {
            if (Sec() is not { } r) return;
            if (!Arayuz.Onay($"{r["Ad Soyad"]} kişisinin bu gebelik kaydı, bütün gebe ve lohusa izlemleriyle birlikte silinsin mi?\n\n" +
                             "Yanlış açılmış kayıtlar için kullanın. Gebelik sonuçlandıysa silmek yerine 'Doğum / sonuç' girin.")) return;
            Db.Calistir("DELETE FROM Gebelik WHERE Id=@i", ("@i", r["Id"]));
            Log.Yaz("Gebelik Sil", $"{r["Ad Soyad"]} · SAT {(DateTime)r["SAT"]:dd.MM.yyyy}");
            Listele();
        }
    }
}

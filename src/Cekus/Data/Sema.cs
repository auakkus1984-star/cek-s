using System;
using System.Text.RegularExpressions;
using Cekus.Services;
using Microsoft.Data.SqlClient;

namespace Cekus.Data
{
    /// <summary>Veritabanını ve tabloları oluşturur, varsayılan tanımları ekler. Her açılışta güvenle çalışır.</summary>
    public static class Sema
    {
        public static void VeritabaniOlustur(BaglantiBilgisi b)
        {
            if (!Regex.IsMatch(b.Veritabani ?? "", "^[A-Za-z0-9_]+$"))
                throw new InvalidOperationException("Veritabanı adı yalnızca harf, rakam ve alt çizgi içerebilir.");
            try
            {
                using var c = new SqlConnection(b.Cumle("master"));
                c.Open();
                using var cmd = new SqlCommand("SELECT DB_ID(@n)", c);
                cmd.Parameters.AddWithValue("@n", b.Veritabani);
                var id = cmd.ExecuteScalar();
                if (id == null || id is DBNull)
                {
                    using var olustur = new SqlCommand($"CREATE DATABASE [{b.Veritabani}]", c);
                    olustur.ExecuteNonQuery();
                }
            }
            catch (SqlException)
            {
                // master'a yetki yoksa veritabanı önceden oluşturulmuş olabilir; doğrudan bağlanmayı deneriz.
            }
        }

        static readonly string[] Tablolar =
        {
// ---------------------------------------------------------------- Sistem
@"IF OBJECT_ID(N'dbo.Kullanici') IS NULL
CREATE TABLE dbo.Kullanici(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    KullaniciAdi NVARCHAR(50) NOT NULL UNIQUE,
    TcKimlikNo NVARCHAR(11) NULL,
    Ad NVARCHAR(50) NULL,
    Soyad NVARCHAR(50) NULL,
    AdSoyad NVARCHAR(100) NOT NULL,
    SifreHash NVARCHAR(200) NOT NULL,
    Yonetici BIT NOT NULL DEFAULT 1,
    Aktif BIT NOT NULL DEFAULT 1,
    Onaylandi BIT NOT NULL DEFAULT 1,
    HataliGiris INT NOT NULL DEFAULT 0,
    SifreDegistirmeli BIT NOT NULL DEFAULT 0,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

@"IF COL_LENGTH(N'dbo.Kullanici', N'DysKullaniciAdi') IS NULL
ALTER TABLE dbo.Kullanici ADD DysKullaniciAdi NVARCHAR(100) NULL",

@"IF OBJECT_ID(N'dbo.Ayar') IS NULL
CREATE TABLE dbo.Ayar(
    Anahtar NVARCHAR(50) NOT NULL PRIMARY KEY,
    Deger NVARCHAR(400) NULL,
    Aciklama NVARCHAR(400) NULL)",

@"IF OBJECT_ID(N'dbo.Dosya') IS NULL
CREATE TABLE dbo.Dosya(
    Anahtar NVARCHAR(50) NOT NULL PRIMARY KEY,
    Ad NVARCHAR(200) NULL,
    Veri VARBINARY(MAX) NOT NULL,
    Tarih DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

@"IF OBJECT_ID(N'dbo.YedekKayit') IS NULL
CREATE TABLE dbo.YedekKayit(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Tarih DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Dosya NVARCHAR(400) NULL,
    Tur NVARCHAR(30) NOT NULL,
    Kullanici NVARCHAR(50) NULL,
    Bilgisayar NVARCHAR(100) NULL,
    Basarili BIT NOT NULL DEFAULT 0,
    Hata NVARCHAR(1000) NULL)",

@"IF OBJECT_ID(N'dbo.IslemLog') IS NULL
CREATE TABLE dbo.IslemLog(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    Tarih DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Kullanici NVARCHAR(50) NULL,
    Islem NVARCHAR(100) NOT NULL,
    Detay NVARCHAR(MAX) NULL)",

// ---------------------------------------------------------------- Tanımlar
@"IF OBJECT_ID(N'dbo.IzlemTakvimi') IS NULL
CREATE TABLE dbo.IzlemTakvimi(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Tur NVARCHAR(10) NOT NULL,
    Sira INT NOT NULL,
    Ad NVARCHAR(60) NOT NULL,
    BaslangicGun INT NOT NULL,
    BitisGun INT NOT NULL,
    Takip BIT NOT NULL DEFAULT 1)",

@"IF OBJECT_ID(N'dbo.ApYontem') IS NULL
CREATE TABLE dbo.ApYontem(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Ad NVARCHAR(80) NOT NULL UNIQUE,
    KontrolGun INT NOT NULL DEFAULT 0,
    Aktif BIT NOT NULL DEFAULT 1)",

@"IF OBJECT_ID(N'dbo.Malzeme') IS NULL
CREATE TABLE dbo.Malzeme(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Ad NVARCHAR(100) NOT NULL UNIQUE,
    Birim NVARCHAR(20) NOT NULL DEFAULT N'Adet',
    KritikSeviye DECIMAL(18,2) NOT NULL DEFAULT 0,
    Aktif BIT NOT NULL DEFAULT 1)",

@"IF OBJECT_ID(N'dbo.EgitimKonu') IS NULL
CREATE TABLE dbo.EgitimKonu(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Ad NVARCHAR(100) NOT NULL UNIQUE)",

// ---------------------------------------------------------------- Danışanlar
@"IF OBJECT_ID(N'dbo.Kisi') IS NULL
CREATE TABLE dbo.Kisi(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    TcKimlikNo NVARCHAR(11) NULL,
    Ad NVARCHAR(50) NOT NULL,
    Soyad NVARCHAR(50) NOT NULL,
    DogumTarihi DATE NULL,
    Cinsiyet NVARCHAR(10) NULL,
    Telefon NVARCHAR(20) NULL,
    Mahalle NVARCHAR(100) NULL,
    Adres NVARCHAR(300) NULL,
    AileHekimligi NVARCHAR(150) NULL,
    Uyruk NVARCHAR(30) NULL,
    AnneKisiId INT NULL REFERENCES dbo.Kisi(Id),
    Notlar NVARCHAR(1000) NULL,
    Aktif BIT NOT NULL DEFAULT 1,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Guncelleyen NVARCHAR(50) NULL,
    GuncellemeTarihi DATETIME2 NULL)",

@"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Kisi_Tc')
CREATE UNIQUE INDEX UX_Kisi_Tc ON dbo.Kisi(TcKimlikNo) WHERE TcKimlikNo IS NOT NULL",

// ---------------------------------------------------------------- Gebe / lohusa
@"IF OBJECT_ID(N'dbo.Gebelik') IS NULL
CREATE TABLE dbo.Gebelik(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    KisiId INT NOT NULL REFERENCES dbo.Kisi(Id),
    SonAdetTarihi DATE NOT NULL,
    TahminiDogumTarihi DATE NOT NULL,
    Gravida INT NULL,
    Parite INT NULL,
    Abortus INT NULL,
    YasayanCocuk INT NULL,
    KanGrubu NVARCHAR(10) NULL,
    Riskli BIT NOT NULL DEFAULT 0,
    RiskNedeni NVARCHAR(400) NULL,
    Durum NVARCHAR(30) NOT NULL DEFAULT N'Devam ediyor',
    SonucTarihi DATE NULL,
    DogumSekli NVARCHAR(30) NULL,
    DogumYeri NVARCHAR(150) NULL,
    DogumHaftasi INT NULL,
    BebekSayisi INT NULL,
    Notlar NVARCHAR(1000) NULL,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

@"IF OBJECT_ID(N'dbo.GebeIzlem') IS NULL
CREATE TABLE dbo.GebeIzlem(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    GebelikId INT NOT NULL REFERENCES dbo.Gebelik(Id) ON DELETE CASCADE,
    Tarih DATE NOT NULL,
    IzlemNo INT NULL,
    Kilo DECIMAL(5,1) NULL,
    Tansiyon NVARCHAR(10) NULL,
    Hemoglobin DECIMAL(4,1) NULL,
    IdrarProtein NVARCHAR(20) NULL,
    DemirDestegi BIT NOT NULL DEFAULT 0,
    DVitamini BIT NOT NULL DEFAULT 0,
    TdAsi NVARCHAR(10) NULL,
    TehlikeIsareti NVARCHAR(300) NULL,
    Yapan NVARCHAR(100) NULL,
    Notlar NVARCHAR(1000) NULL,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

@"IF OBJECT_ID(N'dbo.LohusaIzlem') IS NULL
CREATE TABLE dbo.LohusaIzlem(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    GebelikId INT NOT NULL REFERENCES dbo.Gebelik(Id) ON DELETE CASCADE,
    Tarih DATE NOT NULL,
    IzlemNo INT NULL,
    Tansiyon NVARCHAR(10) NULL,
    Ates DECIMAL(4,1) NULL,
    Kanama NVARCHAR(40) NULL,
    Emzirme NVARCHAR(40) NULL,
    RuhSagligi NVARCHAR(60) NULL,
    ApDanismanligi BIT NOT NULL DEFAULT 0,
    DemirDestegi BIT NOT NULL DEFAULT 0,
    DVitamini BIT NOT NULL DEFAULT 0,
    TehlikeIsareti NVARCHAR(300) NULL,
    Yapan NVARCHAR(100) NULL,
    Notlar NVARCHAR(1000) NULL,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

// ---------------------------------------------------------------- Bebek / çocuk / ergen
@"IF OBJECT_ID(N'dbo.CocukIzlem') IS NULL
CREATE TABLE dbo.CocukIzlem(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    KisiId INT NOT NULL REFERENCES dbo.Kisi(Id),
    Tarih DATE NOT NULL,
    IzlemAdi NVARCHAR(60) NULL,
    Kilo DECIMAL(6,3) NULL,
    Boy DECIMAL(5,1) NULL,
    BasCevresi DECIMAL(4,1) NULL,
    Beslenme NVARCHAR(40) NULL,
    TopukKani BIT NOT NULL DEFAULT 0,
    KalcaTaramasi NVARCHAR(30) NULL,
    IsitmeTaramasi NVARCHAR(30) NULL,
    DVitamini BIT NOT NULL DEFAULT 0,
    DemirDestegi BIT NOT NULL DEFAULT 0,
    Gelisim NVARCHAR(300) NULL,
    ErgenKonular NVARCHAR(300) NULL,
    Yapan NVARCHAR(100) NULL,
    Notlar NVARCHAR(1000) NULL,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

// ---------------------------------------------------------------- Üreme sağlığı
@"IF OBJECT_ID(N'dbo.ApKayit') IS NULL
CREATE TABLE dbo.ApKayit(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    KisiId INT NOT NULL REFERENCES dbo.Kisi(Id),
    Tarih DATE NOT NULL,
    Yontem NVARCHAR(80) NOT NULL,
    Islem NVARCHAR(40) NOT NULL,
    MalzemeId INT NULL REFERENCES dbo.Malzeme(Id),
    Miktar DECIMAL(18,2) NULL,
    SonrakiKontrol DATE NULL,
    Yapan NVARCHAR(100) NULL,
    Notlar NVARCHAR(1000) NULL,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

@"IF OBJECT_ID(N'dbo.MalzemeHareket') IS NULL
CREATE TABLE dbo.MalzemeHareket(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    MalzemeId INT NOT NULL REFERENCES dbo.Malzeme(Id),
    Tarih DATE NOT NULL,
    Tur NVARCHAR(20) NOT NULL,
    Miktar DECIMAL(18,2) NOT NULL,
    Aciklama NVARCHAR(300) NULL,
    ApKayitId INT NULL REFERENCES dbo.ApKayit(Id) ON DELETE CASCADE,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

@"IF OBJECT_ID(N'dbo.Sevk') IS NULL
CREATE TABLE dbo.Sevk(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    KisiId INT NOT NULL REFERENCES dbo.Kisi(Id),
    Tarih DATE NOT NULL,
    Bolum NVARCHAR(30) NOT NULL,
    Neden NVARCHAR(300) NOT NULL,
    Kurum NVARCHAR(150) NULL,
    Aciliyet NVARCHAR(20) NULL,
    Durum NVARCHAR(30) NOT NULL DEFAULT N'Dönüş bekleniyor',
    DonusTarihi DATE NULL,
    Sonuc NVARCHAR(500) NULL,
    Yapan NVARCHAR(100) NULL,
    Notlar NVARCHAR(1000) NULL,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

@"IF OBJECT_ID(N'dbo.DysEvrak') IS NULL
CREATE TABLE dbo.DysEvrak(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    KullaniciId INT NOT NULL REFERENCES dbo.Kullanici(Id) ON DELETE CASCADE,
    Tarih DATE NOT NULL,
    Tur NVARCHAR(40) NOT NULL,
    Sayi NVARCHAR(100) NULL,
    Konu NVARCHAR(300) NOT NULL,
    Ilgili NVARCHAR(150) NULL,
    SonTarih DATE NULL,
    Durum NVARCHAR(20) NOT NULL DEFAULT N'Açık',
    Notlar NVARCHAR(1000) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",

@"IF OBJECT_ID(N'dbo.Egitim') IS NULL
CREATE TABLE dbo.Egitim(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Tarih DATE NOT NULL,
    Konu NVARCHAR(100) NOT NULL,
    HedefGrup NVARCHAR(60) NULL,
    Yer NVARCHAR(150) NULL,
    KatilimciKadin INT NOT NULL DEFAULT 0,
    KatilimciErkek INT NOT NULL DEFAULT 0,
    SureDakika INT NULL,
    Egitimci NVARCHAR(150) NULL,
    Notlar NVARCHAR(1000) NULL,
    KayitEden NVARCHAR(50) NULL,
    KayitTarihi DATETIME2 NOT NULL DEFAULT SYSDATETIME())",
        };

        static readonly (string Anahtar, string Deger, string Aciklama)[] Ayarlar =
        {
            ("KurumAdi", "ADANA İL SAĞLIK MÜDÜRLÜĞÜ", "Raporların başlığında görünen kurum adı"),
            ("BirimAdi", "ÇOCUK, ERGEN, KADIN VE ÜREME SAĞLIĞI (ÇEKÜS) BİRİMİ", "Raporlarda kurum adının altında görünen birim adı"),
            ("AzamiKullanici", "10", "Programı kullanabilecek en fazla aktif kullanıcı sayısı"),
            ("HataliGirisSiniri", "5", "Kaç hatalı şifre denemesinden sonra şifrenin sıfırlanacağı"),
            ("SifirlamaSifresi", "12345", "Hatalı giriş sınırı aşılınca atanan geçici şifre (girişte yenisi istenir)"),
            ("OtomatikSifreSifirlama", "1", "1 = sınır aşılınca şifre otomatik geçici şifreye döner; 0 = hesap kilitlenir, başka bir kullanıcı Kullanıcılar ekranından sıfırlar"),
            ("YeniKayitOnayGerekli", "1", "1 = kendi kaydını oluşturan personel, kayıtlı bir kullanıcı onaylayana kadar giriş yapamaz; 0 = hemen girebilir"),
            ("DysAdresi", "https://dys.saglik.gov.tr", "Bakanlık Doküman Yönetim Sistemi (DYS) giriş adresi; değişirse buradan güncelleyin"),
            ("YaklasanGun", "14", "İzlem takviminde kaç gün sonra başlayacak izlemlerin 'yaklaşan' olarak gösterileceği"),
            ("KacirilanGun", "60", "İzlem takviminde son kaç günde süresi geçen izlemlerin 'kaçırılan' olarak gösterileceği"),
            ("YuksekTansiyon", "140/90", "Bu değer ve üstündeki gebe/lohusa tansiyonunda uyarı verilir"),
            ("DusukHemoglobin", "11", "Bu değerin altındaki gebe hemoglobininde anemi uyarısı verilir (g/dL)"),
            ("Imza1Baslik", "Hazırlayan", "1. imza bloğu başlığı"),
            ("Imza1Ad", "", "1. imza: ad soyad"),
            ("Imza1Unvan", "ÇEKÜS Birim Personeli", "1. imza: unvan"),
            ("Imza2Baslik", "Kontrol Eden", "2. imza bloğu başlığı"),
            ("Imza2Ad", "", "2. imza: ad soyad"),
            ("Imza2Unvan", "ÇEKÜS Birim Sorumlusu", "2. imza: unvan"),
            ("Imza3Baslik", "Onaylayan", "3. imza bloğu başlığı"),
            ("Imza3Ad", "", "3. imza: ad soyad"),
            ("Imza3Unvan", "Toplum Sağlığı Merkezi Sorumlusu", "3. imza: unvan"),
        };

        // Gebe: son adet tarihinden itibaren gün. Diğerleri: doğum tarihinden itibaren gün.
        // Kaynak: Sağlık Bakanlığı Doğum Öncesi Bakım (2018), Doğum Sonu Bakım (2018) ve
        // Bebek, Çocuk, Ergen İzlem Protokolleri (2018). Tanımlar ekranından değiştirilebilir.
        static readonly (string Tur, int Sira, string Ad, int Bas, int Bit, bool Takip)[] Takvim =
        {
            ("Gebe", 1, "1. izlem (ilk 14 hafta)", 0, 104, true),
            ("Gebe", 2, "2. izlem (18-24. hafta)", 126, 174, true),
            ("Gebe", 3, "3. izlem (28-32. hafta)", 196, 230, true),
            ("Gebe", 4, "4. izlem (36-38. hafta)", 252, 272, true),

            ("Lohusa", 1, "1-3. izlem (ilk 24 saat, hastanede)", 0, 1, false),
            ("Lohusa", 4, "4. izlem (2-5. gün)", 2, 5, true),
            ("Lohusa", 5, "5. izlem (13-17. gün)", 13, 17, true),
            ("Lohusa", 6, "6. izlem (30-42. gün)", 30, 42, true),

            ("Bebek", 1, "Doğumda (hastanede)", 0, 0, false),
            ("Bebek", 2, "İlk hafta (1-10. gün)", 1, 10, true),
            ("Bebek", 3, "15. gün", 11, 29, true),
            ("Bebek", 4, "41. gün", 30, 59, true),
            ("Bebek", 5, "2. ay", 60, 89, true),
            ("Bebek", 6, "3. ay", 90, 115, true),
            ("Bebek", 7, "4. ay", 120, 150, true),
            ("Bebek", 8, "6. ay", 180, 210, true),
            ("Bebek", 9, "9. ay", 250, 290, true),

            ("Çocuk", 10, "12. ay", 365, 394, true),
            ("Çocuk", 11, "18. ay", 481, 570, true),
            ("Çocuk", 12, "24. ay", 661, 760, true),
            ("Çocuk", 13, "30. ay", 841, 930, true),
            ("Çocuk", 14, "36. ay", 1021, 1110, true),
            ("Çocuk", 15, "4. yaş (48. ay)", 1321, 1530, true),
            ("Çocuk", 16, "5. yaş (60. ay)", 1681, 1890, true),
            ("Çocuk", 17, "6. yaş", 2040, 2405, true),
            ("Çocuk", 18, "7. yaş", 2405, 2770, true),
            ("Çocuk", 19, "8. yaş", 2770, 3135, true),
            ("Çocuk", 20, "9. yaş", 3135, 3500, true),

            ("Ergen", 21, "10. yaş", 3652, 4017, true),
            ("Ergen", 22, "11. yaş", 4017, 4382, true),
            ("Ergen", 23, "12. yaş", 4382, 4748, true),
            ("Ergen", 24, "13. yaş", 4748, 5113, true),
            ("Ergen", 25, "14. yaş", 5113, 5478, true),
            ("Ergen", 26, "15. yaş", 5478, 5844, true),
            ("Ergen", 27, "16. yaş", 5844, 6209, true),
            ("Ergen", 28, "17. yaş", 6209, 6574, true),
            ("Ergen", 29, "18. yaş", 6574, 6939, true),
        };

        public static void Olustur()
        {
            using var c = Db.Ac();
            foreach (var sql in Tablolar)
                Db.Calistir(c, null, sql);

            foreach (var (a, d, acik) in Ayarlar)
                Db.Calistir(c, null,
                    "IF NOT EXISTS(SELECT 1 FROM Ayar WHERE Anahtar=@a) INSERT INTO Ayar(Anahtar,Deger,Aciklama) VALUES(@a,@d,@k)",
                    ("@a", a), ("@d", d), ("@k", acik));

            if (Convert.ToInt32(Db.Deger(c, null, "SELECT COUNT(*) FROM IzlemTakvimi")) == 0)
                foreach (var t in Takvim)
                    Db.Calistir(c, null, "INSERT INTO IzlemTakvimi(Tur,Sira,Ad,BaslangicGun,BitisGun,Takip) VALUES(@t,@s,@a,@b,@e,@k)",
                        ("@t", t.Tur), ("@s", t.Sira), ("@a", t.Ad), ("@b", t.Bas), ("@e", t.Bit), ("@k", t.Takip));

            if (Convert.ToInt32(Db.Deger(c, null, "SELECT COUNT(*) FROM Malzeme")) == 0)
                Db.Calistir(c, null, @"INSERT INTO Malzeme(Ad,Birim,KritikSeviye) VALUES
                    (N'Kondom', N'Adet', 100),
                    (N'Oral kontraseptif (OKS)', N'Siklus', 20),
                    (N'Rahim içi araç (RİA)', N'Adet', 5),
                    (N'3 aylık enjeksiyon', N'Flakon', 10),
                    (N'1 aylık enjeksiyon', N'Flakon', 10),
                    (N'Deri altı implant', N'Adet', 2),
                    (N'Acil kontraseptif', N'Kutu', 5)");

            if (Convert.ToInt32(Db.Deger(c, null, "SELECT COUNT(*) FROM ApYontem")) == 0)
                Db.Calistir(c, null, @"INSERT INTO ApYontem(Ad,KontrolGun) VALUES
                    (N'Kondom', 90),
                    (N'Oral kontraseptif (OKS)', 90),
                    (N'Rahim içi araç (RİA)', 42),
                    (N'3 aylık enjeksiyon', 84),
                    (N'1 aylık enjeksiyon', 30),
                    (N'Deri altı implant', 90),
                    (N'Tüp ligasyonu (sevk)', 0),
                    (N'Vazektomi (sevk)', 0),
                    (N'Acil kontrasepsiyon', 0),
                    (N'Yalnız danışmanlık', 0)");

            if (Convert.ToInt32(Db.Deger(c, null, "SELECT COUNT(*) FROM EgitimKonu")) == 0)
                Db.Calistir(c, null, @"INSERT INTO EgitimKonu(Ad) VALUES
                    (N'Gebelikte beslenme ve bakım'), (N'Doğuma hazırlık'), (N'Anne sütü ve emzirme'),
                    (N'Doğum sonu bakım'), (N'Yenidoğan ve bebek bakımı'), (N'Aile planlaması'),
                    (N'Ergen sağlığı'), (N'Evlilik öncesi danışmanlık'), (N'Üreme sağlığı / CYBE'),
                    (N'Menopoz'), (N'Kanser taramaları'), (N'Diğer')");
        }
    }
}

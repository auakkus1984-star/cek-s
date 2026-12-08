using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cekus.Data;
using Microsoft.Data.SqlClient;

namespace Cekus.Services
{
    /// <summary>Bu bilgisayardaki SQL Server bağlantı ayarı (kullanıcı profilinde, şifre DPAPI ile korunur).</summary>
    public class BaglantiBilgisi
    {
        public string Sunucu { get; set; } = @".\SQLEXPRESS";
        public string Veritabani { get; set; } = "Cekus";
        public bool WindowsKimlik { get; set; } = true;
        public string Kullanici { get; set; } = "";
        public string SifreKorunmus { get; set; } = "";

        public string Sifre
        {
            get
            {
                if (string.IsNullOrEmpty(SifreKorunmus)) return "";
                try
                {
                    var b = ProtectedData.Unprotect(Convert.FromBase64String(SifreKorunmus), null, DataProtectionScope.CurrentUser);
                    return Encoding.UTF8.GetString(b);
                }
                catch { return ""; }
            }
            set
            {
                SifreKorunmus = string.IsNullOrEmpty(value) ? "" :
                    Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
            }
        }

        public string Cumle(string veritabani = null)
        {
            var b = new SqlConnectionStringBuilder
            {
                DataSource = Sunucu,
                InitialCatalog = veritabani ?? Veritabani,
                IntegratedSecurity = WindowsKimlik,
                TrustServerCertificate = true,
                ConnectTimeout = 8,
                ApplicationName = "Cekus"
            };
            b.Encrypt = SqlConnectionEncryptOption.Optional;
            if (!WindowsKimlik)
            {
                b.UserID = Kullanici;
                b.Password = Sifre;
            }
            return b.ConnectionString;
        }

        static string Dosya => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AyYazilim", "Cekus", "baglanti.json");

        public static BaglantiBilgisi Oku()
        {
            try
            {
                if (!File.Exists(Dosya)) return null;
                return JsonSerializer.Deserialize<BaglantiBilgisi>(File.ReadAllText(Dosya));
            }
            catch { return null; }
        }

        public void Kaydet()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Dosya));
            File.WriteAllText(Dosya, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    public static class Guvenlik
    {
        const int Tekrar = 100_000;

        public static string Hashle(string sifre)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var h = Rfc2898DeriveBytes.Pbkdf2(sifre, salt, Tekrar, HashAlgorithmName.SHA256, 32);
            return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(h);
        }

        public static bool Dogrula(string sifre, string kayit)
        {
            try
            {
                var p = (kayit ?? "").Split(':');
                if (p.Length != 2) return false;
                var salt = Convert.FromBase64String(p[0]);
                var h = Rfc2898DeriveBytes.Pbkdf2(sifre, salt, Tekrar, HashAlgorithmName.SHA256, 32);
                return CryptographicOperations.FixedTimeEquals(h, Convert.FromBase64String(p[1]));
            }
            catch { return false; }
        }
    }

    public static class TcKimlik
    {
        /// <summary>T.C. kimlik numarası algoritma kontrolü (11 hane, ilk hane 0 değil, 10. ve 11. hane kontrolü).</summary>
        public static bool Gecerli(string tc)
        {
            if (string.IsNullOrEmpty(tc) || tc.Length != 11 || !tc.All(char.IsDigit) || tc[0] == '0') return false;
            var d = tc.Select(c => c - '0').ToArray();
            int tek = d[0] + d[2] + d[4] + d[6] + d[8];
            int cift = d[1] + d[3] + d[5] + d[7];
            int h10 = ((tek * 7 - cift) % 10 + 10) % 10;
            int h11 = (d.Take(10).Sum()) % 10;
            return d[9] == h10 && d[10] == h11;
        }
    }

    public enum GirisSonucu { Basarili, SifreDegistirmeli, Hatali, Sifirlandi, Kilitli, OnayBekliyor, Pasif, Bulunamadi }

    /// <summary>TC + şifre ile giriş, hatalı deneme sayacı, geçici şifreye sıfırlama ve kendi kaydını oluşturma.</summary>
    public static class KullaniciServisi
    {
        public static int Sinir => (int)AyarServisi.Sayi("HataliGirisSiniri", 5);
        public static string GeciciSifre => AyarServisi.Al("SifirlamaSifresi", "12345");

        public static bool HicKullaniciYok() => Convert.ToInt32(Db.Deger("SELECT COUNT(*) FROM Kullanici")) == 0;

        /// <summary>Programı aynı anda kullanabilecek en fazla aktif kullanıcı sayısı (varsayılan 10).</summary>
        public static int AzamiKullanici => Math.Max(1, (int)AyarServisi.Sayi("AzamiKullanici", 10));

        public static int AktifKullaniciSayisi() => Convert.ToInt32(Db.Deger("SELECT COUNT(*) FROM Kullanici WHERE Aktif=1"));

        public static void OturumAc(DataRow r)
        {
            Oturum.KullaniciId = (int)r["Id"];
            Oturum.AdSoyad = (string)r["AdSoyad"];
            Oturum.KullaniciAdi = Oturum.AdSoyad.Length > 50 ? Oturum.AdSoyad.Substring(0, 50) : Oturum.AdSoyad;
            Oturum.Yonetici = true; // ÇEKÜS: herkes eşit yetkili
        }

        public static (GirisSonucu Sonuc, int KalanHak, DataRow Kayit) GirisYap(string tc, string sifre)
        {
            var dt = Db.Tablo(@"SELECT Id, AdSoyad, SifreHash, Yonetici, Aktif, Onaylandi, HataliGiris, SifreDegistirmeli
                                FROM Kullanici WHERE TcKimlikNo=@t OR KullaniciAdi=@t", ("@t", tc));
            if (dt.Rows.Count == 0) return (GirisSonucu.Bulunamadi, 0, null);
            var r = dt.Rows[0];
            int id = (int)r["Id"];
            int hatali = (int)r["HataliGiris"];
            bool otomatik = AyarServisi.Al("OtomatikSifreSifirlama", "1") == "1";

            if (!otomatik && hatali >= Sinir) return (GirisSonucu.Kilitli, 0, r);

            if (!Guvenlik.Dogrula(sifre, (string)r["SifreHash"]))
            {
                hatali++;
                if (hatali >= Sinir)
                {
                    if (otomatik)
                    {
                        Db.Calistir("UPDATE Kullanici SET SifreHash=@s, HataliGiris=0, SifreDegistirmeli=1 WHERE Id=@i",
                            ("@s", Guvenlik.Hashle(GeciciSifre)), ("@i", id));
                        Db.Calistir("INSERT INTO IslemLog(Kullanici,Islem,Detay) VALUES(@k,N'Şifre Sıfırlandı',@d)",
                            ("@k", r["AdSoyad"]), ("@d", $"{Sinir} hatalı deneme sonrası geçici şifreye döndü ({Environment.MachineName})"));
                        return (GirisSonucu.Sifirlandi, 0, r);
                    }
                    Db.Calistir("UPDATE Kullanici SET HataliGiris=@h WHERE Id=@i", ("@h", hatali), ("@i", id));
                    Db.Calistir("INSERT INTO IslemLog(Kullanici,Islem,Detay) VALUES(@k,N'Hesap Kilitlendi',@d)",
                        ("@k", r["AdSoyad"]), ("@d", $"{Sinir} hatalı deneme ({Environment.MachineName})"));
                    return (GirisSonucu.Kilitli, 0, r);
                }
                Db.Calistir("UPDATE Kullanici SET HataliGiris=@h WHERE Id=@i", ("@h", hatali), ("@i", id));
                return (GirisSonucu.Hatali, Sinir - hatali, r);
            }

            Db.Calistir("UPDATE Kullanici SET HataliGiris=0 WHERE Id=@i", ("@i", id));
            if (!(bool)r["Onaylandi"]) return (GirisSonucu.OnayBekliyor, 0, r);
            if (!(bool)r["Aktif"]) return (GirisSonucu.Pasif, 0, r);
            return ((bool)r["SifreDegistirmeli"] ? GirisSonucu.SifreDegistirmeli : GirisSonucu.Basarili, 0, r);
        }

        public static string SifreKurali(string sifre, string tekrar)
        {
            if (sifre.Length < 6) return "Şifre en az 6 karakter olmalı.";
            if (sifre == GeciciSifre) return $"Geçici şifre ({GeciciSifre}) kullanılamaz, yeni bir şifre belirleyin.";
            if (sifre != tekrar) return "Şifreler aynı değil.";
            return null;
        }

        public static void SifreBelirle(int id, string sifre)
        {
            Db.Calistir("UPDATE Kullanici SET SifreHash=@s, SifreDegistirmeli=0, HataliGiris=0 WHERE Id=@i",
                ("@s", Guvenlik.Hashle(sifre)), ("@i", id));
        }

        /// <summary>Personelin kendi kaydını oluşturması. ÇEKÜS'te bütün kullanıcılar eşit yetkilidir (en fazla AzamiKullanici kişi).</summary>
        public static (bool Ilk, bool Aktif) KayitOl(string ad, string soyad, string tc, string sifre)
        {
            bool ilk = HicKullaniciYok();
            if (Convert.ToInt32(Db.Deger("SELECT COUNT(*) FROM Kullanici WHERE TcKimlikNo=@t OR KullaniciAdi=@t", ("@t", tc))) > 0)
                throw new InvalidOperationException("Bu T.C. kimlik numarasıyla zaten bir kullanıcı kaydı var.");
            if (AktifKullaniciSayisi() >= AzamiKullanici)
                throw new InvalidOperationException($"Program en fazla {AzamiKullanici} kullanıcı içindir ve bu sayı dolmuştur. " +
                    "Ayrılan bir personelin hesabı 'Kullanıcılar' ekranından pasif yapılırsa yeni kayıt açılabilir.");
            bool aktif = ilk || AyarServisi.Al("YeniKayitOnayGerekli", "1") != "1";
            var adSoyad = $"{ad} {soyad}";
            Db.Calistir(@"INSERT INTO Kullanici(KullaniciAdi,TcKimlikNo,Ad,Soyad,AdSoyad,SifreHash,Yonetici,Aktif,Onaylandi)
                          VALUES(@t,@t,@a,@s,@as,@h,@y,@ak,@ak)",
                ("@t", tc), ("@a", ad), ("@s", soyad), ("@as", adSoyad), ("@h", Guvenlik.Hashle(sifre)), ("@y", true), ("@ak", aktif));
            Db.Calistir("INSERT INTO IslemLog(Kullanici,Islem,Detay) VALUES(@k,N'Yeni Kayıt',@d)",
                ("@k", adSoyad), ("@d", (ilk ? "İlk kullanıcı" : aktif ? "Aktif olarak" : "Onay bekliyor") + $" ({Environment.MachineName})"));
            return (ilk, aktif);
        }
    }

    /// <summary>Kurum logosunu veritabanında saklar; böylece tüm bilgisayarlarda aynı logo görünür.</summary>
    public static class LogoServisi
    {
        /// <summary>Kurumun yüklediği logo; yüklenmemişse programla gelen Sağlık Bakanlığı logosu.</summary>
        public static System.Windows.Media.Imaging.BitmapImage Getir() => Yuklenen() ?? Varsayilan();

        public static System.Windows.Media.Imaging.BitmapImage Varsayilan()
        {
            try
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/bakanlik-logo.png"));
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        public static System.Windows.Media.Imaging.BitmapImage Yuklenen()
        {
            try
            {
                if (Db.Deger("SELECT Veri FROM Dosya WHERE Anahtar=N'Logo'") is not byte[] veri || veri.Length == 0) return null;
                var bmp = new System.Windows.Media.Imaging.BitmapImage();
                using var ms = new MemoryStream(veri);
                bmp.BeginInit();
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        public static void Kaydet(string dosya)
        {
            var veri = File.ReadAllBytes(dosya);
            if (veri.Length > 3 * 1024 * 1024) throw new InvalidOperationException("Logo dosyası en fazla 3 MB olabilir.");
            Db.Calistir(@"IF EXISTS(SELECT 1 FROM Dosya WHERE Anahtar=N'Logo')
                              UPDATE Dosya SET Veri=@v, Ad=@a, Tarih=SYSDATETIME() WHERE Anahtar=N'Logo'
                          ELSE INSERT INTO Dosya(Anahtar,Ad,Veri) VALUES(N'Logo',@a,@v)",
                ("@v", veri), ("@a", Path.GetFileName(dosya)));
            Log.Yaz("Logo", "Kurum logosu güncellendi: " + Path.GetFileName(dosya));
        }

        public static void Sil()
        {
            Db.Calistir("DELETE FROM Dosya WHERE Anahtar=N'Logo'");
            Log.Yaz("Logo", "Kurum logosu kaldırıldı");
        }
    }

    /// <summary>Kullanıcı bir hücreyi düzenlerken başka biri aynı hücreyi değiştirmişse fırlatılır.</summary>
    public class CakismaException : Exception
    {
        public decimal? MevcutSaat { get; }
        public string MevcutIsaret { get; }
        public string Kim { get; }
        public DateTime? Zaman { get; }

        public CakismaException(decimal? saat, string isaret, string kim, DateTime? zaman)
            : base("Bu hücre başka bir kullanıcı tarafından değiştirildi.")
        {
            MevcutSaat = saat;
            MevcutIsaret = isaret;
            Kim = kim;
            Zaman = zaman;
        }
    }

    public static class Oturum
    {
        public static int KullaniciId { get; set; }
        public static string KullaniciAdi { get; set; } = "";
        public static string AdSoyad { get; set; } = "";
        public static bool Yonetici { get; set; }
    }

    public static class Log
    {
        public static void Yaz(string islem, string detay)
        {
            try
            {
                Db.Calistir("INSERT INTO IslemLog(Kullanici,Islem,Detay) VALUES(@k,@i,@d)",
                    ("@k", Oturum.KullaniciAdi), ("@i", islem), ("@d", detay));
            }
            catch { /* log yazılamazsa iş akışı durmasın */ }
        }

        public static void Yaz(SqlConnection c, SqlTransaction tx, string islem, string detay)
        {
            Db.Calistir(c, tx, "INSERT INTO IslemLog(Kullanici,Islem,Detay) VALUES(@k,@i,@d)",
                ("@k", Oturum.KullaniciAdi), ("@i", islem), ("@d", detay));
        }
    }

    public static class AyarServisi
    {
        static Dictionary<string, string> _d = new();
        static readonly CultureInfo Tr = new("tr-TR");

        public static void Yukle()
        {
            var dt = Db.Tablo("SELECT Anahtar, Deger FROM Ayar");
            _d = dt.Rows.Cast<DataRow>().ToDictionary(r => (string)r["Anahtar"], r => r["Deger"] as string ?? "");
        }

        public static string Al(string anahtar, string varsayilan = "")
            => _d.TryGetValue(anahtar, out var x) && !string.IsNullOrWhiteSpace(x) ? x.Trim() : varsayilan;

        public static decimal Sayi(string anahtar, decimal varsayilan)
        {
            var s = Al(anahtar, "").Replace('.', ',');
            return decimal.TryParse(s, NumberStyles.Number, Tr, out var d) ? d : varsayilan;
        }
    }
}

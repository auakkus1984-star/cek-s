using System;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using Cekus.Data;
using Microsoft.Data.SqlClient;

namespace Cekus.Services
{
    /// <summary>
    /// SQL Server yedekleri. Yedekler sunucu bilgisayarda SQL Server'ın kendi yedek klasörüne yazılır:
    ///  - Otomatik günlük yedek: Cekus_Gunluk_01..31.bak (ayın günü; her ay üzerine yazılır → son ~31 gün saklanır)
    ///  - Aylık arşiv: Cekus_Aylik_YYYY_AA.bak (her ayın ilk yedeği; silinmez)
    ///  - Elle / kapanış yedekleri: tarih-saatli dosya
    /// Otomatik yedeği, programı açık olan herhangi bir bilgisayar günde bir kez tetikler (Express'te SQL Agent yoktur).
    /// </summary>
    public static class YedekServisi
    {
        public static string Klasor()
        {
            var o = Db.Deger("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(400))") as string;
            if (string.IsNullOrWhiteSpace(o)) throw new InvalidOperationException("SQL Server yedek klasörü bulunamadı.");
            return o.TrimEnd('\\');
        }

        public static DateTime? SonYedek() => Db.Deger("SELECT MAX(Tarih) FROM YedekKayit WHERE Basarili=1") as DateTime?;

        static void Calistir(string dosyaYolu, string ad)
        {
            var db = Db.Deger("SELECT DB_NAME()") as string ?? "Cekus";
            using var c = Db.Ac();
            using var cmd = new SqlCommand($"BACKUP DATABASE [{db.Replace("]", "]]")}] TO DISK = @y WITH INIT, NAME = @n", c) { CommandTimeout = 900 };
            cmd.Parameters.AddWithValue("@y", dosyaYolu);
            cmd.Parameters.AddWithValue("@n", ad);
            cmd.ExecuteNonQuery();
        }

        static int Kayit(string tur, string dosya, bool basarili, string hata = null) =>
            Convert.ToInt32(Db.Deger(@"INSERT INTO YedekKayit(Dosya,Tur,Kullanici,Bilgisayar,Basarili,Hata) OUTPUT INSERTED.Id
                                      VALUES(@d,@t,@k,@b,@s,@h)",
                ("@d", dosya), ("@t", tur), ("@k", Oturum.KullaniciAdi), ("@b", Environment.MachineName), ("@s", basarili), ("@h", hata)));

        /// <summary>Elle, kapanış veya geri yükleme öncesi yedek. Dosya yolunu döndürür.</summary>
        public static string Yedekle(string tur)
        {
            var etiket = tur.Replace(" ", "").Replace("ı", "i").Replace("ş", "s").Replace("ğ", "g").Replace("ü", "u").Replace("ö", "o").Replace("ç", "c");
            var yol = Path.Combine(Klasor(), $"Cekus_{etiket}_{DateTime.Now:yyyyMMdd_HHmm}.bak");
            try
            {
                Calistir(yol, "Cekus " + tur);
                Kayit(tur, yol, true);
                Log.Yaz("Yedek", $"{tur} yedek alındı: {yol}");
                return yol;
            }
            catch (Exception ex)
            {
                try { Kayit(tur, yol, false, ex.Message); } catch { }
                throw;
            }
        }

        /// <summary>Son 20 saatte otomatik yedek alınmamışsa alır (başka bir bilgisayar o an alıyorsa atlar). Arka planda çağrılır.</summary>
        public static void OtomatikGerekirseYedekle()
        {
            var talep = Db.Deger(@"
                SET XACT_ABORT ON;
                BEGIN TRAN;
                DECLARE @id INT = NULL;
                IF NOT EXISTS (SELECT 1 FROM YedekKayit WITH (UPDLOCK, HOLDLOCK)
                               WHERE Tur = N'Otomatik'
                                 AND ((Basarili = 1 AND Tarih > DATEADD(HOUR, -20, SYSDATETIME()))
                                   OR (Basarili = 0 AND Hata IS NULL AND Tarih > DATEADD(MINUTE, -60, SYSDATETIME()))))
                BEGIN
                    INSERT INTO YedekKayit(Tur, Kullanici, Bilgisayar, Basarili) VALUES (N'Otomatik', @k, @b, 0);
                    SET @id = CAST(SCOPE_IDENTITY() AS INT);
                END
                COMMIT;
                SELECT @id;", ("@k", Oturum.KullaniciAdi), ("@b", Environment.MachineName));
            if (talep == null) return;
            int id = Convert.ToInt32(talep);

            var klasor = Klasor();
            var simdi = DateTime.Now;
            var gunluk = Path.Combine(klasor, $"Cekus_Gunluk_{simdi:dd}.bak");
            try
            {
                Calistir(gunluk, "Cekus günlük yedek");
                Db.Calistir("UPDATE YedekKayit SET Basarili=1, Dosya=@d, Tarih=SYSDATETIME() WHERE Id=@i", ("@d", gunluk), ("@i", id));

                var buAyArsiv = Convert.ToInt32(Db.Deger("SELECT COUNT(*) FROM YedekKayit WHERE Tur=N'Aylık' AND Basarili=1 AND YEAR(Tarih)=@y AND MONTH(Tarih)=@a",
                    ("@y", simdi.Year), ("@a", simdi.Month)));
                if (buAyArsiv == 0)
                {
                    var aylik = Path.Combine(klasor, $"Cekus_Aylik_{simdi:yyyy_MM}.bak");
                    Calistir(aylik, "Cekus aylık arşiv");
                    Kayit("Aylık", aylik, true);
                }
            }
            catch (Exception ex)
            {
                Db.Calistir("UPDATE YedekKayit SET Hata=@h, Dosya=@d WHERE Id=@i", ("@h", ex.Message), ("@d", gunluk), ("@i", id));
            }
        }

        /// <summary>Program, SQL Server ile aynı bilgisayarda mı çalışıyor?</summary>
        public static bool SunucudaMi()
        {
            var b = BaglantiBilgisi.Oku();
            if (b == null) return false;
            var s = (b.Sunucu ?? "").Split('\\')[0].Trim().ToUpperInvariant();
            return s == "." || s == "(LOCAL)" || s == "LOCALHOST" || s == "127.0.0.1" || s == Environment.MachineName.ToUpperInvariant();
        }

        public static void KlasoruAc()
        {
            if (!SunucudaMi()) throw new InvalidOperationException("Yedek klasörü sunucu bilgisayardadır. Bu işlemi sunucu bilgisayarda yapın.\n\nKlasör: " + Klasor());
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Klasor() + "\"") { UseShellExecute = true });
        }

        /// <summary>
        /// Seçilen yedeği geri yükler. Yalnızca sunucu bilgisayarda, SQL Server yöneticisi olan Windows kullanıcısıyla (kurulumu yapan) çalışır.
        /// Önce mevcut veritabanının güvenlik yedeğini alır.
        /// </summary>
        public static void GeriYukle(string yedekDosyasi)
        {
            if (!SunucudaMi()) throw new InvalidOperationException("Geri yükleme yalnızca sunucu bilgisayarda yapılabilir.");
            var db = Db.Deger("SELECT DB_NAME()") as string ?? "Cekus";
            var b = BaglantiBilgisi.Oku();

            Yedekle("Geri yukleme oncesi");

            var yonetici = new BaglantiBilgisi { Sunucu = b.Sunucu, Veritabani = "master", WindowsKimlik = true };
            SqlConnection.ClearAllPools();
            try
            {
                using var c = new SqlConnection(yonetici.Cumle("master"));
                c.Open();
                var q = db.Replace("]", "]]");
                void K(string sql, string param = null)
                {
                    using var cmd = new SqlCommand(sql, c) { CommandTimeout = 1800 };
                    if (param != null) cmd.Parameters.AddWithValue("@y", param);
                    cmd.ExecuteNonQuery();
                }
                K($"ALTER DATABASE [{q}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
                try
                {
                    K($"RESTORE DATABASE [{q}] FROM DISK = @y WITH REPLACE", yedekDosyasi);
                }
                finally
                {
                    K($"ALTER DATABASE [{q}] SET MULTI_USER");
                }
                try { K($"USE [{q}]; IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'cekus') ALTER USER [cekus] WITH LOGIN = [cekus]"); } catch { }
            }
            catch (SqlException ex) when (ex.Number == 262 || ex.Number == 5011 || ex.Number == 3110 || ex.Number == 18456)
            {
                throw new InvalidOperationException("Geri yükleme için SQL Server yönetici yetkisi gerekiyor. Programı, sunucu kurulumunu yapan Windows kullanıcısıyla açıp tekrar deneyin.\n\n" + ex.Message);
            }
            finally
            {
                SqlConnection.ClearAllPools();
            }
            Log.Yaz("Geri Yükleme", "Veritabanı yedekten geri yüklendi: " + yedekDosyasi);
        }
    }

    /// <summary>
    /// Program güncellemesi: yönetici yeni sürümü kendi bilgisayarına kurup "dağıt" der; program dosyası veritabanına yüklenir.
    /// Diğer bilgisayarlar açılışta daha yeni sürümü görünce indirir ve kendini günceller.
    /// </summary>
    public static class GuncellemeServisi
    {
        public static Version Surum => typeof(GuncellemeServisi).Assembly.GetName().Version ?? new Version(1, 0, 0, 0);

        public static string SurumYazi(Version v) => v == null ? "-" : $"{v.Major}.{v.Minor}.{v.Build}";

        static Version Kisa(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

        public static (Version Surum, long Boyut, DateTime Tarih)? Sunucudaki()
        {
            var dt = Db.Tablo("SELECT Ad, DATALENGTH(Veri) AS Boyut, Tarih FROM Dosya WHERE Anahtar=N'Program'");
            if (dt.Rows.Count == 0) return null;
            if (!Version.TryParse(dt.Rows[0]["Ad"] as string ?? "", out var v)) return null;
            return (Kisa(v), Convert.ToInt64(dt.Rows[0]["Boyut"]), (DateTime)dt.Rows[0]["Tarih"]);
        }

        public static bool BuSurumDahaYeni()
        {
            var s = Sunucudaki();
            return s == null || Kisa(Surum) > s.Value.Surum;
        }

        /// <summary>Bu bilgisayarda çalışan program dosyasını veritabanına yükler.</summary>
        public static void Dagit()
        {
            var yol = Environment.ProcessPath;
            if (string.IsNullOrEmpty(yol) || !File.Exists(yol)) throw new InvalidOperationException("Program dosyası bulunamadı.");
            byte[] veri;
            using (var fs = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var ms = new MemoryStream())
            {
                fs.CopyTo(ms);
                veri = ms.ToArray();
            }
            using var c = Db.Ac();
            using var cmd = new SqlCommand(@"IF EXISTS(SELECT 1 FROM Dosya WHERE Anahtar=N'Program')
                                                UPDATE Dosya SET Veri=@v, Ad=@a, Tarih=SYSDATETIME() WHERE Anahtar=N'Program'
                                            ELSE INSERT INTO Dosya(Anahtar,Ad,Veri) VALUES(N'Program',@a,@v)", c) { CommandTimeout = 900 };
            cmd.Parameters.Add("@v", SqlDbType.VarBinary, -1).Value = veri;
            cmd.Parameters.AddWithValue("@a", Kisa(Surum).ToString());
            cmd.ExecuteNonQuery();
            Log.Yaz("Güncelleme", $"Sürüm {SurumYazi(Surum)} tüm bilgisayarlara dağıtıma açıldı ({veri.Length / 1048576} MB)");
        }

        /// <summary>
        /// Veritabanında daha yeni sürüm varsa kullanıcıya sorar, indirir ve güncelleyiciyi başlatır.
        /// true dönerse program kapanmalıdır (güncelleyici kapandıktan sonra yeni sürümü açar).
        /// </summary>
        public static bool KontrolEtVeGuncelle()
        {
            var s = Sunucudaki();
            if (s == null || s.Value.Surum <= Kisa(Surum)) return false;
            var cevap = MessageBox.Show(
                $"Programın yeni sürümü hazır.\n\nBu bilgisayardaki sürüm: {SurumYazi(Surum)}\nYeni sürüm: {SurumYazi(s.Value.Surum)} ({s.Value.Tarih:dd.MM.yyyy})\n\nŞimdi güncellensin mi? (Yaklaşık 1 dakika sürer, program kendiliğinden yeniden açılır.)",
                "Güncelleme", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (cevap != MessageBoxResult.Yes) return false;

            var hedef = Environment.ProcessPath;
            var klasor = Path.GetDirectoryName(hedef);
            var gecici = Path.GetTempPath();
            var yeni = Path.Combine(gecici, "Cekus_yeni.exe");
            var veri = Db.Deger("SELECT Veri FROM Dosya WHERE Anahtar=N'Program'") as byte[];
            if (veri == null || veri.Length < 1024) throw new InvalidOperationException("Güncelleme dosyası okunamadı.");
            File.WriteAllBytes(yeni, veri);

            bool yazilabilir;
            try
            {
                var t = Path.Combine(klasor, ".yazma_testi");
                File.WriteAllText(t, "x");
                File.Delete(t);
                yazilabilir = true;
            }
            catch { yazilabilir = false; }

            var pid = Environment.ProcessId;
            var betik = Path.Combine(gecici, "Cekus_guncelle.cmd");
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine(":bekle");
            sb.AppendLine($"tasklist /FI \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul && (timeout /t 1 /nobreak >nul & goto bekle)");
            sb.AppendLine($"copy /Y \"{yeni}\" \"{hedef}\" >nul");
            sb.AppendLine($"start \"\" \"{hedef}\"");
            sb.AppendLine($"del \"{yeni}\" >nul 2>&1");
            sb.AppendLine("del \"%~f0\" >nul 2>&1");
            File.WriteAllText(betik, sb.ToString(), new UTF8Encoding(false));

            var psi = new ProcessStartInfo("cmd.exe", $"/c \"\"{betik}\"\"") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
            if (!yazilabilir) psi.Verb = "runas";
            try { Process.Start(psi); }
            catch (System.ComponentModel.Win32Exception)
            {
                MessageBox.Show("Güncelleme için yönetici izni verilmedi. Program eski sürümle açılacak.", "Güncelleme", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            return true;
        }
    }
}

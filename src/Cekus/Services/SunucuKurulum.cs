using System;
using System.IO;
using System.Threading;
using Cekus.Data;
using Microsoft.Data.SqlClient;

namespace Cekus.Services
{
    /// <summary>
    /// Setup'ın "Sunucu bilgisayar" seçeneğinde çağrılır:  Cekus.exe --sunucu-kur "&lt;ayar dosyası&gt;"
    /// Ayar dosyasının 1. satırı: cekus SQL kullanıcısının şifresi. Sonuç "&lt;ayar dosyası&gt;.sonuc" dosyasına yazılır.
    /// Windows kimliğiyle (kurulum yönetici olarak çalışır) .\SQLEXPRESS'e bağlanıp veritabanını, kullanıcıyı ve tabloları oluşturur,
    /// bu bilgisayar için bağlantı ayarını kaydeder.
    /// </summary>
    public static class SunucuKurulum
    {
        public const string Ornek = @".\SQLEXPRESS";
        public const string Veritabani = "Cekus";
        public const string SqlKullanici = "cekus";

        public static int Calistir(string ayarDosyasi)
        {
            var sonucDosyasi = ayarDosyasi + ".sonuc";
            try
            {
                var sifre = File.ReadAllLines(ayarDosyasi)[0];
                if (string.IsNullOrWhiteSpace(sifre)) throw new InvalidOperationException("Veritabanı şifresi boş.");

                var yonetici = new BaglantiBilgisi { Sunucu = Ornek, Veritabani = Veritabani, WindowsKimlik = true };

                // SQL Server hizmeti yeni başlamış olabilir: 2 dakikaya kadar bağlanmayı dene
                Exception son = null;
                for (int i = 0; i < 24; i++)
                {
                    try
                    {
                        using var dene = new SqlConnection(yonetici.Cumle("master"));
                        dene.Open();
                        son = null;
                        break;
                    }
                    catch (Exception ex) { son = ex; Thread.Sleep(5000); }
                }
                if (son != null) throw new InvalidOperationException("SQL Server'a bağlanılamadı: " + son.Message);

                using (var c = new SqlConnection(yonetici.Cumle("master")))
                {
                    c.Open();
                    Komut(c, $"IF DB_ID(N'{Veritabani}') IS NULL CREATE DATABASE [{Veritabani}]");
                    using (var cmd = new SqlCommand(
                        $@"IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'{SqlKullanici}')
                               EXEC(N'CREATE LOGIN [{SqlKullanici}] WITH PASSWORD = ' + @s + N', CHECK_POLICY = OFF, DEFAULT_DATABASE = [{Veritabani}]')
                           ELSE
                               EXEC(N'ALTER LOGIN [{SqlKullanici}] WITH PASSWORD = ' + @s + N', CHECK_POLICY = OFF')", c))
                    {
                        cmd.Parameters.AddWithValue("@s", "N'" + sifre.Replace("'", "''") + "'");
                        cmd.ExecuteNonQuery();
                    }
                }

                using (var c = new SqlConnection(yonetici.Cumle()))
                {
                    c.Open();
                    Komut(c, $"IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'{SqlKullanici}') CREATE USER [{SqlKullanici}] FOR LOGIN [{SqlKullanici}]");
                    Komut(c, $"ALTER ROLE db_owner ADD MEMBER [{SqlKullanici}]");
                }

                Db.BaglantiCumlesi = yonetici.Cumle();
                Sema.Olustur();

                // Bu bilgisayardaki programın bağlantı ayarı (kurulumu yapan kullanıcı için)
                var b = new BaglantiBilgisi { Sunucu = Ornek, Veritabani = Veritabani, WindowsKimlik = false, Kullanici = SqlKullanici };
                b.Sifre = sifre;
                b.Kaydet();

                File.WriteAllText(sonucDosyasi, "OK", new System.Text.UTF8Encoding(true));
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(sonucDosyasi, ex.Message, new System.Text.UTF8Encoding(true)); } catch { }
                return 1;
            }
        }

        static void Komut(SqlConnection c, string sql)
        {
            using var cmd = new SqlCommand(sql, c) { CommandTimeout = 120 };
            cmd.ExecuteNonQuery();
        }
    }
}

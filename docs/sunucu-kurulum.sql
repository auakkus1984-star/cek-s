-- ============================================================
-- ÇEKÜS Birim Takip Programı - Sunucu hazırlık betiği
-- SQL Server Management Studio'da (SSMS) sunucu bilgisayarda,
-- yönetici olarak çalıştırın. Tablolar program ilk açıldığında
-- kendiliğinden oluşturulur; bu betik yalnızca veritabanını ve
-- 10 kullanıcının ağ üzerinden bağlanacağı SQL hesabını açar.
-- ============================================================

IF DB_ID(N'Cekus') IS NULL
    CREATE DATABASE [Cekus];
GO

-- Aşağıdaki şifreyi mutlaka değiştirin!
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'cekus')
    CREATE LOGIN [cekus] WITH PASSWORD = N'Degistir_Bunu_2026!', CHECK_POLICY = ON, DEFAULT_DATABASE = [Cekus];
GO

USE [Cekus];
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'cekus')
    CREATE USER [cekus] FOR LOGIN [cekus];
GO

-- Program ilk açılışta tablo oluşturduğu için db_owner veriyoruz.
ALTER ROLE db_owner ADD MEMBER [cekus];
GO

-- ------------------------------------------------------------
-- YEDEKLEME ÖRNEĞİ (günlük çalıştırılması önerilir):
-- BACKUP DATABASE [Cekus] TO DISK = N'D:\Yedek\Cekus.bak' WITH INIT, COMPRESSION;
-- (Express sürümde COMPRESSION desteklenmez; o durumda kaldırın.)
-- ------------------------------------------------------------

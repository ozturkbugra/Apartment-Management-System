-- =============================================================
-- Adım 1: Çoklu Bina, Daire Sakin Geçmişi ve Dükkan Desteği
-- Veritabanı: ApartmanMuhasebe_07122026 (SQL Server instance: BUGRA)
-- Idempotent script: Birden fazla kez çalıştırılsa da hata vermez.
-- =============================================================

-- 1. KullaniciBinalar ara tablosu (1 kullanıcı -> N bina)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'KullaniciBinalar')
BEGIN
    CREATE TABLE [dbo].[KullaniciBinalar]
    (
        [KullaniciBinaID] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [KullaniciID]     INT               NOT NULL,
        [BinaID]          INT               NOT NULL,
        [VarsayilanMi]    BIT               NOT NULL CONSTRAINT [DF_KullaniciBinalar_VarsayilanMi] DEFAULT (0),
        [Durum]           NVARCHAR(1)       NOT NULL CONSTRAINT [DF_KullaniciBinalar_Durum] DEFAULT ('A'),
        [KayitTarihi]     DATETIME          NOT NULL CONSTRAINT [DF_KullaniciBinalar_KayitTarihi] DEFAULT (GETDATE())
    );

    CREATE UNIQUE INDEX [IX_KullaniciBinalar_Kullanici_Bina]
        ON [dbo].[KullaniciBinalar] ([KullaniciID], [BinaID]);
END
GO

-- Mevcut Kullanicilar kayıtlarını (BinaID dolu olanları) KullaniciBinalar'a aktar
INSERT INTO [dbo].[KullaniciBinalar] ([KullaniciID], [BinaID], [VarsayilanMi], [Durum])
SELECT k.[KullaniciID], k.[BinaID], 1, ISNULL(k.[Durum], 'A')
FROM [dbo].[Kullanicilar] k
WHERE k.[BinaID] IS NOT NULL
  AND NOT EXISTS (
      SELECT 1
      FROM [dbo].[KullaniciBinalar] kb
      WHERE kb.[KullaniciID] = k.[KullaniciID]
        AND kb.[BinaID] = k.[BinaID]
  );
GO

-- 2. DaireSakinGecmisi tablosu (kiracı / malik değişim arşivi ve makbuz tarih filtresi)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'DaireSakinGecmisi')
BEGIN
    CREATE TABLE [dbo].[DaireSakinGecmisi]
    (
        [ID]              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [DaireID]         INT               NOT NULL,
        [AdSoyad]         NVARCHAR(MAX)     NULL,
        [Telefon]         NVARCHAR(20)      NULL,
        [BaslangicTarihi] DATETIME          NOT NULL,
        [BitisTarihi]     DATETIME          NULL,
        [Durum]           NVARCHAR(1)       NOT NULL CONSTRAINT [DF_DaireSakinGecmisi_Durum] DEFAULT ('A')
    );

    CREATE INDEX [IX_DaireSakinGecmisi_DaireID]
        ON [dbo].[DaireSakinGecmisi] ([DaireID], [Durum]);
END
GO

-- 3. Daireler tablosuna DukkanMi kolonu (varsayılan 0 = normal daire)
IF COL_LENGTH('dbo.Daireler', 'DukkanMi') IS NULL
BEGIN
    ALTER TABLE [dbo].[Daireler]
        ADD [DukkanMi] BIT NOT NULL CONSTRAINT [DF_Daireler_DukkanMi] DEFAULT (0);
END
GO

-- 4. Daireler tablosuna GirisKodu (4 haneli PIN) kolonu
IF COL_LENGTH('dbo.Daireler', 'GirisKodu') IS NULL
BEGIN
    ALTER TABLE [dbo].[Daireler]
        ADD [GirisKodu] NVARCHAR(6) NULL;
END
GO

UPDATE [dbo].[Daireler]
SET [GirisKodu] = RIGHT('0000' + CAST((ABS(CHECKSUM(NEWID())) % 9000) + 1000 AS VARCHAR(4)), 4)
WHERE [GirisKodu] IS NULL;
GO

-- 5. Binalar tablosuna DukkanSayisi kolonu (varsayılan 0)
IF COL_LENGTH('dbo.Binalar', 'DukkanSayisi') IS NULL
BEGIN
    ALTER TABLE [dbo].[Binalar]
        ADD [DukkanSayisi] INT NULL CONSTRAINT [DF_Binalar_DukkanSayisi] DEFAULT (0);
END
GO

UPDATE [dbo].[Binalar]
SET [DukkanSayisi] = 0
WHERE [DukkanSayisi] IS NULL;
GO

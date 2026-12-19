-- Makbuz, Gider ve Tahsilat tablolarına IslemTarihi kolonu ekler,
-- mevcut kayıtları kendi belge tarihleriyle doldurur ve ilgili view'ları günceller.
-- Birden fazla kez çalıştırılması güvenlidir (idempotent).

IF OBJECT_ID('dbo.Makbuz', 'U') IS NOT NULL AND COL_LENGTH('dbo.Makbuz', 'IslemTarihi') IS NULL
BEGIN
    ALTER TABLE dbo.Makbuz ADD IslemTarihi DATETIME NULL;
    EXEC('UPDATE dbo.Makbuz SET IslemTarihi = MakbuzTarihi WHERE IslemTarihi IS NULL');
END
GO

IF OBJECT_ID('dbo.Gider', 'U') IS NOT NULL AND COL_LENGTH('dbo.Gider', 'IslemTarihi') IS NULL
BEGIN
    ALTER TABLE dbo.Gider ADD IslemTarihi DATETIME NULL;
    EXEC('UPDATE dbo.Gider SET IslemTarihi = GiderTarih WHERE IslemTarihi IS NULL');
END
GO

IF OBJECT_ID('dbo.Tahsilat', 'U') IS NOT NULL AND COL_LENGTH('dbo.Tahsilat', 'IslemTarihi') IS NULL
BEGIN
    ALTER TABLE dbo.Tahsilat ADD IslemTarihi DATETIME NULL;
    EXEC('UPDATE dbo.Tahsilat SET IslemTarihi = TahsilatTarih WHERE IslemTarihi IS NULL');
END
GO

ALTER VIEW [dbo].[GiderView]
AS
SELECT dbo.Gider.GiderTuruID,
       dbo.GiderTuru.GiderTuruAdi,
       dbo.Gider.BinaID,
       dbo.Gider.Durum,
       dbo.Gider.GiderTarih,
       dbo.Gider.GiderTutar,
       dbo.Gider.GiderAciklama,
       dbo.Gider.GiderID,
       dbo.Binalar.BinaAdi,
       dbo.Gider.GiderNo,
       dbo.Gider.IslemTarihi
FROM dbo.Gider
INNER JOIN dbo.GiderTuru ON dbo.Gider.GiderTuruID = dbo.GiderTuru.GiderTuruID
INNER JOIN dbo.Binalar ON dbo.Gider.BinaID = dbo.Binalar.BinaID;
GO

ALTER VIEW [dbo].[TahsilatView]
AS
SELECT dbo.Tahsilat.TahsilatID,
       dbo.Tahsilat.TahsilatAciklama,
       dbo.Tahsilat.TahsilatTutar,
       dbo.Tahsilat.TahsilatTarih,
       dbo.Tahsilat.BinaID,
       dbo.Binalar.BinaAdi,
       dbo.Tahsilat.Durum,
       dbo.Tahsilat.TahsilatNo,
       dbo.Tahsilat.DemirbasMi,
       dbo.Tahsilat.IslemTarihi
FROM dbo.Binalar
INNER JOIN dbo.Tahsilat ON dbo.Binalar.BinaID = dbo.Tahsilat.BinaID;
GO

ALTER VIEW [dbo].[MakbuzView]
AS
SELECT dbo.Makbuz.MakbuzID,
       dbo.Makbuz.MakbuzNo,
       dbo.Makbuz.BinaID,
       dbo.Binalar.BinaAdi,
       dbo.Makbuz.DaireID,
       dbo.Daireler.DaireNo,
       dbo.Daireler.AdSoyad,
       dbo.Makbuz.MabuzTutar,
       dbo.Makbuz.MakbuzTarihi,
       dbo.Makbuz.Aciklama,
       dbo.Makbuz.Durum,
       dbo.Daireler.Telefon,
       dbo.Daireler.TC,
       dbo.Daireler.DaireDurum,
       dbo.Daireler.Borc,
       dbo.Makbuz.IslemTarihi
FROM dbo.Binalar
INNER JOIN dbo.Makbuz ON dbo.Binalar.BinaID = dbo.Makbuz.BinaID
INNER JOIN dbo.Daireler ON dbo.Makbuz.DaireID = dbo.Daireler.DaireID;
GO

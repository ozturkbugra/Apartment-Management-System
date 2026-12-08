using ApartmanAidatTakip.Models;
using System;
using System.Globalization;
using System.Linq;
using System.Web;
using System.Web.Caching;

namespace ApartmanAidatTakip.Helpers
{
    /// <summary>
    /// BinaID bazlı hafif veritabanı parmak izi üretir ve HttpRuntime.Cache üzerinden
    /// sınırsız ömürlü, değişiklikte otomatik yenilenen özet cache yönetimi sağlar.
    /// </summary>
    public static class BinaCacheHelper
    {
        private class ParmakIziDto
        {
            public int MakbuzSayi { get; set; }
            public int SonMakbuzID { get; set; }
            public decimal MakbuzToplam { get; set; }
            public int GiderSayi { get; set; }
            public int SonGiderID { get; set; }
            public decimal GiderToplam { get; set; }
            public int TahsilatSayi { get; set; }
            public int SonTahsilatID { get; set; }
            public decimal TahsilatToplam { get; set; }
            public int AidatSayi { get; set; }
            public decimal AidatToplam { get; set; }
            public int EkSayi { get; set; }
            public decimal EkToplam { get; set; }
            public decimal BorcToplam { get; set; }
            public int BorcluSayi { get; set; }
            public int KasaSayi { get; set; }
            public decimal AcilisToplam { get; set; }
        }

        private class CacheEnvelope<T>
        {
            public string ParmakIzi { get; set; }
            public T Veri { get; set; }
        }

        public static string ParmakIziGetir(AptVTEntities db, int binaId)
        {
            var fp = db.Database.SqlQuery<ParmakIziDto>(@"
                SELECT
                    (SELECT COUNT(*) FROM Makbuz WHERE BinaID = @p0 AND Durum = 'A') AS MakbuzSayi,
                    (SELECT ISNULL(MAX(MakbuzID), 0) FROM Makbuz WHERE BinaID = @p0 AND Durum = 'A') AS SonMakbuzID,
                    (SELECT ISNULL(SUM(MabuzTutar), 0) FROM Makbuz WHERE BinaID = @p0 AND Durum = 'A') AS MakbuzToplam,
                    (SELECT COUNT(*) FROM Gider WHERE BinaID = @p0 AND Durum = 'A') AS GiderSayi,
                    (SELECT ISNULL(MAX(GiderID), 0) FROM Gider WHERE BinaID = @p0 AND Durum = 'A') AS SonGiderID,
                    (SELECT ISNULL(SUM(GiderTutar), 0) FROM Gider WHERE BinaID = @p0 AND Durum = 'A') AS GiderToplam,
                    (SELECT COUNT(*) FROM Tahsilat WHERE BinaID = @p0 AND Durum = 'A') AS TahsilatSayi,
                    (SELECT ISNULL(MAX(TahsilatID), 0) FROM Tahsilat WHERE BinaID = @p0 AND Durum = 'A') AS SonTahsilatID,
                    (SELECT ISNULL(SUM(TahsilatTutar), 0) FROM Tahsilat WHERE BinaID = @p0 AND Durum = 'A') AS TahsilatToplam,
                    (SELECT COUNT(*) FROM Aidat WHERE BinaID = @p0 AND Durum <> 'S') AS AidatSayi,
                    (SELECT ISNULL(SUM(AidatTutar), 0) FROM Aidat WHERE BinaID = @p0 AND Durum <> 'S') AS AidatToplam,
                    (SELECT COUNT(*) FROM Ek WHERE BinaID = @p0 AND Durum <> 'S') AS EkSayi,
                    (SELECT ISNULL(SUM(EkTutar), 0) FROM Ek WHERE BinaID = @p0 AND Durum <> 'S') AS EkToplam,
                    (SELECT ISNULL(SUM(Borc), 0) FROM Daireler WHERE BinaID = @p0) AS BorcToplam,
                    (SELECT COUNT(*) FROM Daireler WHERE BinaID = @p0 AND Borc > 0) AS BorcluSayi,
                    (SELECT COUNT(*) FROM Kasa WHERE BinaID = @p0) AS KasaSayi,
                    (SELECT ISNULL(SUM(ToplamTutar), 0) FROM AcilisBakiye WHERE BinaID = @p0) AS AcilisToplam
            ", binaId).FirstOrDefault();

            if (fp == null) return "";
            return string.Join("|",
                fp.MakbuzSayi, fp.SonMakbuzID, fp.MakbuzToplam.ToString(CultureInfo.InvariantCulture),
                fp.GiderSayi, fp.SonGiderID, fp.GiderToplam.ToString(CultureInfo.InvariantCulture),
                fp.TahsilatSayi, fp.SonTahsilatID, fp.TahsilatToplam.ToString(CultureInfo.InvariantCulture),
                fp.AidatSayi, fp.AidatToplam.ToString(CultureInfo.InvariantCulture),
                fp.EkSayi, fp.EkToplam.ToString(CultureInfo.InvariantCulture),
                fp.BorcToplam.ToString(CultureInfo.InvariantCulture), fp.BorcluSayi,
                fp.KasaSayi, fp.AcilisToplam.ToString(CultureInfo.InvariantCulture));
        }

        public static T GetOrCompute<T>(AptVTEntities db, int binaId, string cacheKey, Func<T> compute) where T : class
        {
            string parmakIzi = ParmakIziGetir(db, binaId);
            var env = HttpRuntime.Cache[cacheKey] as CacheEnvelope<T>;
            if (env != null && env.ParmakIzi == parmakIzi)
            {
                return env.Veri;
            }

            T veri = compute();
            HttpRuntime.Cache.Insert(
                cacheKey,
                new CacheEnvelope<T> { ParmakIzi = parmakIzi, Veri = veri },
                null,
                Cache.NoAbsoluteExpiration,
                Cache.NoSlidingExpiration);

            return veri;
        }
    }
}

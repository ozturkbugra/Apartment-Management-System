using ApartmanAidatTakip.Models;
using System;
using System.Globalization;
using System.Linq;

namespace ApartmanAidatTakip.Helpers
{
    public class DonemTarihAraligi
    {
        public bool DonemVar { get; set; }
        public DateTime MinTarih { get; set; }
        public DateTime MaxTarih { get; set; }
        public DateTime VarsayilanTarih { get; set; }
        public int SonKasaYil { get; set; }
        public int SonKasaAy { get; set; }
        public string SonKasaDonemAdi { get; set; }
    }

    public static class DonemTarihHelper
    {
        private static readonly CultureInfo TrKultur = new CultureInfo("tr-TR");

        /// <summary>
        /// Bina için en son açılan Kasa dönemine göre işlem yapılabilecek [MinTarih, MaxTarih] aralığını döner.
        /// Yeni ayın dönemi henüz eklenmediyse yalnızca en son eklenen Kasa ayının son gününe kadar işlem yapılabilir.
        /// </summary>
        public static DonemTarihAraligi AktifIslemAraligi(AptVTEntities db, int binaID)
        {
            DateTime bugun = DateTime.Now.Date;
            var sonKasa = db.Kasas
                .AsNoTracking()
                .Where(x => x.BinaID == binaID && x.KasaYil.HasValue && x.AyKodu.HasValue)
                .OrderByDescending(x => x.KasaYil)
                .ThenByDescending(x => x.AyKodu)
                .FirstOrDefault();

            if (sonKasa == null)
            {
                DateTime ayBasi = new DateTime(bugun.Year, bugun.Month, 1);
                return new DonemTarihAraligi
                {
                    DonemVar = false,
                    MinTarih = ayBasi,
                    MaxTarih = bugun,
                    VarsayilanTarih = bugun,
                    SonKasaYil = bugun.Year,
                    SonKasaAy = bugun.Month,
                    SonKasaDonemAdi = bugun.ToString("MMMM yyyy", TrKultur)
                };
            }

            int yil = sonKasa.KasaYil.Value;
            int ay = sonKasa.AyKodu.Value;
            DateTime minTarih = new DateTime(yil, ay, 1);
            DateTime aySonu = new DateTime(yil, ay, DateTime.DaysInMonth(yil, ay));
            DateTime maxTarih = aySonu < bugun ? aySonu : bugun;
            if (maxTarih < minTarih)
            {
                maxTarih = minTarih;
            }

            return new DonemTarihAraligi
            {
                DonemVar = true,
                MinTarih = minTarih,
                MaxTarih = maxTarih,
                VarsayilanTarih = maxTarih,
                SonKasaYil = yil,
                SonKasaAy = ay,
                SonKasaDonemAdi = minTarih.ToString("MMMM yyyy", TrKultur)
            };
        }

        /// <summary>
        /// Seçilen tarihin aktif işlem aralığında olup olmadığını doğrular.
        /// </summary>
        public static bool TarihDogrula(AptVTEntities db, int binaID, DateTime? secilenTarih, out DateTime gecerliTarih, out string hataMesaji)
        {
            var aralik = AktifIslemAraligi(db, binaID);
            if (!secilenTarih.HasValue)
            {
                gecerliTarih = aralik.VarsayilanTarih;
                hataMesaji = null;
                return true;
            }

            DateTime t = secilenTarih.Value.Date;
            DateTime bugun = DateTime.Now.Date;

            if (t > bugun)
            {
                gecerliTarih = aralik.VarsayilanTarih;
                hataMesaji = "Gelecek bir tarihe işlem yapılamaz.";
                return false;
            }

            if (aralik.DonemVar && t > aralik.MaxTarih)
            {
                gecerliTarih = aralik.VarsayilanTarih;
                hataMesaji = string.Format(TrKultur,
                    "{0:MMMM yyyy} dönemi henüz eklenmediği için bu tarihe işlem yapılamaz. Aktif dönem ({1}) aralığı: {2:dd.MM.yyyy} - {3:dd.MM.yyyy}.",
                    t, aralik.SonKasaDonemAdi, aralik.MinTarih, aralik.MaxTarih);
                return false;
            }

            if (t < aralik.MinTarih)
            {
                gecerliTarih = aralik.VarsayilanTarih;
                hataMesaji = string.Format(TrKultur,
                    "Önceki dönemlere ({0:dd.MM.yyyy} öncesine) işlem yapılamaz. Aktif dönem ({1}) aralığı: {0:dd.MM.yyyy} - {2:dd.MM.yyyy}.",
                    aralik.MinTarih, aralik.SonKasaDonemAdi, aralik.MaxTarih);
                return false;
            }

            gecerliTarih = t;
            hataMesaji = null;
            return true;
        }

        /// <summary>
        /// Yalnızca aktif dönem (>= MinTarih) makbuzlarını, önceki ayın son MakbuzNo'sunun üzerine
        /// tarih ve ID sırasıyla numaralandırır. Geçmiş yılların kayıtları taranmaz.
        /// </summary>
        public static void MakbuzNoDuzenle(AptVTEntities db, int binaID)
        {
            var aralik = AktifIslemAraligi(db, binaID);
            DateTime minTarih = aralik.MinTarih;

            int oncekiSonNo = db.Makbuzs
                .Where(x => x.BinaID == binaID && x.Durum == "A" && x.MakbuzTarihi < minTarih)
                .Max(x => (int?)x.MakbuzNo) ?? 0;

            var aktifListe = db.Makbuzs
                .Where(x => x.BinaID == binaID && x.Durum == "A" && x.MakbuzTarihi >= minTarih)
                .OrderBy(x => x.MakbuzTarihi)
                .ThenBy(x => x.MakbuzID)
                .ToList();

            int no = oncekiSonNo;
            foreach (var item in aktifListe)
            {
                no++;
                item.MakbuzNo = no;
            }
            db.SaveChanges();
        }

        /// <summary>
        /// Yalnızca aktif dönem (>= MinTarih) giderlerini, önceki ayın son GiderNo'sunun üzerine
        /// tarih ve ID sırasıyla numaralandırır. Geçmiş yılların kayıtları taranmaz.
        /// </summary>
        public static void GiderNoDuzenle(AptVTEntities db, int binaID)
        {
            var aralik = AktifIslemAraligi(db, binaID);
            DateTime minTarih = aralik.MinTarih;

            int oncekiSonNo = db.Giders
                .Where(x => x.BinaID == binaID && x.Durum == "A" && x.GiderTarih < minTarih)
                .Max(x => (int?)x.GiderNo) ?? 0;

            var aktifListe = db.Giders
                .Where(x => x.BinaID == binaID && x.Durum == "A" && x.GiderTarih >= minTarih)
                .OrderBy(x => x.GiderTarih)
                .ThenBy(x => x.GiderID)
                .ToList();

            int no = oncekiSonNo;
            foreach (var item in aktifListe)
            {
                no++;
                item.GiderNo = no;
            }
            db.SaveChanges();
        }

        /// <summary>
        /// Yalnızca aktif dönem (>= MinTarih) tahsilatlarını, önceki ayın son TahsilatNo'sunun üzerine
        /// tarih ve ID sırasıyla numaralandırır. Geçmiş yılların kayıtları taranmaz.
        /// </summary>
        public static void TahsilatNoDuzenle(AptVTEntities db, int binaID)
        {
            var aralik = AktifIslemAraligi(db, binaID);
            DateTime minTarih = aralik.MinTarih;

            int oncekiSonNo = db.Tahsilats
                .Where(x => x.BinaID == binaID && x.Durum == "A" && x.TahsilatTarih < minTarih)
                .Max(x => (int?)x.TahsilatNo) ?? 0;

            var aktifListe = db.Tahsilats
                .Where(x => x.BinaID == binaID && x.Durum == "A" && x.TahsilatTarih >= minTarih)
                .OrderBy(x => x.TahsilatTarih)
                .ThenBy(x => x.TahsilatID)
                .ToList();

            int no = oncekiSonNo;
            foreach (var item in aktifListe)
            {
                no++;
                item.TahsilatNo = no;
            }
            db.SaveChanges();
        }
    }
}

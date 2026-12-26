using ApartmanAidatTakip.Models;
using System.Collections.Generic;
using System.Linq;

namespace ApartmanAidatTakip.Helpers
{
    public class MakbuzGosterimSatir
    {
        public string AyAdi { get; set; }
        public string YilAdi { get; set; }
        public string Turu { get; set; }
        public decimal Tutar { get; set; }
    }

    /// <summary>
    /// Dairelere (dükkanlar hariç) uygulanan gecikme zammını AidatTanim tablosuyla
    /// karşılaştırarak listeleme ve makbuz gösteriminde ana aidat ile gecikme zammını ayrıştırır.
    /// </summary>
    public static class GecikmeZammiHelper
    {
        public static int AyKoduBul(string ayAdi)
        {
            switch ((ayAdi ?? "").Trim())
            {
                case "Ocak": return 1;
                case "Şubat": return 2;
                case "Mart": return 3;
                case "Nisan": return 4;
                case "Mayıs": return 5;
                case "Haziran": return 6;
                case "Temmuz": return 7;
                case "Ağustos": return 8;
                case "Eylül": return 9;
                case "Ekim": return 10;
                case "Kasım": return 11;
                case "Aralık": return 12;
                default: return 0;
            }
        }

        public static Dictionary<long, decimal> TanimHaritasiGetir(AptVTEntities db, int binaID)
        {
            return db.AidatTanims
                .AsNoTracking()
                .Where(x => x.BinaID == binaID)
                .ToList()
                .ToDictionary(x => (long)x.AidatYil * 100L + x.AidatAy, x => x.Tutar);
        }

        public static void Hesapla(
            Aidat aidat,
            bool dukkanMi,
            IDictionary<long, decimal> tanimMap,
            out decimal anaTutar,
            out decimal gecikmeTutari)
        {
            anaTutar = aidat?.AidatTutar ?? 0m;
            gecikmeTutari = 0m;

            if (aidat == null || dukkanMi || aidat.ZamEklendiMi != "E" || !aidat.AidatYil.HasValue || tanimMap == null)
            {
                return;
            }

            int ayKodu = AyKoduBul(aidat.AidatAy);
            if (ayKodu <= 0)
            {
                return;
            }

            long key = (long)aidat.AidatYil.Value * 100L + ayKodu;
            if (tanimMap.TryGetValue(key, out decimal tanimTutar) && tanimTutar > 0m && anaTutar > tanimTutar)
            {
                gecikmeTutari = anaTutar - tanimTutar;
                anaTutar = tanimTutar;
            }
        }

        public static List<MakbuzGosterimSatir> MakbuzSatirlariniHazirla(
            AptVTEntities db,
            int binaID,
            int daireNo,
            bool dukkanMi,
            IEnumerable<MakbuzSatirView> satirlar)
        {
            var sonuc = new List<MakbuzGosterimSatir>();
            if (satirlar == null)
            {
                return sonuc;
            }

            var satirList = satirlar.ToList();
            Dictionary<long, decimal> tanimMap = null;
            HashSet<long> zamliDonemler = null;

            if (!dukkanMi && satirList.Any(x => x.EkMiAidatMi == "A" && x.YilAdi.HasValue))
            {
                tanimMap = TanimHaritasiGetir(db, binaID);
                zamliDonemler = new HashSet<long>(
                    db.Aidats.AsNoTracking()
                        .Where(x => x.BinaID == binaID && x.DaireNo == daireNo && x.ZamEklendiMi == "E" && x.AidatYil.HasValue)
                        .Select(x => new { x.AidatYil, x.AidatAy })
                        .ToList()
                        .Select(x => new { Yil = x.AidatYil.Value, Ay = AyKoduBul(x.AidatAy) })
                        .Where(x => x.Ay > 0)
                        .Select(x => (long)x.Yil * 100L + x.Ay));
            }

            foreach (var item in satirList)
            {
                decimal satirTutar = item.Tutar ?? 0m;
                decimal gecikmeTutari = 0m;
                string ayAdi = item.AyAdi ?? "N/A";
                string yilAdi = item.YilAdi?.ToString() ?? "N/A";
                string tur = item.EkMiAidatMi == "E"
                    ? "Demirbaş"
                    : (item.EkMiAidatMi == "A" ? "Aidat" : item.EkMiAidatMi);

                if (!dukkanMi && item.EkMiAidatMi == "A" && item.YilAdi.HasValue && tanimMap != null && zamliDonemler != null)
                {
                    int ayKodu = AyKoduBul(item.AyAdi);
                    if (ayKodu > 0)
                    {
                        long key = (long)item.YilAdi.Value * 100L + ayKodu;
                        if (zamliDonemler.Contains(key)
                            && tanimMap.TryGetValue(key, out decimal tanimTutar)
                            && tanimTutar > 0m
                            && satirTutar > tanimTutar)
                        {
                            gecikmeTutari = satirTutar - tanimTutar;
                            satirTutar = tanimTutar;
                        }
                    }
                }

                sonuc.Add(new MakbuzGosterimSatir
                {
                    AyAdi = ayAdi,
                    YilAdi = yilAdi,
                    Turu = tur,
                    Tutar = satirTutar
                });

                if (gecikmeTutari > 0m)
                {
                    sonuc.Add(new MakbuzGosterimSatir
                    {
                        AyAdi = ayAdi,
                        YilAdi = yilAdi,
                        Turu = "Gecikme Zammı",
                        Tutar = gecikmeTutari
                    });
                }
            }

            return sonuc;
        }
    }
}

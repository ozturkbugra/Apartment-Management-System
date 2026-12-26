using ApartmanAidatTakip.Models;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;

namespace ApartmanAidatTakip.Helpers
{
    public class OdemeTakvimiVerisi
    {
        public string AidatJson { get; set; }
        public string EkJson { get; set; }
        public string OdemeJson { get; set; }
    }

    public static class OdemeTakvimiHelper
    {
        private class DonemItem
        {
            public int? Yil { get; set; }
            public string Ay { get; set; }
            public string Durum { get; set; }
            public decimal? Tutar { get; set; }
        }

        public static OdemeTakvimiVerisi Hazirla(
            AptVTEntities db,
            int binaId,
            int daireId,
            int daireNo,
            List<Makbuz> makbuzlar = null,
            List<MakbuzSatirView> satirlar = null,
            bool sadeceAktifSakinDonemleri = false)
        {
            if (makbuzlar == null)
            {
                makbuzlar = db.Makbuzs.AsNoTracking()
                    .Where(x => x.BinaID == binaId && x.DaireID == daireId && x.Durum == "A" && x.MakbuzTarihi != null)
                    .ToList();
            }

            var makbuzIdler = makbuzlar.Select(m => m.MakbuzID).Distinct().ToList();

            if (satirlar == null)
            {
                satirlar = makbuzIdler.Count > 0
                    ? db.MakbuzSatirViews.AsNoTracking()
                        .Where(s => s.MakbuzSatirDurum == "A" && s.MakbuzID.HasValue && makbuzIdler.Contains(s.MakbuzID.Value))
                        .ToList()
                    : new List<MakbuzSatirView>();
            }

            var satirByMakbuz = satirlar
                .Where(s => s.MakbuzID.HasValue)
                .GroupBy(s => s.MakbuzID.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            object aidatlarObj;
            object eklerObj;

            if (sadeceAktifSakinDonemleri)
            {
                var odenmeyenAidat = db.Aidats.AsNoTracking()
                    .Where(x => x.BinaID == binaId && x.DaireNo == daireNo && x.Durum == "A")
                    .Select(x => new { x.AidatYil, x.AidatAy, x.Durum, x.AidatTutar })
                    .ToList();

                var odenenAidat = satirlar
                    .Where(s => s.EkMiAidatMi != "E" && s.YilAdi.HasValue && !string.IsNullOrWhiteSpace(s.AyAdi))
                    .Select(s => new { AidatYil = (int?)s.YilAdi.Value, AidatAy = s.AyAdi.Trim(), Durum = "P", AidatTutar = s.Tutar })
                    .ToList();

                aidatlarObj = odenmeyenAidat.Concat(odenenAidat).ToList();

                var odenmeyenEk = db.Eks.AsNoTracking()
                    .Where(x => x.BinaID == binaId && x.DaireNo == daireNo && x.Durum == "A")
                    .Select(x => new { x.EkYil, x.EkAy, x.Durum, x.EkTutar })
                    .ToList();

                var odenenEk = satirlar
                    .Where(s => s.EkMiAidatMi == "E" && s.YilAdi.HasValue && !string.IsNullOrWhiteSpace(s.AyAdi))
                    .Select(s => new { EkYil = (int?)s.YilAdi.Value, EkAy = s.AyAdi.Trim(), Durum = "P", EkTutar = s.Tutar })
                    .ToList();

                eklerObj = odenmeyenEk.Concat(odenenEk).ToList();
            }
            else
            {
                aidatlarObj = db.Aidats.AsNoTracking()
                    .Where(x => x.BinaID == binaId && x.DaireNo == daireNo && (x.Durum == "A" || x.Durum == "P"))
                    .Select(x => new { x.AidatYil, x.AidatAy, x.Durum, x.AidatTutar })
                    .ToList();

                eklerObj = db.Eks.AsNoTracking()
                    .Where(x => x.BinaID == binaId && x.DaireNo == daireNo && (x.Durum == "A" || x.Durum == "P"))
                    .Select(x => new { x.EkYil, x.EkAy, x.Durum, x.EkTutar })
                    .ToList();
            }

            var odemeGunleri = makbuzlar
                .Where(x => x.MakbuzTarihi.HasValue)
                .Select(x =>
                {
                    List<MakbuzSatirView> mSatirlar;
                    var donemler = new List<object>();

                    if (satirByMakbuz.TryGetValue(x.MakbuzID, out mSatirlar))
                    {
                        var gorulen = new HashSet<string>();
                        foreach (var s in mSatirlar)
                        {
                            string ay = (s.AyAdi ?? "").Trim();
                            string yilStr = s.YilAdi.HasValue ? s.YilAdi.Value.ToString() : "";
                            string tur = s.EkMiAidatMi == "E" ? "E" : "A";
                            string temel = (ay + " " + yilStr).Trim();
                            if (string.IsNullOrWhiteSpace(temel)) continue;

                            string etiket = temel + (tur == "E" ? " (Demirbaş)" : "");
                            if (!gorulen.Add(etiket)) continue;

                            donemler.Add(new
                            {
                                ay = ay,
                                yil = s.YilAdi,
                                tur = tur,
                                etiket = etiket
                            });
                        }
                    }

                    return new
                    {
                        yil = x.MakbuzTarihi.Value.Year,
                        ay = x.MakbuzTarihi.Value.Month,
                        gun = x.MakbuzTarihi.Value.Day,
                        tutar = x.MabuzTutar ?? 0m,
                        no = x.MakbuzNo,
                        makbuzId = x.MakbuzID,
                        donemler = donemler
                    };
                })
                .OrderBy(x => x.yil).ThenBy(x => x.ay).ThenBy(x => x.gun).ThenBy(x => x.no)
                .ToList();

            return new OdemeTakvimiVerisi
            {
                AidatJson = JsonConvert.SerializeObject(aidatlarObj),
                EkJson = JsonConvert.SerializeObject(eklerObj),
                OdemeJson = JsonConvert.SerializeObject(odemeGunleri)
            };
        }
    }
}

using System;
using System.Collections.Generic;

namespace ApartmanAidatTakip.Models
{
    public class FinansalRiskAnalizViewModel
    {
        public int SeciliYil { get; set; }
        public List<int> Yillar { get; set; } = new List<int>();

        // Özet KPI'lar
        public decimal YillikToplamGelir { get; set; }
        public decimal YillikAidatGelir { get; set; }
        public decimal YillikDemirbasGelir { get; set; }

        public decimal YillikToplamGider { get; set; }
        public decimal YillikSabitGider { get; set; }
        public decimal YillikEkstraGider { get; set; }

        public decimal YillikNetFark => YillikToplamGelir - YillikToplamGider;
        public decimal GuncelKasa { get; set; }
        public decimal GuncelAidatKasasi { get; set; }
        public decimal GuncelDemirbasKasasi { get; set; }
        public decimal ToplamAcikAlacak { get; set; }

        // Sürdürülebilirlik / "Gelir gideri karşılayacak mı?"
        public int AktifDaireSayisi { get; set; }
        public int OdemeYapacakDaireSayisi { get; set; }
        public decimal BirimAylikAidat { get; set; }
        public decimal BeklenenAylikAidatGeliri { get; set; }
        public decimal TahsilatOraniYuzde { get; set; }
        public decimal TahminiGerceklesenAylikGelir { get; set; }

        public decimal AylikSabitGiderToplami { get; set; }
        public decimal AylikOrtEkstraGider { get; set; }
        public decimal AylikTahminiToplamGider => AylikSabitGiderToplami + AylikOrtEkstraGider;
        public decimal AylikNetOngoru => TahminiGerceklesenAylikGelir - AylikTahminiToplamGider;
        public decimal SabitGiderKarsilamaYuzde { get; set; }
        public decimal TumGiderKarsilamaYuzde { get; set; }
        public decimal KasaSabitGiderAy { get; set; }
        public decimal KasaAcikDayanimAy { get; set; }

        // Genel Risk Skoru (0-100; 100 = En Sağlıklı)
        public int SaglikSkoru { get; set; }
        public string RiskSeviyesi { get; set; }
        public string RiskRenk { get; set; } // success, warning, danger
        public string RiskOzetMesaji { get; set; }
        public string ProjeksiyonKaynakNotu { get; set; }

        // Aylık 12 Elemanlı Seriler
        public List<AylikFinansAnalizSatir> AylikVeriler { get; set; } = new List<AylikFinansAnalizSatir>();

        // Gider Türü Dağılımı
        public List<GiderTurDagilimItem> GiderTurDagilimi { get; set; } = new List<GiderTurDagilimItem>();

        // Sabit Gider Şablonları
        public List<SabitGiderAnalizItem> SabitGiderler { get; set; } = new List<SabitGiderAnalizItem>();

        // Ekstra / Değişken Giderler Zaman Çizelgesi
        public List<EkstraGiderItem> EkstraGiderler { get; set; } = new List<EkstraGiderItem>();

        // Borç Yaşlandırma (Daire sayıları)
        public int BorcsuzDaireSayisi { get; set; }
        public int BirAyBorcluSayisi { get; set; }
        public int IkiUcAyBorcluSayisi { get; set; }
        public int DortVeUstuBorcluSayisi { get; set; }

        // En Yüksek Riskli Daireler
        public List<RiskliDaireItem> RiskliDaireler { get; set; } = new List<RiskliDaireItem>();
    }

    public class AylikFinansAnalizSatir
    {
        public int Ay { get; set; }
        public string AyAdi { get; set; }
        public decimal AidatGelir { get; set; }
        public decimal DemirbasGelir { get; set; }
        public decimal ToplamGelir => AidatGelir + DemirbasGelir;
        public decimal SabitGider { get; set; }
        public decimal EkstraGider { get; set; }
        public decimal ToplamGider => SabitGider + EkstraGider;
        public decimal NetFark => ToplamGelir - ToplamGider;
        public decimal? KasaBakiye { get; set; }
    }

    public class GiderTurDagilimItem
    {
        public string TurAdi { get; set; }
        public decimal Tutar { get; set; }
        public bool DemirbasMi { get; set; }
    }

    public class SabitGiderAnalizItem
    {
        public int SabitGiderID { get; set; }
        public string Aciklama { get; set; }
        public string TurAdi { get; set; }
        public decimal Tutar { get; set; }
        public int? SonOdemeGunu { get; set; }
        public bool BuAyOdendiMi { get; set; }
        public decimal YillikOdenenToplam { get; set; }
        public bool OtomatikTespitMi { get; set; }
    }

    public class EkstraGiderItem
    {
        public int GiderID { get; set; }
        public DateTime? Tarih { get; set; }
        public int Ay { get; set; }
        public string AyAdi { get; set; }
        public string TurAdi { get; set; }
        public string Aciklama { get; set; }
        public decimal Tutar { get; set; }
        public bool DemirbasMi { get; set; }
    }

    public class RiskliDaireItem
    {
        public int DaireID { get; set; }
        public int DaireNo { get; set; }
        public string AdSoyad { get; set; }
        public decimal Borc { get; set; }
        public int GecikenAySayisi { get; set; }
        public DateTime? SonOdemeTarihi { get; set; }
    }
}

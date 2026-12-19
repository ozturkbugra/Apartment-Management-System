using ApartmanAidatTakip.Helpers;
using ApartmanAidatTakip.Models;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Bibliography;
using iTextSharp.text;
using iTextSharp.text.pdf;
using Microsoft.Ajax.Utilities;
using OfficeOpenXml; // EPPlus kütüphanesi
using Org.BouncyCastle.Asn1.Ocsp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;

namespace ApartmanAidatTakip.Controllers
{
    public partial class AnaSayfaController : Controller
    {
        public ActionResult DonemEkle()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "DonemEkle";
            Sabit();

            // Özellik 1: En son eklenen dönemin aidat kayıtlarından EN SIK kullanılan (mod)
            // tutarı aidat kutusuna öneri olarak taşı. Tek bir düşük daire tutarının yanlışlıkla
            // referans alınmasını önlemek için "son kayıt" değil "en çok tekrar eden" tutar seçilir.
            HttpCookie onericookie = Request.Cookies["KullaniciBilgileri"];
            int oneriBinaID = Convert.ToInt32(onericookie.Values["BinaID"]);

            // Öncelik: Aidat Tanımlama'da bu ay için girilmiş tutar. Yoksa son dönemin modu.
            var buAyTanim = AidatTanimBul(oneriBinaID, DateTime.Now.Year, DateTime.Now.Month);
            if (buAyTanim.HasValue)
            {
                ViewBag.OnerilenAidat = TutarYaz(buAyTanim.Value);
                ViewBag.OneriKaynak = "tanim";
                return View();
            }

            var sonDonem = db.Kasas.AsNoTracking()
                .Where(x => x.BinaID == oneriBinaID)
                .OrderByDescending(x => x.KasaYil).ThenByDescending(x => x.AyKodu)
                .FirstOrDefault();

            if (sonDonem != null)
            {
                var sonAyAidatlari = db.Aidats.AsNoTracking()
                    .Where(x => x.BinaID == oneriBinaID && x.Durum == "A"
                                && x.AidatAy == sonDonem.KasaAy && x.AidatYil == sonDonem.KasaYil
                                && x.AidatTutar != null)
                    .Select(x => x.AidatTutar)
                    .ToList();

                if (sonAyAidatlari.Count > 0)
                {
                    decimal modTutar = sonAyAidatlari
                        .GroupBy(x => x)
                        .OrderByDescending(g => g.Count())
                        .ThenByDescending(g => g.Key)
                        .First().Key.Value;

                    ViewBag.OnerilenAidat = TutarYaz(modTutar);
                    ViewBag.OneriKaynak = "mod";
                }
            }

            return View();

        }

        // Binlik ayracı nokta, ondalık yoksa gösterme (ör. 1.500 veya 1.250,50)
        private static string TutarYaz(decimal tutar)
        {
            var tr = new System.Globalization.CultureInfo("tr-TR");
            return (tutar == Math.Floor(tutar)) ? tutar.ToString("#,##0", tr) : tutar.ToString("#,##0.##", tr);
        }

        // Aidat Tanımlama (AidatTanim) tablosundan ilgili bina/yıl/ay için tanımlı aidat; yoksa null.
        private decimal? AidatTanimBul(int BinaID, int yil, int ay)
        {
            return db.AidatTanims.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.AidatYil == yil && x.AidatAy == ay)
                .Select(x => (decimal?)x.Tutar)
                .FirstOrDefault();
        }


        [HttpPost]
        public ActionResult DonemEkle(Aidat aidat, Ek ek)
        {
            // Transaction işlemini en başta başlatıyoruz.
            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                    int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                    int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

                    // 1. VALIDASYONLAR (KONTROLLER)
                    // Bina ayarlarını (YoneticiAidatEkleme bit alanı için) en başta çekiyoruz
                    var binaAyar = db.Binalars.FirstOrDefault(x => x.BinaID == BinaID);

                    // Bu dönem daha önce eklenmiş mi kontrolü (Aidat için)
                    var donemeklendimi = db.Aidats.FirstOrDefault(x => x.BinaID == BinaID && x.AidatAy == aidat.AidatAy && x.AidatYil == aidat.AidatYil && x.Durum == "A");

                    // Açılış bakiyesi kontrolü
                    var acilisbakiyesieklendimi = db.AcilisBakiyes.FirstOrDefault(x => x.BinaID == BinaID);
                    if (acilisbakiyesieklendimi == null)
                    {
                        TempData["Hata"] = "Açılış bakiyesi eklemediğiniz için dönem eklenemedi. Açılış bakiyeniz yoksa 0 olarak ekleyiniz";
                        return View();
                    }

                    // Daire sayısı kontrolü (dükkanlar DaireSayisi kotasına dahil edilmez)
                    var tds = db.Binalars.FirstOrDefault(x => x.BinaID == BinaID);
                    int? tanimlanandairesayisi = tds.DaireSayisi ?? 0;
                    int? eds = db.Dairelers.Count(x => x.BinaID == BinaID && !x.DukkanMi);

                    if (tanimlanandairesayisi != eds)
                    {
                        TempData["Hata"] = "Eksik Daire Sakini Tanımlaması nedeniyle dönem ekleme işlemi gerçekleştirilemedi. Eklemeniz Gereken Daire Sayısı: " + tanimlanandairesayisi;
                        return View();
                    }

                    // Ay Kodu Belirleme
                    int yeniAyKodu = 0;
                    switch (aidat.AidatAy)
                    {
                        case "Ocak": yeniAyKodu = 1; break;
                        case "Şubat": yeniAyKodu = 2; break;
                        case "Mart": yeniAyKodu = 3; break;
                        case "Nisan": yeniAyKodu = 4; break;
                        case "Mayıs": yeniAyKodu = 5; break;
                        case "Haziran": yeniAyKodu = 6; break;
                        case "Temmuz": yeniAyKodu = 7; break;
                        case "Ağustos": yeniAyKodu = 8; break;
                        case "Eylül": yeniAyKodu = 9; break;
                        case "Ekim": yeniAyKodu = 10; break;
                        case "Kasım": yeniAyKodu = 11; break;
                        case "Aralık": yeniAyKodu = 12; break;
                    }

                    // Tarih Kontrolü
                    int buyil = DateTime.Now.Year;
                    int buay = DateTime.Now.Month;

                    if (aidat.AidatYil != buyil || yeniAyKodu != buay)
                    {
                        string cumle = DateTime.Now.ToString("MMMM") + " ayındayız bu ay haricinde dönem ekleyemezsiniz. Ekleyemediğiniz Dönem varsa tüm daireleri tek tek borçlandırmalısınız";
                        TempData["Hata"] = cumle;
                        return View();
                    }

                    // Önceki dönem kontrolü
                    var sonKasaDonemi = db.Kasas.Where(x => x.BinaID == BinaID).OrderByDescending(x => x.KasaYil).ThenByDescending(x => x.AyKodu).FirstOrDefault();
                    if (sonKasaDonemi != null && (aidat.AidatYil < sonKasaDonemi.KasaYil || (aidat.AidatYil == sonKasaDonemi.KasaYil && yeniAyKodu < sonKasaDonemi.AyKodu)))
                    {
                        TempData["Hata"] = "Önceki aylara dönem ekleyemezsiniz!";
                        return View();
                    }

                    // 2. BORÇLANDIRILACAK AYLARI BELİRLE (Özellik 3: atlanan ara ayları da doldur)
                    // En son açılan dönem ile hedef (içinde bulunulan) ay arasındaki TÜM eksik aylar
                    // sırayla borçlandırılır. İlk dönem ise yalnızca hedef ay işlenir.
                    var trKultur = new System.Globalization.CultureInfo("tr-TR");
                    var borclanacakAylar = new List<Tuple<int, int>>(); // (yil, ayKodu)

                    if (sonKasaDonemi == null)
                    {
                        borclanacakAylar.Add(Tuple.Create((int)aidat.AidatYil, yeniAyKodu));
                    }
                    else
                    {
                        var iter = new DateTime(sonKasaDonemi.KasaYil.Value, sonKasaDonemi.AyKodu.Value, 1).AddMonths(1);
                        var hedef = new DateTime((int)aidat.AidatYil, yeniAyKodu, 1);
                        while (iter <= hedef)
                        {
                            borclanacakAylar.Add(Tuple.Create(iter.Year, iter.Month));
                            iter = iter.AddMonths(1);
                        }
                    }

                    // 3. AİDAT EKLEME İŞLEMİ (Peşin Ödeyen Kontrollü, çok aylı)
                    bool aidatEklendi = false;
                    if (aidat.AidatTutar != null && borclanacakAylar.Count > 0)
                    {
                        aidatEklendi = true;
                        var daireler = db.Dairelers.Where(x => x.BinaID == BinaID && !x.DukkanMi).ToList();

                        // Peşin ödeyenleri ilgili tüm yıllar için tek seferde çekiyoruz (Performans için)
                        var ilgiliYillar = borclanacakAylar.Select(t => t.Item1).Distinct().ToList();

                        // YILLIK peşin ödeme: tüm yıl ödenmiş sayılır, o yıla hiç aidat eklenmez (mevcut davranış).
                        var pesinOdeyenlerListesi = db.PesinOdemelers
                                                        .Where(x => x.BinaID == BinaID && ilgiliYillar.Contains(x.Yil))
                                                        .Select(x => new { x.DaireID, x.Yil })
                                                        .ToList();

                        // AYLIK peşin ödeme: yalnızca seçili ay(lar) ödenmiş. O aylar için aidat YİNE eklenir
                        // ama borç artmaz; karşılığında anında (ödenmiş/onaylı) makbuz kesilir.
                        var aylikPesinListesi = db.AylikPesinOdemelers
                                                    .Where(x => x.BinaID == BinaID && ilgiliYillar.Contains(x.Yil))
                                                    .Select(x => new { x.DaireID, x.Yil, x.Ay })
                                                    .ToList();

                        // Aylık peşin ödeyen daire başına kesilecek makbuz satırlarını biriktiriyoruz (DaireID -> (ayAdi, yil, tutar)).
                        var pesinMakbuzKalemleri = new Dictionary<int, List<Tuple<string, int, decimal>>>();

                        // AİDAT TANIMLARI (AidatTanim): ara aylar kendi tanımlı tutarıyla borçlandırılır
                        // (tanım yoksa girilen tutar). Hedef ayda girilen tutar esastır. Kullanılan tutar
                        // tanım tablosuna da yazılır (yoksa eklenir, farklıysa güncellenir).
                        var aidatTanimlari = db.AidatTanims
                                                .Where(x => x.BinaID == BinaID && ilgiliYillar.Contains(x.AidatYil))
                                                .ToList();
                        var kullanilanTutarlar = new List<decimal>();

                        foreach (var ayTuple in borclanacakAylar)
                        {
                            int dYil = ayTuple.Item1;
                            int dAyKodu = ayTuple.Item2;
                            string dAyAdi = new DateTime(dYil, dAyKodu, 1).ToString("MMMM", trKultur);

                            bool hedefAyMi = (dYil == aidat.AidatYil && dAyKodu == yeniAyKodu);
                            var ayTanim = aidatTanimlari.FirstOrDefault(t => t.AidatYil == dYil && t.AidatAy == dAyKodu);
                            decimal ayTutar = (!hedefAyMi && ayTanim != null) ? ayTanim.Tutar : aidat.AidatTutar.Value;
                            kullanilanTutarlar.Add(ayTutar);

                            if (ayTanim == null)
                            {
                                db.AidatTanims.Add(new AidatTanim { BinaID = BinaID, AidatYil = dYil, AidatAy = dAyKodu, Tutar = ayTutar });
                            }
                            else if (ayTanim.Tutar != ayTutar)
                            {
                                ayTanim.Tutar = ayTutar;
                            }

                            // O ayın Kasa (devir) satırını oluştur. Devir zinciri için her ay kendi içinde kaydeder.
                            DonemKasaOlustur(dYil, dAyKodu, BinaID, acilisbakiyesieklendimi);

                            // Aylık peşin ödeyen daireler ÖNCE işlensin (makbuzları ilk sırada kesilsin).
                            var siraliDaireler = daireler
                                .OrderByDescending(d => aylikPesinListesi.Any(p => p.DaireID == d.DaireID && p.Yil == dYil && p.Ay == dAyKodu))
                                .ToList();

                            foreach (var item in siraliDaireler)
                            {
                                // Yönetici muafiyeti
                                if (item.YonetimdeMi == "E" && (binaAyar?.YoneticiAidatEkleme != true))
                                    continue;

                                // YILLIK Peşin Ödeyen Kontrolü (ilgili yıl bazında) — hiç aidat eklenmez
                                if (pesinOdeyenlerListesi.Any(p => p.DaireID == item.DaireID && p.Yil == dYil)) continue;

                                // AYLIK Peşin Ödeyen Kontrolü (yıl + ay bazında)
                                bool aylikPesinMi = aylikPesinListesi.Any(p => p.DaireID == item.DaireID && p.Yil == dYil && p.Ay == dAyKodu);

                                Aidat aidat1 = new Aidat()
                                {
                                    AidatAy = dAyAdi,
                                    AidatYil = dYil,
                                    AidatTutar = ayTutar,
                                    DaireNo = item.DaireNo,
                                    BinaID = BinaID,
                                    ZamEklendiMi = "H",
                                    // Aylık peşin ödenen ay doğrudan "P" (ödenmiş) açılır; borca eklenmez.
                                    Durum = aylikPesinMi ? "P" : "A",
                                };

                                db.Aidats.Add(aidat1);

                                if (aylikPesinMi)
                                {
                                    // Borç artmaz; bu ay için makbuz satırı biriktir.
                                    if (!pesinMakbuzKalemleri.ContainsKey(item.DaireID))
                                        pesinMakbuzKalemleri[item.DaireID] = new List<Tuple<string, int, decimal>>();
                                    pesinMakbuzKalemleri[item.DaireID].Add(Tuple.Create(dAyAdi, dYil, ayTutar));
                                }
                                else
                                {
                                    // Daire borcunu artır
                                    item.Borc += ayTutar;
                                }
                            }
                        }

                        // Tüm ayların aidatlarını ve borç güncellemelerini tek seferde kaydet.
                        db.SaveChanges();

                        // AYLIK PEŞİN ÖDEME MAKBUZLARI: her daire için tek makbuz (tüm peşin ayları satır olarak).
                        if (pesinMakbuzKalemleri.Count > 0)
                        {
                            var pesinMakbuzlar = new Dictionary<int, Makbuz>();
                            foreach (var kv in pesinMakbuzKalemleri)
                            {
                                decimal toplamTutar = kv.Value.Sum(t => t.Item3);
                                Makbuz pesinMakbuz = new Makbuz()
                                {
                                    BinaID = BinaID,
                                    DaireID = kv.Key,
                                    MakbuzTarihi = DateTime.Now.Date,
                                    IslemTarihi = DateTime.Now,
                                    MabuzTutar = toplamTutar,
                                    Durum = "A",
                                    OnayliMi = true,
                                    Aciklama = "Peşin Ödeme",
                                };
                                db.Makbuzs.Add(pesinMakbuz);
                                pesinMakbuzlar[kv.Key] = pesinMakbuz;
                            }
                            db.SaveChanges(); // MakbuzID'ler üretilir

                            foreach (var kv in pesinMakbuzKalemleri)
                            {
                                var pesinMakbuz = pesinMakbuzlar[kv.Key];
                                foreach (var kalem in kv.Value)
                                {
                                    db.MakbuzSatirs.Add(new MakbuzSatir()
                                    {
                                        MakbuzID = pesinMakbuz.MakbuzID,
                                        AyAdi = kalem.Item1,
                                        YilAdi = kalem.Item2,
                                        Tutar = kalem.Item3,
                                        DaireID = kv.Key,
                                        BinaID = BinaID,
                                        Durum = "A",
                                        EkMiAidatMi = "A",
                                    });
                                }
                            }
                            db.SaveChanges();
                            MakbuzNoDuzenle();
                        }

                        // Hareket Kaydı (tek veya çok aylı özet)
                        var ilk = borclanacakAylar.First();
                        var son = borclanacakAylar.Last();
                        string ilkAyAdi = new DateTime(ilk.Item1, ilk.Item2, 1).ToString("MMMM", trKultur);
                        string sonAyAdi = new DateTime(son.Item1, son.Item2, 1).ToString("MMMM", trKultur);
                        bool tekTutar = kullanilanTutarlar.Distinct().Count() == 1;
                        string olayAciklama = borclanacakAylar.Count == 1
                            ? aidat.AidatTutar + " TL tutarında " + sonAyAdi + " - " + son.Item1 + " Dönemi Eklenmiştir."
                            : (tekTutar ? aidat.AidatTutar + " TL tutarında " : "Aidat tanımlarındaki aylık tutarlarla (" + aidat.AidatTutar + " TL hedef ay) ")
                              + ilkAyAdi + " " + ilk.Item1 + " - " + sonAyAdi + " " + son.Item1 + " arası " + borclanacakAylar.Count + " dönem eklenmiştir.";

                        Hareketler hareketler = new Hareketler()
                        {
                            BinaID = BinaID,
                            KullaniciID = KullaniciID,
                            OlayAciklama = olayAciklama,
                            Tarih = DateTime.Now,
                            Tur = "Ekleme",
                        };
                        db.Hareketlers.Add(hareketler);

                        // Bekleyen Makbuzları Onaylama
                        var onaylanmayanmakbuzlar = db.Makbuzs.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.OnayliMi == false).ToList();
                        foreach (var makbuz in onaylanmayanmakbuzlar)
                        {
                            makbuz.OnayliMi = true;
                        }

                        db.SaveChanges(); // Hareket ve Makbuz onaylarını kaydet
                    }

                    // 4. EK (DEMİRBAŞ) EKLEME İŞLEMİ
                    var donemeklendimi2 = db.Eks.FirstOrDefault(x => x.BinaID == BinaID && x.EkAy == aidat.AidatAy && x.EkYil == aidat.AidatYil && x.Durum == "A");

                    if (ek.EkTutar != null)
                    {
                        if (donemeklendimi2 == null)
                        {
                            var daireler2 = db.Dairelers.Where(x => x.BinaID == BinaID && !x.DukkanMi).ToList();

                            foreach (var item in daireler2)
                            {
                                // GÜNCELLEME: Aynı yönetim kontrolünü Ek/Demirbaş döngüsüne de uyguluyoruz.
                                // Eğer YoneticiAidatEkleme pasifse (true değilse) yöneticileri demirbaşlardan da muaf tutar.
                                if (item.YonetimdeMi == "E" && (binaAyar?.YoneticiAidatEkleme != true))
                                    continue;

                                // Ek'te peşin ödeyen muafiyeti yok, devam ediyoruz.

                                var daireno = item.DaireNo;

                                Ek ek1 = new Ek()
                                {
                                    EkAy = aidat.AidatAy,
                                    EkYil = aidat.AidatYil,
                                    EkTutar = ek.EkTutar,
                                    DaireNo = daireno,
                                    BinaID = BinaID,
                                    Durum = "A",
                                };

                                db.Eks.Add(ek1);

                                // Daire borcunu artır
                                item.Borc += ek.EkTutar;
                            }

                            // Ekler ve borç güncellemelerini toplu kaydet
                            db.SaveChanges();

                            Hareketler hareketler1 = new Hareketler()
                            {
                                BinaID = BinaID,
                                KullaniciID = KullaniciID,
                                OlayAciklama = ek.EkTutar + " TL tutarında " + aidat.AidatAy + " - " + aidat.AidatYil + " Ek/Demirbaş Dönemi Eklenmiştir.",
                                Tarih = DateTime.Now,
                                Tur = "Ekleme",
                            };
                            db.Hareketlers.Add(hareketler1);
                            db.SaveChanges();
                        }
                    }

                    // 5. SONUÇ VE TRANSACTION COMMIT
                    transaction.Commit();

                    bool ekEklendi = (ek.EkTutar != null && donemeklendimi2 == null);

                    if (!aidatEklendi && ekEklendi)
                    {
                        TempData["Basarili"] = "Aidat Daha Önce Eklendiği İçin Sadece Ek Eklendi";
                    }
                    else if (aidatEklendi && !ekEklendi)
                    {
                        TempData["Basarili"] = borclanacakAylar.Count > 1
                            ? borclanacakAylar.Count + " Dönem Başarıyla Eklendi"
                            : "Dönem Başarıyla Eklendi";
                    }
                    else if (aidatEklendi && ekEklendi)
                    {
                        TempData["Basarili"] = "Dönem Başarıyla Eklendi";
                    }
                    else
                    {
                        TempData["Hata"] = "Bu Dönem Daha Önce Eklendiği İçin İşlem Başarısız Oldu!";
                    }

                }
                catch (Exception ex)
                {
                    // Herhangi bir hata olursa yapılan TÜM işlemleri geri al.
                    transaction.Rollback();
                    TempData["Hata"] = "Bir Hata Oluştu! İşlemler geri alındı. Hata Detayı: " + ex.Message;
                }
            }

            Sabit();
            return View();
        }

        // Belirtilen ay/yıl için devir bakiyesini hesaplayıp o aya ait Kasa satırını oluşturur ve kaydeder.
        // Devir = bir önceki ayın kasası (yoksa açılış bakiyesi/son kasa) + o önceki ayın tahsilat/makbuz
        // gelirleri - giderleri. DonemEkle içindeki tek-ay mantığının çok aylı backfill için parametreli hali.
        private void DonemKasaOlustur(int yil, int ay, int BinaID, AcilisBakiye acilis)
        {
            var trKultur = new System.Globalization.CultureInfo("tr-TR");
            DateTime bugun = new DateTime(yil, ay, 1);
            DateTime oncekiAy = bugun.AddMonths(-1);
            int oncekiYil = oncekiAy.Year;
            int oncekiAyKodu = oncekiAy.Month;

            var son_kasa = db.Kasas.FirstOrDefault(x => x.KasaYil == oncekiYil && x.AyKodu == oncekiAyKodu && x.BinaID == BinaID);

            // Önceki ayın kasası yoksa devir bakiyesi olarak oluştur.
            if (son_kasa == null)
            {
                var oncekiAyAdi = new DateTime(oncekiYil, oncekiAyKodu, 1).ToString("MMMM", trKultur);
                var eklenensonkasa = db.Kasas.Where(x => x.BinaID == BinaID).OrderByDescending(x => x.KasaID).FirstOrDefault();

                decimal eklenecekaidat, eklenecekek;
                if (eklenensonkasa != null)
                {
                    eklenecekaidat = Convert.ToDecimal(eklenensonkasa.KasaAidat);
                    eklenecekek = Convert.ToDecimal(eklenensonkasa.KasaEk);
                }
                else
                {
                    eklenecekaidat = Convert.ToDecimal(acilis.AidatTutar);
                    eklenecekek = Convert.ToDecimal(acilis.EkTutar);
                }

                var yeniKasa = new Kasa
                {
                    KasaYil = oncekiYil,
                    AyKodu = oncekiAyKodu,
                    BinaID = BinaID,
                    KasaEk = eklenecekek,
                    KasaAidat = eklenecekaidat,
                    KasaAy = oncekiAyAdi,
                    KasaToplam = eklenecekek + eklenecekaidat
                };

                db.Kasas.Add(yeniKasa);
                db.SaveChanges();
            }

            var son_kasa2 = db.Kasas.FirstOrDefault(x => x.KasaYil == oncekiYil && x.AyKodu == oncekiAyKodu && x.BinaID == BinaID);
            decimal kasaek = Convert.ToDecimal(son_kasa2.KasaEk);
            decimal kasaaidat = Convert.ToDecimal(son_kasa2.KasaAidat);

            int oy = oncekiAy.Year;
            int oa = oncekiAy.Month;

            var makbuzIDListesi = db.Makbuzs.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.MakbuzTarihi.Value.Year == oy && x.MakbuzTarihi.Value.Month == oa).Select(x => x.MakbuzID).ToList();

            var makbuzToplam = db.MakbuzSatirs.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.EkMiAidatMi == "A" && makbuzIDListesi.Contains((int)x.MakbuzID)).Sum(x => (decimal?)x.Tutar) ?? 0;
            var ektoplam2 = db.MakbuzSatirs.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.EkMiAidatMi == "E" && makbuzIDListesi.Contains((int)x.MakbuzID)).Sum(x => (decimal?)x.Tutar) ?? 0;
            var ektoplam1 = db.Tahsilats.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih.Value.Year == oy && x.TahsilatTarih.Value.Month == oa && x.DemirbasMi == true).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;
            var giderektoplam = db.Giders.Where(x => x.GiderTuruID == 6 && x.Durum == "A" && x.BinaID == BinaID && x.GiderTarih.Value.Year == oy && x.GiderTarih.Value.Month == oa).Sum(x => (decimal?)x.GiderTutar) ?? 0;
            var gidertoplam = db.Giders.Where(x => x.GiderTuruID != 6 && x.Durum == "A" && x.BinaID == BinaID && x.GiderTarih.Value.Year == oy && x.GiderTarih.Value.Month == oa).Sum(x => (decimal?)x.GiderTutar) ?? 0;
            var aidattoplam3 = db.Tahsilats.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih.Value.Year == oy && x.TahsilatTarih.Value.Month == oa && x.DemirbasMi == false).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;

            var aidattoplam = (makbuzToplam + kasaaidat + aidattoplam3) - gidertoplam;
            var ektoplam = (ektoplam1 + ektoplam2 + kasaek) - giderektoplam;
            var fulltoplam = aidattoplam + ektoplam;

            var ayAdi = new DateTime(yil, ay, 1).ToString("MMMM", trKultur);
            Kasa kasa = new Kasa()
            {
                KasaAy = ayAdi,
                KasaYil = yil,
                KasaAidat = aidattoplam,
                KasaEk = ektoplam,
                KasaToplam = fulltoplam,
                BinaID = BinaID,
                AyKodu = ay
            };
            db.Kasas.Add(kasa);
            db.SaveChanges();
        }

        // Makbuz belge numaralarını yeniden sıralar (DonemTarihHelper üzerinden yalnızca aktif dönemi günceller).
        public ActionResult DonemIptal()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "DonemIptal";
            Sabit();

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            // İptal edilebilecek son dönem
            var sonDonem = db.Kasas.AsNoTracking()
                .Where(x => x.BinaID == BinaID)
                .OrderByDescending(x => x.KasaYil).ThenByDescending(x => x.AyKodu)
                .FirstOrDefault();

            ViewBag.SonDonem = sonDonem;

            // 2FA açık mı?
            bool ikiAdimAktif = db.Database.SqlQuery<bool>(
                "SELECT ISNULL(TwoFactorEnabled, 0) FROM Kullanicilar WHERE KullaniciID = @p0",
                KullaniciID).FirstOrDefault();
            ViewBag.IkiAdimAktif = ikiAdimAktif;

            return View();
        }

        [HttpPost]
        public ActionResult DonemIptal(string parola, string kod)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            // Güvenlik doğrulaması: parola
            var kullanici = db.Kullanicilars.FirstOrDefault(x => x.KullaniciID == KullaniciID);
            if (kullanici == null)
            {
                TempData["Hata"] = "Kullanıcı bulunamadı.";
                return RedirectToAction("DonemIptal");
            }

            string girilenHash = Crypto.Hash(parola ?? "", "MD5");
            if (!string.Equals(girilenHash, kullanici.Parola, StringComparison.OrdinalIgnoreCase))
            {
                TempData["Hata"] = "Parola hatalı. Dönem iptali yapılmadı.";
                return RedirectToAction("DonemIptal");
            }

            // 2FA açıksa Google Authenticator kodu da zorunlu
            bool ikiAdimAktif = db.Database.SqlQuery<bool>(
                "SELECT ISNULL(TwoFactorEnabled, 0) FROM Kullanicilar WHERE KullaniciID = @p0",
                KullaniciID).FirstOrDefault();

            if (ikiAdimAktif)
            {
                string secret = db.Database.SqlQuery<string>(
                    "SELECT TwoFactorSecret FROM Kullanicilar WHERE KullaniciID = @p0",
                    KullaniciID).FirstOrDefault();

                if (string.IsNullOrWhiteSpace(kod) || !TwoFactorHelper.ValidateCode(secret, kod))
                {
                    TempData["Hata"] = "İki adımlı doğrulama kodu hatalı. Dönem iptali yapılmadı.";
                    return RedirectToAction("DonemIptal");
                }
            }

            // İptal edilecek SON dönem
            var sonDonem = db.Kasas
                .Where(x => x.BinaID == BinaID)
                .OrderByDescending(x => x.KasaYil).ThenByDescending(x => x.AyKodu)
                .FirstOrDefault();

            if (sonDonem == null)
            {
                TempData["Hata"] = "İptal edilecek bir dönem bulunamadı.";
                return RedirectToAction("DonemIptal");
            }

            int donemYil = sonDonem.KasaYil ?? 0;
            int donemAyKodu = sonDonem.AyKodu ?? 0;
            string donemAyAdi = sonDonem.KasaAy;

            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    // Bu dönemden etkilenen daireleri (borç yeniden hesabı için) önceden topla.
                    var etkilenenDaireIdler = db.Dairelers.Where(x => x.BinaID == BinaID).Select(x => x.DaireID).ToList();

                    // 1. MakbuzSatir + Makbuz (o ay/yıl)
                    var makbuzlar = db.Makbuzs.Where(x => x.BinaID == BinaID
                        && x.MakbuzTarihi.Value.Year == donemYil && x.MakbuzTarihi.Value.Month == donemAyKodu).ToList();
                    var makbuzIdler = makbuzlar.Select(x => x.MakbuzID).ToList();

                    var makbuzSatirlar = db.MakbuzSatirs.Where(x => x.BinaID == BinaID && makbuzIdler.Contains((int)x.MakbuzID)).ToList();

                    // ÖNEMLİ: İptal edilen döneme ait makbuzlar, GEÇMİŞ dönem aidat/ek borçlarının
                    // ödemesini de içerebilir. O geçmiş aidat/ek kayıtları ödendiği için Durum="P" olmuştur.
                    // Makbuz satırları silinmeden önce, iptal edilen dönem DIŞINDAKİ bir aidat/ek'i kapatan
                    // satırların ilgili kaydını tekrar "A" (ödenmemiş) yap ki borç yeniden hesapta doğru doğsun.
                    // (İptal edilen dönemin kendi aidat/ek'i zaten aşağıda tamamen silineceği için ona dokunulmaz.)
                    var daireNoMap = db.Dairelers.Where(x => x.BinaID == BinaID).ToDictionary(x => x.DaireID, x => x.DaireNo);
                    foreach (var satir in makbuzSatirlar)
                    {
                        bool ayniDonem = (satir.AyAdi == donemAyAdi && satir.YilAdi == donemYil);
                        if (ayniDonem) continue;

                        if (!satir.DaireID.HasValue || !daireNoMap.ContainsKey(satir.DaireID.Value)) continue;
                        int? dNo = daireNoMap[satir.DaireID.Value];

                        if (satir.EkMiAidatMi == "A")
                        {
                            var aidatGeri = db.Aidats.FirstOrDefault(x => x.BinaID == BinaID && x.DaireNo == dNo && x.AidatAy == satir.AyAdi && x.AidatYil == satir.YilAdi && x.Durum == "P");
                            if (aidatGeri != null) aidatGeri.Durum = "A";
                        }
                        else if (satir.EkMiAidatMi == "E")
                        {
                            var ekGeri = db.Eks.FirstOrDefault(x => x.BinaID == BinaID && x.DaireNo == dNo && x.EkAy == satir.AyAdi && x.EkYil == satir.YilAdi && x.Durum == "P");
                            if (ekGeri != null) ekGeri.Durum = "A";
                        }
                    }

                    db.MakbuzSatirs.RemoveRange(makbuzSatirlar);
                    db.Makbuzs.RemoveRange(makbuzlar);

                    // 2. Gider (o ay/yıl)
                    var giderler = db.Giders.Where(x => x.BinaID == BinaID
                        && x.GiderTarih.Value.Year == donemYil && x.GiderTarih.Value.Month == donemAyKodu).ToList();
                    db.Giders.RemoveRange(giderler);

                    // 3. Tahsilat (o ay/yıl)
                    var tahsilatlar = db.Tahsilats.Where(x => x.BinaID == BinaID
                        && x.TahsilatTarih.Value.Year == donemYil && x.TahsilatTarih.Value.Month == donemAyKodu).ToList();
                    db.Tahsilats.RemoveRange(tahsilatlar);

                    // 4. Aidat (bu dönem)
                    var aidatlar = db.Aidats.Where(x => x.BinaID == BinaID && x.AidatAy == donemAyAdi && x.AidatYil == donemYil).ToList();
                    db.Aidats.RemoveRange(aidatlar);

                    // 5. Ek (bu dönem)
                    var ekler = db.Eks.Where(x => x.BinaID == BinaID && x.EkAy == donemAyAdi && x.EkYil == donemYil).ToList();
                    db.Eks.RemoveRange(ekler);

                    // 6. Kasa (bu dönem)
                    var kasalar = db.Kasas.Where(x => x.BinaID == BinaID && x.KasaYil == donemYil && x.AyKodu == donemAyKodu).ToList();
                    db.Kasas.RemoveRange(kasalar);

                    db.SaveChanges();

                    // 7. Belge numaralarını yeniden sırala
                    MakbuzNoDuzenle();
                    GiderNoDuzenle();
                    TahsilatNoDuzenle();

                    // 8. Daire borçlarını yeniden hesapla (aidat + ek, aktif kayıtlar üzerinden)
                    foreach (var daireId in etkilenenDaireIdler)
                    {
                        var daire = db.Dairelers.FirstOrDefault(x => x.BinaID == BinaID && x.DaireID == daireId);
                        if (daire == null) continue;

                        var aidatToplam = db.Aidats.Where(x => x.Durum == "A" && x.DaireNo == daire.DaireNo && x.BinaID == BinaID).Sum(x => (decimal?)x.AidatTutar) ?? 0;
                        var ekToplam = db.Eks.Where(x => x.Durum == "A" && x.DaireNo == daire.DaireNo && x.BinaID == BinaID).Sum(x => (decimal?)x.EkTutar) ?? 0;
                        daire.Borc = aidatToplam + ekToplam;
                    }

                    // 9. Hareket log'u
                    Hareketler hareket = new Hareketler()
                    {
                        BinaID = BinaID,
                        KullaniciID = KullaniciID,
                        OlayAciklama = donemAyAdi + " - " + donemYil + " dönemi iptal edildi (makbuz, gider, tahsilat, aidat, ek ve kasa kayıtları silindi).",
                        Tarih = DateTime.Now,
                        Tur = "İptal",
                    };
                    db.Hareketlers.Add(hareket);

                    db.SaveChanges();
                    transaction.Commit();

                    TempData["Basarili"] = donemAyAdi + " - " + donemYil + " dönemi başarıyla iptal edildi.";
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    TempData["Hata"] = "Dönem iptali sırasında hata oluştu, işlemler geri alındı. Hata: " + ex.Message;
                }
            }

            return RedirectToAction("DonemIptal");
        }

        private void AidatGelirHesapla(int BinaID, int yil, out decimal toplananAidat, out decimal toplananDemirbas)
        {
            var tahsilatlar = db.Tahsilats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.TahsilatTarih.Value.Year == yil && x.Durum == "A")
                .Select(x => new { x.DemirbasMi, x.TahsilatTutar })
                .ToList();
            decimal tahAidat = tahsilatlar.Where(x => x.DemirbasMi == false).Sum(x => x.TahsilatTutar) ?? 0;
            decimal tahDemirbas = tahsilatlar.Where(x => x.DemirbasMi == true).Sum(x => x.TahsilatTutar) ?? 0;

            var makbuzIdleri = db.Makbuzs.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.MakbuzTarihi.Value.Year == yil && x.Durum == "A")
                .Select(x => x.MakbuzID)
                .ToList();

            decimal makbuzAidat = 0;
            decimal makbuzDemirbas = 0;
            if (makbuzIdleri.Any())
            {
                var satirlar = db.MakbuzSatirs.AsNoTracking()
                    .Where(x => makbuzIdleri.Contains(x.MakbuzID ?? 0) && x.Durum == "A")
                    .Select(x => new { x.EkMiAidatMi, x.Tutar })
                    .ToList();
                makbuzAidat = satirlar.Where(x => x.EkMiAidatMi == "A").Sum(x => x.Tutar) ?? 0;
                makbuzDemirbas = satirlar.Where(x => x.EkMiAidatMi == "E").Sum(x => x.Tutar) ?? 0;
            }

            toplananAidat = tahAidat + makbuzAidat;
            toplananDemirbas = tahDemirbas + makbuzDemirbas;
        }

        // Bir gider türü adının "demirbaş" grubuna girip girmediğini belirler.
        private static bool DemirbasMi(string turAdi)
        {
            if (string.IsNullOrWhiteSpace(turAdi)) return false;
            string ad = turAdi.Trim().ToLowerInvariant().Replace("ş", "s").Replace("i̇", "i");
            return ad.Contains("demirba");
        }

        private class AidatHesaplamaCacheDto
        {
            public List<int> Yillar { get; set; }
            public int DaireSayisi { get; set; }
            public int AySayisi { get; set; }
            public List<Models.AidatHesaplamaGrup> Gruplar { get; set; }
            public decimal DemirbasGider { get; set; }
            public decimal AidatGider { get; set; }
            public decimal ToplamGider { get; set; }
            public decimal ToplananAidat { get; set; }
            public decimal ToplananDemirbas { get; set; }
            public int OncekiYil { get; set; }
            public decimal OncekiAidatGider { get; set; }
            public decimal OncekiToplamGider { get; set; }
            public decimal OncekiToplananAidat { get; set; }
            public bool OncekiVarMi { get; set; }
            public decimal[] AylikThis { get; set; }
            public decimal[] AylikPrev { get; set; }
            public int AyThis { get; set; }
            public int AyPrev { get; set; }
            public int OrtakAy { get; set; }
            public bool AylarEsit { get; set; }
            public decimal AvgThis { get; set; }
            public decimal AvgPrev { get; set; }
            public decimal OtoArtis { get; set; }
            public decimal MevcutAidat { get; set; }
            public string MevcutAidatDonem { get; set; }
            public string MevcutAidatKaynak { get; set; }
        }

        public ActionResult AidatHesaplama(int? yil, bool demirbasDahil = false)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            Session["Aktif"] = "AidatHesaplama";
            Sabit();

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int seciliYil = yil ?? DateTime.Now.Year;

            var c = BinaCacheHelper.GetOrCompute(db, BinaID, string.Format("AidatHesaplama_{0}_{1}", BinaID, seciliYil), () =>
            {
                // Seçilebilir yıllar: giderlerin geçtiği yıllar + içinde bulunduğumuz yıl
                var giderYillari = db.Giders.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTarih != null)
                    .Select(x => x.GiderTarih.Value.Year)
                    .Distinct()
                    .ToList();
                if (!giderYillari.Contains(DateTime.Now.Year))
                    giderYillari.Add(DateTime.Now.Year);
                giderYillari = giderYillari.OrderByDescending(x => x).ToList();

                int daireSayisi = db.Dairelers.AsNoTracking().Count(x => x.BinaID == BinaID);
                int aySayisi = (seciliYil == DateTime.Now.Year) ? DateTime.Now.Month : 12;

                var giderler = (from g in db.Giders.AsNoTracking()
                                join t in db.GiderTurus on g.GiderTuruID equals t.GiderTuruID
                                where g.BinaID == BinaID && g.Durum == "A" && g.GiderTarih.Value.Year == seciliYil
                                select new { t.GiderTuruID, t.GiderTuruAdi, g.GiderTutar }).ToList();

                var gruplar = giderler
                    .GroupBy(x => new { x.GiderTuruID, x.GiderTuruAdi })
                    .Select(x => new Models.AidatHesaplamaGrup
                    {
                        Ad = x.Key.GiderTuruAdi,
                        Tutar = x.Sum(y => y.GiderTutar ?? 0),
                        Demirbas = x.Key.GiderTuruID == 6 || DemirbasMi(x.Key.GiderTuruAdi)
                    })
                    .OrderByDescending(x => x.Tutar)
                    .ToList();

                decimal demirbasGider = gruplar.Where(x => x.Demirbas).Sum(x => x.Tutar);
                decimal aidatGider = gruplar.Where(x => !x.Demirbas).Sum(x => x.Tutar);
                decimal toplamGider = demirbasGider + aidatGider;

                decimal toplananAidat, toplananDemirbas;
                AidatGelirHesapla(BinaID, seciliYil, out toplananAidat, out toplananDemirbas);

                int oncekiYil = seciliYil - 1;
                var oncekiGiderler = (from g in db.Giders.AsNoTracking()
                                      join t in db.GiderTurus on g.GiderTuruID equals t.GiderTuruID
                                      where g.BinaID == BinaID && g.Durum == "A" && g.GiderTarih.Value.Year == oncekiYil
                                      select new { t.GiderTuruID, t.GiderTuruAdi, g.GiderTutar }).ToList();

                System.Func<int, string, bool> oncekiDemirbasMi = (id, ad) => id == 6 || DemirbasMi(ad);
                decimal oncekiDemirbasGider = oncekiGiderler.Where(x => oncekiDemirbasMi(x.GiderTuruID, x.GiderTuruAdi)).Sum(x => x.GiderTutar ?? 0);
                decimal oncekiAidatGider = oncekiGiderler.Where(x => !oncekiDemirbasMi(x.GiderTuruID, x.GiderTuruAdi)).Sum(x => x.GiderTutar ?? 0);
                decimal oncekiToplamGider = oncekiDemirbasGider + oncekiAidatGider;

                decimal oncekiToplananAidat, oncekiToplananDemirbas;
                AidatGelirHesapla(BinaID, oncekiYil, out oncekiToplananAidat, out oncekiToplananDemirbas);

                var turler = db.GiderTurus.AsNoTracking()
                    .Select(x => new { x.GiderTuruID, x.GiderTuruAdi }).ToList();
                var demirbasIdSet = new System.Collections.Generic.HashSet<int>(
                    turler.Where(t => t.GiderTuruID == 6 || DemirbasMi(t.GiderTuruAdi)).Select(t => t.GiderTuruID));

                var ayliklar = db.Giders.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTarih != null
                        && (x.GiderTarih.Value.Year == seciliYil || x.GiderTarih.Value.Year == oncekiYil))
                    .Select(x => new { Yil = x.GiderTarih.Value.Year, Ay = x.GiderTarih.Value.Month, x.GiderTuruID, x.GiderTutar })
                    .ToList();

                decimal[] aylikThis = new decimal[13];
                decimal[] aylikPrev = new decimal[13];
                foreach (var x in ayliklar)
                {
                    if (x.Ay < 1 || x.Ay > 12) continue;
                    if (demirbasIdSet.Contains(x.GiderTuruID ?? 0)) continue;
                    decimal tut = x.GiderTutar ?? 0;
                    if (x.Yil == seciliYil) aylikThis[x.Ay] += tut;
                    else aylikPrev[x.Ay] += tut;
                }

                int ayThis = ayliklar.Where(x => x.Yil == seciliYil).Select(x => x.Ay).Distinct().Count();
                int ayPrev = ayliklar.Where(x => x.Yil == oncekiYil).Select(x => x.Ay).Distinct().Count();

                decimal avgThis = ayThis > 0 ? aidatGider / ayThis : 0;
                decimal avgPrev = ayPrev > 0 ? oncekiAidatGider / ayPrev : 0;

                decimal otoArtis = 0;
                if (avgPrev > 0)
                    otoArtis = Math.Round(((avgThis - avgPrev) / avgPrev) * 100, 1);

                decimal mevcutAidat = 0;
                string mevcutAidatDonem = "";
                string mevcutAidatKaynak = "";
                int sonAy = (seciliYil == DateTime.Now.Year) ? DateTime.Now.Month : 12;
                var sonTanim = db.AidatTanims.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.AidatYil == seciliYil && x.AidatAy <= sonAy)
                    .OrderByDescending(x => x.AidatAy)
                    .FirstOrDefault();
                var sonDonem = sonTanim != null ? null : db.Kasas.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.KasaYil == seciliYil)
                    .OrderByDescending(x => x.AyKodu)
                    .FirstOrDefault();
                if (sonTanim != null)
                {
                    mevcutAidat = sonTanim.Tutar;
                    mevcutAidatDonem = new DateTime(sonTanim.AidatYil, sonTanim.AidatAy, 1).ToString("MMMM", new System.Globalization.CultureInfo("tr-TR")) + " " + sonTanim.AidatYil;
                    mevcutAidatKaynak = "tanim";
                }
                else if (sonDonem != null)
                {
                    var sonAyAidatlari = db.Aidats.AsNoTracking()
                        .Where(x => x.BinaID == BinaID && (x.Durum == "A" || x.Durum == "P")
                                    && x.AidatAy == sonDonem.KasaAy && x.AidatYil == sonDonem.KasaYil
                                    && x.AidatTutar != null)
                        .Select(x => x.AidatTutar)
                        .ToList();

                    if (sonAyAidatlari.Count > 0)
                    {
                        mevcutAidat = sonAyAidatlari
                            .GroupBy(x => x)
                            .OrderByDescending(g => g.Count())
                            .ThenByDescending(g => g.Key)
                            .First().Key.Value;
                        mevcutAidatDonem = sonDonem.KasaAy + " " + sonDonem.KasaYil;
                        mevcutAidatKaynak = "mod";
                    }
                }

                return new AidatHesaplamaCacheDto
                {
                    Yillar = giderYillari,
                    DaireSayisi = daireSayisi,
                    AySayisi = aySayisi,
                    Gruplar = gruplar,
                    DemirbasGider = demirbasGider,
                    AidatGider = aidatGider,
                    ToplamGider = toplamGider,
                    ToplananAidat = toplananAidat,
                    ToplananDemirbas = toplananDemirbas,
                    OncekiYil = oncekiYil,
                    OncekiAidatGider = oncekiAidatGider,
                    OncekiToplamGider = oncekiToplamGider,
                    OncekiToplananAidat = oncekiToplananAidat,
                    OncekiVarMi = oncekiGiderler.Any() || oncekiToplananAidat > 0,
                    AylikThis = aylikThis,
                    AylikPrev = aylikPrev,
                    AyThis = ayThis,
                    AyPrev = ayPrev,
                    OrtakAy = Math.Min(ayThis, ayPrev),
                    AylarEsit = (ayThis == ayPrev),
                    AvgThis = avgThis,
                    AvgPrev = avgPrev,
                    OtoArtis = otoArtis,
                    MevcutAidat = mevcutAidat,
                    MevcutAidatDonem = mevcutAidatDonem,
                    MevcutAidatKaynak = mevcutAidatKaynak
                };
            });

            ViewBag.Yillar = c.Yillar;
            ViewBag.Yil = seciliYil;
            ViewBag.DemirbasDahil = demirbasDahil;
            ViewBag.DaireSayisi = c.DaireSayisi;
            ViewBag.AySayisi = c.AySayisi;
            ViewBag.Gruplar = c.Gruplar;
            ViewBag.DemirbasGider = c.DemirbasGider;
            ViewBag.AidatGider = c.AidatGider;
            ViewBag.ToplamGider = c.ToplamGider;
            ViewBag.ToplananAidat = c.ToplananAidat;
            ViewBag.ToplananDemirbas = c.ToplananDemirbas;
            ViewBag.OncekiYil = c.OncekiYil;
            ViewBag.OncekiAidatGider = c.OncekiAidatGider;
            ViewBag.OncekiToplamGider = c.OncekiToplamGider;
            ViewBag.OncekiToplananAidat = c.OncekiToplananAidat;
            ViewBag.OncekiVarMi = c.OncekiVarMi;
            ViewBag.AylikThis = c.AylikThis;
            ViewBag.AylikPrev = c.AylikPrev;
            ViewBag.AyThis = c.AyThis;
            ViewBag.AyPrev = c.AyPrev;
            ViewBag.OrtakAy = c.OrtakAy;
            ViewBag.AylarEsit = c.AylarEsit;
            ViewBag.AvgThis = c.AvgThis;
            ViewBag.AvgPrev = c.AvgPrev;
            ViewBag.OtoArtis = c.OtoArtis;
            ViewBag.MevcutAidat = c.MevcutAidat;
            ViewBag.MevcutAidatDonem = c.MevcutAidatDonem;
            ViewBag.MevcutAidatKaynak = c.MevcutAidatKaynak;

            return View();
        }

        // ============================================================
        //  AİDAT TANIMLAMA — AidatTanim tablosu (bina + yıl + ay → tutar)
        //  Yıl seçilir, 12 ayın aidatı girilip kaydedilir/güncellenir.
        //  DonemEkle önerisi/ara ay borçlandırması ve Aidat Hesaplama'daki
        //  "mevcut aidat" buradan beslenir. Açılmış dönemlerin Aidat
        //  kayıtlarını DEĞİŞTİRMEZ; yalnızca tanımdır.
        // ============================================================

        public ActionResult AidatTanimlama(int? yil)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            Session["Aktif"] = "AidatTanimlama";
            Sabit();

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int buYil = DateTime.Now.Year;
            int seciliYil = (yil.HasValue && yil.Value >= 2000 && yil.Value <= 2100) ? yil.Value : buYil;

            // Seçilebilir yıllar: tanımı olan yıllar + dönem açılmış yıllar + bu yıl ve gelecek yıl
            var yillar = db.AidatTanims.AsNoTracking().Where(x => x.BinaID == BinaID).Select(x => x.AidatYil).Distinct().ToList();
            yillar.AddRange(db.Kasas.AsNoTracking().Where(x => x.BinaID == BinaID && x.KasaYil != null).Select(x => x.KasaYil.Value).Distinct().ToList());
            yillar.Add(buYil);
            yillar.Add(buYil + 1);
            yillar.Add(seciliYil);
            ViewBag.Yillar = yillar.Distinct().OrderByDescending(x => x).ToList();
            ViewBag.Yil = seciliYil;

            // Seçili yılın tanımları (index 1..12)
            var tanimlar = new decimal?[13];
            foreach (var t in db.AidatTanims.AsNoTracking().Where(x => x.BinaID == BinaID && x.AidatYil == seciliYil).ToList())
            {
                if (t.AidatAy >= 1 && t.AidatAy <= 12) tanimlar[t.AidatAy] = t.Tutar;
            }
            ViewBag.Tanimlar = tanimlar;

            // Bilgi amaçlı: o ay fiilen borçlandırılan en sık tutar (silinmiş ve "Mayıs - 2" partileri hariç)
            var uygulanan = new decimal?[13];
            var yilAidatlari = db.Aidats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.AidatYil == seciliYil && (x.Durum == "A" || x.Durum == "P") && x.AidatTutar > 0)
                .Select(x => new { x.AidatAy, x.AidatTutar })
                .ToList();
            foreach (var g in yilAidatlari.GroupBy(x => AyKoduBul((x.AidatAy ?? "").Trim())).Where(g => g.Key > 0))
            {
                uygulanan[g.Key] = g.GroupBy(x => x.AidatTutar)
                    .OrderByDescending(x => x.Count()).ThenByDescending(x => x.Key)
                    .First().Key;
            }
            ViewBag.Uygulanan = uygulanan;

            // Dönemi açılmış aylar
            var acikAylar = db.Kasas.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.KasaYil == seciliYil && x.AyKodu != null)
                .Select(x => x.AyKodu.Value)
                .ToList();
            ViewBag.AcikAylar = acikAylar;

            // "Tüm aylara uygula" kutusu için öneri: en son tanımlanan tutar
            var sonTanim = db.AidatTanims.AsNoTracking()
                .Where(x => x.BinaID == BinaID)
                .OrderByDescending(x => x.AidatYil).ThenByDescending(x => x.AidatAy)
                .Select(x => (decimal?)x.Tutar)
                .FirstOrDefault();
            ViewBag.SonTanim = sonTanim.HasValue ? TutarYaz(sonTanim.Value) : "";

            return View();
        }

        [HttpPost]
        public ActionResult AidatTanimKaydet(int Yil, string[] Tutarlar)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            if (Yil < 2000 || Yil > 2100 || Tutarlar == null || Tutarlar.Length != 12)
            {
                TempData["Hata"] = "Geçersiz istek.";
                return RedirectToAction("AidatTanimlama", new { yil = Yil });
            }

            // Geçmiş yıllar yalnızca görüntülenir, değiştirilemez.
            if (Yil < DateTime.Now.Year)
            {
                TempData["Hata"] = "Geçmiş yılların aidat tanımları değiştirilemez.";
                return RedirectToAction("AidatTanimlama", new { yil = Yil });
            }

            try
            {
                var mevcutlar = db.AidatTanims.Where(x => x.BinaID == BinaID && x.AidatYil == Yil).ToList();
                int eklenen = 0, guncellenen = 0, silinen = 0;

                // Dönemi açılmış aylar kilitli: gönderilen değer yok sayılır, tanıma dokunulmaz.
                var acikAylar = new HashSet<int>(db.Kasas.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.KasaYil == Yil && x.AyKodu != null)
                    .Select(x => x.AyKodu.Value)
                    .ToList());

                for (int ay = 1; ay <= 12; ay++)
                {
                    if (acikAylar.Contains(ay)) continue;

                    decimal tutar = TutarParse(Tutarlar[ay - 1]);
                    var kayit = mevcutlar.FirstOrDefault(x => x.AidatAy == ay);

                    if (tutar <= 0)
                    {
                        // Boş bırakılan ayın tanımı kaldırılır
                        if (kayit != null) { db.AidatTanims.Remove(kayit); silinen++; }
                    }
                    else if (kayit == null)
                    {
                        db.AidatTanims.Add(new AidatTanim { BinaID = BinaID, AidatYil = Yil, AidatAy = ay, Tutar = tutar });
                        eklenen++;
                    }
                    else if (kayit.Tutar != tutar)
                    {
                        kayit.Tutar = tutar;
                        guncellenen++;
                    }
                }

                if (eklenen + guncellenen + silinen == 0)
                {
                    TempData["Basarili"] = "Değişiklik yok; " + Yil + " aidat tanımları zaten güncel.";
                    return RedirectToAction("AidatTanimlama", new { yil = Yil });
                }

                db.Hareketlers.Add(new Hareketler
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = Yil + " yılı aidat tanımları güncellendi (" + eklenen + " eklendi, " + guncellenen + " güncellendi, " + silinen + " kaldırıldı).",
                    Tarih = DateTime.Now,
                    Tur = "Güncelleme",
                });

                db.SaveChanges();
                TempData["Basarili"] = Yil + " yılı aidat tanımları kaydedildi. (" + eklenen + " eklendi, " + guncellenen + " güncellendi, " + silinen + " kaldırıldı)";
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Bir hata oluştu! Detay: " + ex.Message;
            }

            return RedirectToAction("AidatTanimlama", new { yil = Yil });
        }
    }
}
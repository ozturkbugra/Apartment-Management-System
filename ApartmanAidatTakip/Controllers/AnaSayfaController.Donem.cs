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

        // Bir gider türü adının personel / asgari ücret grubuna girip girmediğini belirler.
        private static bool PersonelMi(string turAdi)
        {
            if (string.IsNullOrWhiteSpace(turAdi)) return false;
            string ad = turAdi.Trim().ToLowerInvariant()
                .Replace("ş", "s").Replace("ı", "i").Replace("i̇", "i")
                .Replace("ğ", "g").Replace("ü", "u").Replace("ö", "o").Replace("ç", "c");
            return ad.Contains("maas") || ad.Contains("ssk") || ad.Contains("sgk")
                || ad.Contains("gorevli") || ad.Contains("personel") || ad.Contains("kapici");
        }

        private class AidatHesaplamaCacheDto
        {
            public string BinaAdi { get; set; }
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

            var c = BinaCacheHelper.GetOrCompute(db, BinaID, string.Format("AidatHesaplama_v2_{0}_{1}", BinaID, seciliYil), () =>
            {
                string binaAdi = db.Binalars.AsNoTracking()
                    .Where(x => x.BinaID == BinaID)
                    .Select(x => x.BinaAdi)
                    .FirstOrDefault() ?? "Apartman";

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

                var giderler = (from g in db.Giders.AsNoTracking()
                                join t in db.GiderTurus on g.GiderTuruID equals t.GiderTuruID
                                where g.BinaID == BinaID && g.Durum == "A" && g.GiderTarih.Value.Year == seciliYil
                                select new { t.GiderTuruID, t.GiderTuruAdi, g.GiderTutar }).ToList();

                int oncekiYil = seciliYil - 1;
                var oncekiGiderler = (from g in db.Giders.AsNoTracking()
                                      join t in db.GiderTurus on g.GiderTuruID equals t.GiderTuruID
                                      where g.BinaID == BinaID && g.Durum == "A" && g.GiderTarih.Value.Year == oncekiYil
                                      select new { t.GiderTuruID, t.GiderTuruAdi, g.GiderTutar }).ToList();

                var buYilMap = giderler
                    .GroupBy(x => new { x.GiderTuruID, x.GiderTuruAdi })
                    .ToDictionary(x => x.Key.GiderTuruID, x => new { Ad = x.Key.GiderTuruAdi, Tutar = x.Sum(y => y.GiderTutar ?? 0) });

                var oncekiMap = oncekiGiderler
                    .GroupBy(x => new { x.GiderTuruID, x.GiderTuruAdi })
                    .ToDictionary(x => x.Key.GiderTuruID, x => new { Ad = x.Key.GiderTuruAdi, Tutar = x.Sum(y => y.GiderTutar ?? 0) });

                var tumTurIdler = buYilMap.Keys.Union(oncekiMap.Keys).Distinct().ToList();
                var gruplar = tumTurIdler
                    .Select(id =>
                    {
                        var cur = buYilMap.ContainsKey(id) ? buYilMap[id] : null;
                        var prev = oncekiMap.ContainsKey(id) ? oncekiMap[id] : null;
                        string ad = cur != null ? cur.Ad : (prev != null ? prev.Ad : "Diğer");
                        return new Models.AidatHesaplamaGrup
                        {
                            Ad = ad,
                            Tutar = cur != null ? cur.Tutar : 0m,
                            OncekiTutar = prev != null ? prev.Tutar : 0m,
                            Demirbas = id == 6 || DemirbasMi(ad),
                            Personel = PersonelMi(ad)
                        };
                    })
                    .OrderByDescending(x => x.Tutar)
                    .ThenByDescending(x => x.OncekiTutar)
                    .ToList();

                decimal demirbasGider = gruplar.Where(x => x.Demirbas).Sum(x => x.Tutar);
                decimal aidatGider = gruplar.Where(x => !x.Demirbas).Sum(x => x.Tutar);
                decimal toplamGider = demirbasGider + aidatGider;

                decimal toplananAidat, toplananDemirbas;
                AidatGelirHesapla(BinaID, seciliYil, out toplananAidat, out toplananDemirbas);

                decimal oncekiDemirbasGider = gruplar.Where(x => x.Demirbas).Sum(x => x.OncekiTutar);
                decimal oncekiAidatGider = gruplar.Where(x => !x.Demirbas).Sum(x => x.OncekiTutar);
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

                int ayThis = ayliklar.Where(x => x.Yil == seciliYil && !demirbasIdSet.Contains(x.GiderTuruID ?? 0)).Select(x => x.Ay).Distinct().Count();
                int ayPrev = ayliklar.Where(x => x.Yil == oncekiYil && !demirbasIdSet.Contains(x.GiderTuruID ?? 0)).Select(x => x.Ay).Distinct().Count();
                int aySayisi = ayThis > 0 ? ayThis : ((seciliYil == DateTime.Now.Year) ? DateTime.Now.Month : 12);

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
                    BinaAdi = binaAdi,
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

            ViewBag.BinaAdi = c.BinaAdi;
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

        private class AidatBeklenenSatirDto
        {
            public string Ad { get; set; }
            public decimal Yillik { get; set; }
            public bool Demirbas { get; set; }
            public bool Personel { get; set; }
        }

        [HttpPost]
        public ActionResult AidatHesaplamaExport(
            string format,
            int yil,
            decimal genelOran = 0,
            decimal asgariOran = 0,
            bool demirbasDahil = false,
            decimal onerilenAidat = 0,
            string notMetni = "",
            string beklenenJson = "")
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
                return RedirectToAction("Login", "AnaSayfa");

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            // Cache'deki veriyi veya taze veriyi al
            var res = AidatHesaplama(yil, demirbasDahil) as ViewResult;
            var gruplar = ViewBag.Gruplar as List<Models.AidatHesaplamaGrup> ?? new List<Models.AidatHesaplamaGrup>();
            string binaAdi = (ViewBag.BinaAdi as string) ?? "Apartman";
            int oncekiYil = (int)(ViewBag.OncekiYil ?? (yil - 1));
            int daireSayisi = (int)(ViewBag.DaireSayisi ?? 0);
            int ayThis = (int)(ViewBag.AyThis ?? 12);
            int ayPrev = (int)(ViewBag.AyPrev ?? 12);
            decimal mevcutAidat = (decimal)(ViewBag.MevcutAidat ?? 0m);
            decimal toplananAidat = (decimal)(ViewBag.ToplananAidat ?? 0m);
            decimal oncekiToplananAidat = (decimal)(ViewBag.OncekiToplananAidat ?? 0m);

            var filtreliGruplar = demirbasDahil ? gruplar : gruplar.Where(x => !x.Demirbas).ToList();

            List<AidatBeklenenSatirDto> beklenenListe = null;
            if (!string.IsNullOrWhiteSpace(beklenenJson))
            {
                try
                {
                    beklenenListe = Newtonsoft.Json.JsonConvert.DeserializeObject<List<AidatBeklenenSatirDto>>(beklenenJson);
                }
                catch { beklenenListe = null; }
            }

            if (beklenenListe == null || beklenenListe.Count == 0)
            {
                beklenenListe = filtreliGruplar.Select(g =>
                {
                    decimal oran = g.Personel ? asgariOran : genelOran;
                    // Eğer seçili yılda 12 aydan az veri varsa yıllıklaştırmak yerine mevcut tutarı oranla çarpıyoruz
                    decimal yillik = Math.Round(g.Tutar * (1m + oran / 100m), 2);
                    return new AidatBeklenenSatirDto { Ad = g.Ad, Yillik = yillik, Demirbas = g.Demirbas, Personel = g.Personel };
                }).ToList();
            }

            decimal oncekiToplam = filtreliGruplar.Sum(x => x.OncekiTutar);
            decimal buYilToplam = filtreliGruplar.Sum(x => x.Tutar);
            decimal beklenenToplamYillik = beklenenListe.Sum(x => x.Yillik);
            decimal beklenenToplamAylik = Math.Round(beklenenToplamYillik / 12m, 2);

            decimal prevKisiBasi = (daireSayisi > 0 && ayPrev > 0) ? Math.Round((oncekiToplam / ayPrev) / daireSayisi, 2) : 0m;
            decimal curKisiBasi = (daireSayisi > 0 && ayThis > 0) ? Math.Round((buYilToplam / ayThis) / daireSayisi, 2) : 0m;
            decimal beklenenKisiBasi = daireSayisi > 0 ? Math.Round(beklenenToplamAylik / daireSayisi, 2) : 0m;
            if (onerilenAidat <= 0) onerilenAidat = beklenenKisiBasi;

            int gelecekYil = yil + 1;
            string baslik = string.Format("İŞLETME PROJESİ - {0} TAHMİNİ BÜTÇE", gelecekYil);
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            Func<decimal, string> F = d => d.ToString("#,##0.00", tr);
            Func<decimal, decimal, string> Artis = (eski, yeni) =>
            {
                if (eski <= 0) return yeni > 0 ? "Yeni" : "—";
                decimal p = Math.Round(((yeni - eski) / eski) * 100m, 0);
                return (p >= 0 ? "%" : "%") + p.ToString("0", tr);
            };

            string dosyaAdiBaz = string.Format("IsletmeProjesi_{0}_{1}", gelecekYil, DateTime.Now.ToString("yyyyMMdd"));
            string fmt = (format ?? "pdf").Trim().ToLowerInvariant();

            if (fmt == "excel" || fmt == "xlsx")
            {
                using (var wb = new XLWorkbook())
                {
                    var ws = wb.Worksheets.Add("İşletme Projesi");
                    ws.Style.Font.FontName = "Calibri";
                    ws.Style.Font.FontSize = 11;

                    ws.Cell(1, 1).Value = baslik;
                    ws.Range(1, 1, 1, 4).Merge();
                    ws.Cell(1, 1).Style.Font.Bold = true;
                    ws.Cell(1, 1).Style.Font.FontSize = 14;
                    ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                    ws.Cell(2, 1).Value = binaAdi + "  |  Tarih: " + DateTime.Now.ToString("dd.MM.yyyy");
                    ws.Range(2, 1, 2, 4).Merge();
                    ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    ws.Cell(2, 1).Style.Font.FontColor = XLColor.DarkGray;

                    int r = 4;
                    string[] h1 = { "GİDER TÜRÜ", oncekiYil + " YILI TOPLAM", yil + " YILI TOPLAM", "ARTIŞ" };
                    for (int i = 0; i < 4; i++)
                    {
                        var cell = ws.Cell(r, i + 1);
                        cell.Value = h1[i];
                        cell.Style.Font.Bold = true;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e293b");
                        cell.Style.Font.FontColor = XLColor.White;
                        cell.Style.Alignment.Horizontal = i == 0 ? XLAlignmentHorizontalValues.Left : XLAlignmentHorizontalValues.Right;
                    }
                    r++;
                    foreach (var g in filtreliGruplar)
                    {
                        ws.Cell(r, 1).Value = g.Ad;
                        ws.Cell(r, 2).Value = g.OncekiTutar;
                        ws.Cell(r, 3).Value = g.Tutar;
                        ws.Cell(r, 4).Value = Artis(g.OncekiTutar, g.Tutar);
                        ws.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                        ws.Cell(r, 3).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                        ws.Cell(r, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                        r++;
                    }
                    // Özet satırları
                    Action<string, decimal, decimal, string> addSummary = (lbl, v1, v2, pct) =>
                    {
                        ws.Cell(r, 1).Value = lbl;
                        ws.Cell(r, 2).Value = v1;
                        ws.Cell(r, 3).Value = v2;
                        ws.Cell(r, 4).Value = pct;
                        ws.Range(r, 1, r, 4).Style.Font.Bold = true;
                        ws.Range(r, 1, r, 4).Style.Fill.BackgroundColor = XLColor.FromHtml("#f1f5f9");
                        ws.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                        ws.Cell(r, 3).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                        ws.Cell(r, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                        r++;
                    };
                    addSummary("TOPLAM", oncekiToplam, buYilToplam, Artis(oncekiToplam, buYilToplam));
                    addSummary("DAİRE BAŞINA DÜŞEN (AYLIK)", prevKisiBasi, curKisiBasi, Artis(prevKisiBasi, curKisiBasi));
                    addSummary("TOPLANAN AİDAT (YILLIK)", oncekiToplananAidat, toplananAidat, Artis(oncekiToplananAidat, toplananAidat));
                    ws.Range(4, 1, r - 1, 4).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    ws.Range(4, 1, r - 1, 4).Style.Border.InsideBorder = XLBorderStyleValues.Thin;

                    r++;
                    if (!string.IsNullOrWhiteSpace(notMetni))
                    {
                        ws.Cell(r, 1).Value = notMetni.Trim();
                        ws.Range(r, 1, r, 4).Merge();
                        ws.Cell(r, 1).Style.Alignment.WrapText = true;
                        ws.Row(r).Height = 54;
                        r += 2;
                    }

                    int t2Start = r;
                    string[] h2 = { "GİDER TÜRÜ", gelecekYil + " YILLIK BEKLENEN", gelecekYil + " AYLIK BEKLENEN", "ORAN / NOT" };
                    for (int i = 0; i < 4; i++)
                    {
                        var cell = ws.Cell(r, i + 1);
                        cell.Value = h2[i];
                        cell.Style.Font.Bold = true;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e293b");
                        cell.Style.Font.FontColor = XLColor.White;
                        cell.Style.Alignment.Horizontal = i == 0 ? XLAlignmentHorizontalValues.Left : XLAlignmentHorizontalValues.Right;
                    }
                    r++;
                    foreach (var b in beklenenListe)
                    {
                        ws.Cell(r, 1).Value = b.Ad;
                        ws.Cell(r, 2).Value = b.Yillik;
                        ws.Cell(r, 3).Value = Math.Round(b.Yillik / 12m, 2);
                        ws.Cell(r, 4).Value = b.Personel ? ("Asgari/Personel (%" + asgariOran.ToString("0.#", tr) + ")") : ("Genel (%" + genelOran.ToString("0.#", tr) + ")");
                        ws.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                        ws.Cell(r, 3).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                        ws.Cell(r, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                        r++;
                    }
                    ws.Cell(r, 1).Value = "TOPLAM";
                    ws.Cell(r, 2).Value = beklenenToplamYillik;
                    ws.Cell(r, 3).Value = beklenenToplamAylik;
                    ws.Cell(r, 4).Value = "";
                    ws.Range(r, 1, r, 4).Style.Font.Bold = true;
                    ws.Range(r, 1, r, 4).Style.Fill.BackgroundColor = XLColor.FromHtml("#f1f5f9");
                    ws.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                    ws.Cell(r, 3).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                    r++;
                    ws.Cell(r, 1).Value = "DAİRE BAŞI GEREKEN AYLIK AİDAT";
                    ws.Cell(r, 2).Value = beklenenKisiBasi * 12m;
                    ws.Cell(r, 3).Value = beklenenKisiBasi;
                    ws.Cell(r, 4).Value = daireSayisi + " daire";
                    ws.Range(r, 1, r, 4).Style.Font.Bold = true;
                    ws.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                    ws.Cell(r, 3).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                    ws.Cell(r, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                    r++;
                    ws.Cell(r, 1).Value = "ÖNERİLEN / ZAMLI AYLIK AİDAT";
                    ws.Cell(r, 2).Value = onerilenAidat * 12m;
                    ws.Cell(r, 3).Value = onerilenAidat;
                    ws.Cell(r, 4).Value = "Mevcut: " + F(mevcutAidat) + " ₺";
                    ws.Range(r, 1, r, 4).Style.Font.Bold = true;
                    ws.Range(r, 1, r, 4).Style.Fill.BackgroundColor = XLColor.FromHtml("#dcfce7");
                    ws.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                    ws.Cell(r, 3).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                    ws.Cell(r, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                    r++;
                    ws.Range(t2Start, 1, r - 1, 4).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    ws.Range(t2Start, 1, r - 1, 4).Style.Border.InsideBorder = XLBorderStyleValues.Thin;

                    ws.Columns().AdjustToContents();
                    using (var ms = new MemoryStream())
                    {
                        wb.SaveAs(ms);
                        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", dosyaAdiBaz + ".xlsx");
                    }
                }
            }

            if (fmt == "word" || fmt == "docx")
            {
                using (var ms = new MemoryStream())
                {
                    using (var wordDoc = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Create(ms, DocumentFormat.OpenXml.WordprocessingDocumentType.Document, true))
                    {
                        var mainPart = wordDoc.AddMainDocumentPart();
                        mainPart.Document = new DocumentFormat.OpenXml.Wordprocessing.Document();
                        var body = mainPart.Document.AppendChild(new DocumentFormat.OpenXml.Wordprocessing.Body());

                        Func<string, bool, string, DocumentFormat.OpenXml.Wordprocessing.Paragraph> makePara = (txt, bold, align) =>
                        {
                            var p = new DocumentFormat.OpenXml.Wordprocessing.Paragraph();
                            var pPr = new DocumentFormat.OpenXml.Wordprocessing.ParagraphProperties();
                            if (align == "center") pPr.Append(new DocumentFormat.OpenXml.Wordprocessing.Justification { Val = DocumentFormat.OpenXml.Wordprocessing.JustificationValues.Center });
                            pPr.Append(new DocumentFormat.OpenXml.Wordprocessing.SpacingBetweenLines { After = "120" });
                            p.Append(pPr);
                            var run = new DocumentFormat.OpenXml.Wordprocessing.Run();
                            if (bold) run.Append(new DocumentFormat.OpenXml.Wordprocessing.RunProperties(new DocumentFormat.OpenXml.Wordprocessing.Bold()));
                            run.Append(new DocumentFormat.OpenXml.Wordprocessing.Text(txt ?? ""));
                            p.Append(run);
                            return p;
                        };

                        Func<string, bool, bool, string, DocumentFormat.OpenXml.Wordprocessing.TableCell> makeCell = (txt, bold, right, bgHex) =>
                        {
                            var tc = new DocumentFormat.OpenXml.Wordprocessing.TableCell();
                            var tcPr = new DocumentFormat.OpenXml.Wordprocessing.TableCellProperties();
                            if (!string.IsNullOrEmpty(bgHex))
                                tcPr.Append(new DocumentFormat.OpenXml.Wordprocessing.Shading { Val = DocumentFormat.OpenXml.Wordprocessing.ShadingPatternValues.Clear, Color = "auto", Fill = bgHex });
                            tcPr.Append(new DocumentFormat.OpenXml.Wordprocessing.TableCellMargin(
                                new DocumentFormat.OpenXml.Wordprocessing.TopMargin { Width = "60", Type = DocumentFormat.OpenXml.Wordprocessing.TableWidthUnitValues.Dxa },
                                new DocumentFormat.OpenXml.Wordprocessing.BottomMargin { Width = "60", Type = DocumentFormat.OpenXml.Wordprocessing.TableWidthUnitValues.Dxa },
                                new DocumentFormat.OpenXml.Wordprocessing.LeftMargin { Width = "100", Type = DocumentFormat.OpenXml.Wordprocessing.TableWidthUnitValues.Dxa },
                                new DocumentFormat.OpenXml.Wordprocessing.RightMargin { Width = "100", Type = DocumentFormat.OpenXml.Wordprocessing.TableWidthUnitValues.Dxa }
                            ));
                            tc.Append(tcPr);
                            var p = new DocumentFormat.OpenXml.Wordprocessing.Paragraph();
                            var pPr = new DocumentFormat.OpenXml.Wordprocessing.ParagraphProperties(new DocumentFormat.OpenXml.Wordprocessing.SpacingBetweenLines { After = "0" });
                            if (right) pPr.Append(new DocumentFormat.OpenXml.Wordprocessing.Justification { Val = DocumentFormat.OpenXml.Wordprocessing.JustificationValues.Right });
                            p.Append(pPr);
                            var run = new DocumentFormat.OpenXml.Wordprocessing.Run();
                            var rPr = new DocumentFormat.OpenXml.Wordprocessing.RunProperties(new DocumentFormat.OpenXml.Wordprocessing.FontSize { Val = "20" });
                            if (bold) rPr.Append(new DocumentFormat.OpenXml.Wordprocessing.Bold());
                            if (bgHex == "1E293B") rPr.Append(new DocumentFormat.OpenXml.Wordprocessing.Color { Val = "FFFFFF" });
                            run.Append(rPr);
                            run.Append(new DocumentFormat.OpenXml.Wordprocessing.Text(txt ?? ""));
                            p.Append(run);
                            tc.Append(p);
                            return tc;
                        };

                        Func<DocumentFormat.OpenXml.Wordprocessing.Table> createBorderedTable = () =>
                        {
                            var tbl = new DocumentFormat.OpenXml.Wordprocessing.Table();
                            var tblPr = new DocumentFormat.OpenXml.Wordprocessing.TableProperties(
                                new DocumentFormat.OpenXml.Wordprocessing.TableWidth { Width = "5000", Type = DocumentFormat.OpenXml.Wordprocessing.TableWidthUnitValues.Pct },
                                new DocumentFormat.OpenXml.Wordprocessing.TableBorders(
                                    new DocumentFormat.OpenXml.Wordprocessing.TopBorder { Val = DocumentFormat.OpenXml.Wordprocessing.BorderValues.Single, Size = 6, Color = "CBD5E1" },
                                    new DocumentFormat.OpenXml.Wordprocessing.BottomBorder { Val = DocumentFormat.OpenXml.Wordprocessing.BorderValues.Single, Size = 6, Color = "CBD5E1" },
                                    new DocumentFormat.OpenXml.Wordprocessing.LeftBorder { Val = DocumentFormat.OpenXml.Wordprocessing.BorderValues.Single, Size = 6, Color = "CBD5E1" },
                                    new DocumentFormat.OpenXml.Wordprocessing.RightBorder { Val = DocumentFormat.OpenXml.Wordprocessing.BorderValues.Single, Size = 6, Color = "CBD5E1" },
                                    new DocumentFormat.OpenXml.Wordprocessing.InsideHorizontalBorder { Val = DocumentFormat.OpenXml.Wordprocessing.BorderValues.Single, Size = 4, Color = "E2E8F0" },
                                    new DocumentFormat.OpenXml.Wordprocessing.InsideVerticalBorder { Val = DocumentFormat.OpenXml.Wordprocessing.BorderValues.Single, Size = 4, Color = "E2E8F0" }
                                )
                            );
                            tbl.Append(tblPr);
                            return tbl;
                        };

                        body.Append(makePara(baslik, true, "center"));
                        body.Append(makePara(binaAdi + "  |  Tarih: " + DateTime.Now.ToString("dd.MM.yyyy"), false, "center"));

                        var t1 = createBorderedTable();
                        var rH1 = new DocumentFormat.OpenXml.Wordprocessing.TableRow();
                        rH1.Append(makeCell("GİDER TÜRÜ", true, false, "1E293B"));
                        rH1.Append(makeCell(oncekiYil + " YILI TOPLAM", true, true, "1E293B"));
                        rH1.Append(makeCell(yil + " YILI TOPLAM", true, true, "1E293B"));
                        rH1.Append(makeCell("ARTIŞ", true, true, "1E293B"));
                        t1.Append(rH1);

                        foreach (var g in filtreliGruplar)
                        {
                            var row = new DocumentFormat.OpenXml.Wordprocessing.TableRow();
                            row.Append(makeCell(g.Ad, false, false, null));
                            row.Append(makeCell(F(g.OncekiTutar) + " ₺", false, true, null));
                            row.Append(makeCell(F(g.Tutar) + " ₺", false, true, null));
                            row.Append(makeCell(Artis(g.OncekiTutar, g.Tutar), false, true, null));
                            t1.Append(row);
                        }
                        Action<string, string, string, string, string> addWRow = (c1, c2, c3, c4, bg) =>
                        {
                            var row = new DocumentFormat.OpenXml.Wordprocessing.TableRow();
                            row.Append(makeCell(c1, true, false, bg));
                            row.Append(makeCell(c2, true, true, bg));
                            row.Append(makeCell(c3, true, true, bg));
                            row.Append(makeCell(c4, true, true, bg));
                            t1.Append(row);
                        };
                        addWRow("TOPLAM", F(oncekiToplam) + " ₺", F(buYilToplam) + " ₺", Artis(oncekiToplam, buYilToplam), "F1F5F9");
                        addWRow("DAİRE BAŞINA DÜŞEN (AYLIK)", F(prevKisiBasi) + " ₺", F(curKisiBasi) + " ₺", Artis(prevKisiBasi, curKisiBasi), "F1F5F9");
                        addWRow("TOPLANAN AİDAT (YILLIK)", F(oncekiToplananAidat) + " ₺", F(toplananAidat) + " ₺", Artis(oncekiToplananAidat, toplananAidat), "F1F5F9");
                        body.Append(t1);

                        body.Append(makePara("", false, "left"));
                        if (!string.IsNullOrWhiteSpace(notMetni))
                        {
                            foreach (var line in notMetni.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                                body.Append(makePara(line, false, "center"));
                        }

                        var t2 = createBorderedTable();
                        var rH2 = new DocumentFormat.OpenXml.Wordprocessing.TableRow();
                        rH2.Append(makeCell("GİDER TÜRÜ", true, false, "1E293B"));
                        rH2.Append(makeCell(gelecekYil + " YILLIK BEKLENEN", true, true, "1E293B"));
                        rH2.Append(makeCell(gelecekYil + " AYLIK BEKLENEN", true, true, "1E293B"));
                        t2.Append(rH2);

                        foreach (var b in beklenenListe)
                        {
                            var row = new DocumentFormat.OpenXml.Wordprocessing.TableRow();
                            row.Append(makeCell(b.Ad, false, false, null));
                            row.Append(makeCell(F(b.Yillik) + " ₺", false, true, null));
                            row.Append(makeCell(F(Math.Round(b.Yillik / 12m, 2)) + " ₺", false, true, null));
                            t2.Append(row);
                        }
                        var rTot = new DocumentFormat.OpenXml.Wordprocessing.TableRow();
                        rTot.Append(makeCell("TOPLAM", true, false, "F1F5F9"));
                        rTot.Append(makeCell(F(beklenenToplamYillik) + " ₺", true, true, "F1F5F9"));
                        rTot.Append(makeCell(F(beklenenToplamAylik) + " ₺", true, true, "F1F5F9"));
                        t2.Append(rTot);

                        var rGerek = new DocumentFormat.OpenXml.Wordprocessing.TableRow();
                        rGerek.Append(makeCell("DAİRE BAŞI GEREKEN AYLIK AİDAT (" + daireSayisi + " daire)", true, false, "F1F5F9"));
                        rGerek.Append(makeCell(F(beklenenKisiBasi * 12m) + " ₺", true, true, "F1F5F9"));
                        rGerek.Append(makeCell(F(beklenenKisiBasi) + " ₺", true, true, "F1F5F9"));
                        t2.Append(rGerek);

                        var rOner = new DocumentFormat.OpenXml.Wordprocessing.TableRow();
                        rOner.Append(makeCell("ÖNERİLEN / ZAMLI AYLIK AİDAT", true, false, "DCFCE7"));
                        rOner.Append(makeCell(F(onerilenAidat * 12m) + " ₺", true, true, "DCFCE7"));
                        rOner.Append(makeCell(F(onerilenAidat) + " ₺", true, true, "DCFCE7"));
                        t2.Append(rOner);

                        body.Append(t2);
                        mainPart.Document.Save();
                    }
                    return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", dosyaAdiBaz + ".docx");
                }
            }

            // Varsayılan: PDF (iTextSharp)
            using (var ms = new MemoryStream())
            {
                var doc = new Document(PageSize.A4, 30, 30, 28, 28);
                PdfWriter.GetInstance(doc, ms).CloseStream = false;
                doc.Open();

                string arialPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont bf = System.IO.File.Exists(arialPath)
                    ? BaseFont.CreateFont(arialPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED)
                    : BaseFont.CreateFont(BaseFont.HELVETICA, BaseFont.CP1250, BaseFont.NOT_EMBEDDED);

                Font fTitle = new Font(bf, 13, Font.BOLD, new BaseColor(15, 23, 42));
                Font fSub = new Font(bf, 9, Font.NORMAL, new BaseColor(100, 116, 139));
                Font fHead = new Font(bf, 9, Font.BOLD, BaseColor.WHITE);
                Font fCell = new Font(bf, 9, Font.NORMAL, new BaseColor(30, 41, 59));
                Font fBold = new Font(bf, 9, Font.BOLD, new BaseColor(15, 23, 42));
                Font fNote = new Font(bf, 9, Font.ITALIC, new BaseColor(51, 65, 85));

                var pTitle = new Paragraph(baslik, fTitle) { Alignment = Element.ALIGN_CENTER, SpacingAfter = 3 };
                var pSub = new Paragraph(binaAdi + "  |  Çıktı Tarihi: " + DateTime.Now.ToString("dd.MM.yyyy"), fSub) { Alignment = Element.ALIGN_CENTER, SpacingAfter = 12 };
                doc.Add(pTitle);
                doc.Add(pSub);

                Func<string, Font, int, BaseColor, PdfPCell> pdfCell = (txt, font, align, bg) =>
                {
                    var cell = new PdfPCell(new Phrase(txt ?? "", font))
                    {
                        HorizontalAlignment = align,
                        VerticalAlignment = Element.ALIGN_MIDDLE,
                        PaddingTop = 5,
                        PaddingBottom = 5,
                        PaddingLeft = 7,
                        PaddingRight = 7,
                        BorderColor = new BaseColor(203, 213, 225)
                    };
                    if (bg != null) cell.BackgroundColor = bg;
                    return cell;
                };

                var hdrBg = new BaseColor(30, 41, 59);
                var sumBg = new BaseColor(241, 245, 249);
                var okBg = new BaseColor(220, 252, 231);

                var tbl1 = new PdfPTable(4) { WidthPercentage = 100, SpacingAfter = 12 };
                tbl1.SetWidths(new float[] { 38f, 23f, 23f, 16f });
                tbl1.AddCell(pdfCell("GİDER TÜRÜ", fHead, Element.ALIGN_LEFT, hdrBg));
                tbl1.AddCell(pdfCell(oncekiYil + " YILI TOPLAM", fHead, Element.ALIGN_RIGHT, hdrBg));
                tbl1.AddCell(pdfCell(yil + " YILI TOPLAM", fHead, Element.ALIGN_RIGHT, hdrBg));
                tbl1.AddCell(pdfCell("ARTIŞ", fHead, Element.ALIGN_RIGHT, hdrBg));

                foreach (var g in filtreliGruplar)
                {
                    tbl1.AddCell(pdfCell(g.Ad, fCell, Element.ALIGN_LEFT, null));
                    tbl1.AddCell(pdfCell(F(g.OncekiTutar) + " ₺", fCell, Element.ALIGN_RIGHT, null));
                    tbl1.AddCell(pdfCell(F(g.Tutar) + " ₺", fCell, Element.ALIGN_RIGHT, null));
                    tbl1.AddCell(pdfCell(Artis(g.OncekiTutar, g.Tutar), fCell, Element.ALIGN_RIGHT, null));
                }
                tbl1.AddCell(pdfCell("TOPLAM", fBold, Element.ALIGN_LEFT, sumBg));
                tbl1.AddCell(pdfCell(F(oncekiToplam) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));
                tbl1.AddCell(pdfCell(F(buYilToplam) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));
                tbl1.AddCell(pdfCell(Artis(oncekiToplam, buYilToplam), fBold, Element.ALIGN_RIGHT, sumBg));

                tbl1.AddCell(pdfCell("DAİRE BAŞINA DÜŞEN (AYLIK)", fBold, Element.ALIGN_LEFT, sumBg));
                tbl1.AddCell(pdfCell(F(prevKisiBasi) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));
                tbl1.AddCell(pdfCell(F(curKisiBasi) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));
                tbl1.AddCell(pdfCell(Artis(prevKisiBasi, curKisiBasi), fBold, Element.ALIGN_RIGHT, sumBg));

                tbl1.AddCell(pdfCell("TOPLANAN AİDAT (YILLIK)", fBold, Element.ALIGN_LEFT, sumBg));
                tbl1.AddCell(pdfCell(F(oncekiToplananAidat) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));
                tbl1.AddCell(pdfCell(F(toplananAidat) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));
                tbl1.AddCell(pdfCell(Artis(oncekiToplananAidat, toplananAidat), fBold, Element.ALIGN_RIGHT, sumBg));
                doc.Add(tbl1);

                if (!string.IsNullOrWhiteSpace(notMetni))
                {
                    var pNote = new Paragraph(notMetni.Trim(), fNote) { Alignment = Element.ALIGN_CENTER, SpacingBefore = 4, SpacingAfter = 12 };
                    doc.Add(pNote);
                }

                var tbl2 = new PdfPTable(3) { WidthPercentage = 100 };
                tbl2.SetWidths(new float[] { 46f, 27f, 27f });
                tbl2.AddCell(pdfCell("GİDER TÜRÜ", fHead, Element.ALIGN_LEFT, hdrBg));
                tbl2.AddCell(pdfCell(gelecekYil + " YILLIK BEKLENEN", fHead, Element.ALIGN_RIGHT, hdrBg));
                tbl2.AddCell(pdfCell(gelecekYil + " AYLIK BEKLENEN", fHead, Element.ALIGN_RIGHT, hdrBg));

                foreach (var b in beklenenListe)
                {
                    tbl2.AddCell(pdfCell(b.Ad, fCell, Element.ALIGN_LEFT, null));
                    tbl2.AddCell(pdfCell(F(b.Yillik) + " ₺", fCell, Element.ALIGN_RIGHT, null));
                    tbl2.AddCell(pdfCell(F(Math.Round(b.Yillik / 12m, 2)) + " ₺", fCell, Element.ALIGN_RIGHT, null));
                }
                tbl2.AddCell(pdfCell("TOPLAM", fBold, Element.ALIGN_LEFT, sumBg));
                tbl2.AddCell(pdfCell(F(beklenenToplamYillik) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));
                tbl2.AddCell(pdfCell(F(beklenenToplamAylik) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));

                tbl2.AddCell(pdfCell("DAİRE BAŞI GEREKEN AYLIK AİDAT (" + daireSayisi + " daire)", fBold, Element.ALIGN_LEFT, sumBg));
                tbl2.AddCell(pdfCell(F(beklenenKisiBasi * 12m) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));
                tbl2.AddCell(pdfCell(F(beklenenKisiBasi) + " ₺", fBold, Element.ALIGN_RIGHT, sumBg));

                tbl2.AddCell(pdfCell("ÖNERİLEN / ZAMLI AYLIK AİDAT", fBold, Element.ALIGN_LEFT, okBg));
                tbl2.AddCell(pdfCell(F(onerilenAidat * 12m) + " ₺", fBold, Element.ALIGN_RIGHT, okBg));
                tbl2.AddCell(pdfCell(F(onerilenAidat) + " ₺", fBold, Element.ALIGN_RIGHT, okBg));
                doc.Add(tbl2);

                doc.Close();
                return File(ms.ToArray(), "application/pdf", dosyaAdiBaz + ".pdf");
            }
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
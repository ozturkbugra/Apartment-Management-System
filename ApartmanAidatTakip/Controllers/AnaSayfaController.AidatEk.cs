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
        public ActionResult DaireBorclandir(string tip = null)
        {
            return RedirectToAction("TopluGecmisBorclandir", "AnaSayfa", new { tip = string.Equals(tip, "dukkan", StringComparison.OrdinalIgnoreCase) ? "dukkan" : null });
        }

        [HttpPost]
        public ActionResult DaireBorclandir(Aidat aidat, string tip = null)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            try
            {

                //buğra
                int yeniAyKodu;
                if (aidat.AidatAy == "Ocak")
                {
                    yeniAyKodu = 1;
                }
                else if (aidat.AidatAy == "Şubat")
                {
                    yeniAyKodu = 2;
                }
                else if (aidat.AidatAy == "Mart")
                {
                    yeniAyKodu = 3;
                }
                else if (aidat.AidatAy == "Nisan")
                {
                    yeniAyKodu = 4;
                }
                else if (aidat.AidatAy == "Mayıs")
                {
                    yeniAyKodu = 5;
                }
                else if (aidat.AidatAy == "Haziran")
                {
                    yeniAyKodu = 6;
                }
                else if (aidat.AidatAy == "Temmuz")
                {
                    yeniAyKodu = 7;
                }
                else if (aidat.AidatAy == "Ağustos")
                {
                    yeniAyKodu = 8;
                }
                else if (aidat.AidatAy == "Eylül")
                {
                    yeniAyKodu = 9;
                }
                else if (aidat.AidatAy == "Ekim")
                {
                    yeniAyKodu = 10;
                }
                else if (aidat.AidatAy == "Kasım")
                {
                    yeniAyKodu = 11;
                }
                else if (aidat.AidatAy == "Aralık")
                {
                    yeniAyKodu = 12;
                }
                else
                {
                    yeniAyKodu = 0; // Hatalı ay girişi durumu için
                }

                // Şu anki ay ve yılı alıyoruz
                int buAy = DateTime.Now.Month;
                int buYil = DateTime.Now.Year;

                // Gelecek dönem eklenmemesi kontrolü
                if (aidat.AidatYil > buYil || (aidat.AidatYil == buYil && yeniAyKodu > buAy))
                {
                    ViewBag.Daireler = db.Dairelers.Where(x => x.BinaID == BinaID).OrderBy(x => x.DaireNo).ToList();

                    TempData["Hata"] = "Vakti gelmemiş dönemi ekleyemezsiniz.";
                    return View();
                }


                var sonKasaDonemi = db.Kasas
                              .Where(x => x.BinaID == BinaID)
                              .OrderByDescending(x => x.KasaYil)
                              .ThenByDescending(x => x.AyKodu)
                              .FirstOrDefault();

                // Eğer daha önce bir dönem eklendiyse ve yeni dönem eski bir dönemse hata döndür
                if (sonKasaDonemi != null && (aidat.AidatYil < sonKasaDonemi.KasaYil || (aidat.AidatYil == sonKasaDonemi.KasaYil && yeniAyKodu < sonKasaDonemi.AyKodu)))
                {
                    ViewBag.Daireler = db.Dairelers.Where(x => x.BinaID == BinaID).OrderBy(x => x.DaireNo).ToList();
                    TempData["Hata"] = "Önceki aylara dönem ekleyemezsiniz!";
                    return View();
                }


                var aidatvarmi = db.Aidats.Where(x => x.BinaID == BinaID && x.DaireNo == aidat.DaireNo && x.AidatYil == aidat.AidatYil && x.AidatAy == aidat.AidatAy && x.Durum == "A").FirstOrDefault();
                if (aidatvarmi == null)
                {
                    aidat.BinaID = BinaID;
                    aidat.Durum = "A";
                    aidat.ZamEklendiMi = "H";
                    db.Aidats.Add(aidat);
                    Hareketler hareketler = new Hareketler()
                    {
                        BinaID = BinaID,
                        KullaniciID = KullaniciID,
                        OlayAciklama = aidat.DaireNo + " dairesine " + aidat.AidatTutar + " tutarında " + aidat.AidatAy + " - " + aidat.AidatYil + " borçlandırılmıştır.",
                        Tarih = DateTime.Now,
                        Tur = "Ekleme",
                    };
                    db.Hareketlers.Add(hareketler);
                    var dairesorgu = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == aidat.DaireNo).FirstOrDefault();
                    dairesorgu.Borc += aidat.AidatTutar;
                    db.SaveChanges();
                    TempData["Basarili"] = "Daire Başarıyla Borçlandırıldı.";
                }
                else
                {
                    TempData["Hata"] = "Bu Daireye Aynı Aidatı Zaten Eklediniz !";
                }
                ViewBag.Daireler = db.Dairelers.Where(x => x.BinaID == BinaID).OrderBy(x => x.DaireNo).ToList();
            }
            catch (Exception)
            {
                TempData["Hata"] = "Bir Hata Oluştu !";
                ViewBag.Daireler = db.Dairelers.Where(x => x.BinaID == BinaID).OrderBy(x => x.DaireNo).ToList();
            }



            return View();
        }


        [HttpPost]
        public ActionResult EkstraAidatEkEkle(Aidat aidat, string Tur)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            try
            {
                string ayadi = DateTime.Now.ToString("MMMM");
                int yil = DateTime.Now.Year;

                if (Tur == "1")
                {

                    var aidatsayi = db.Aidats.Where(x => x.BinaID == BinaID && x.DaireNo == aidat.DaireNo && x.AidatAy.Contains(ayadi) && x.AidatYil == yil).Count();

                    aidatsayi++;

                    aidat.AidatAy = ayadi + "-" + aidatsayi;
                    aidat.AidatYil = yil;
                    aidat.BinaID = BinaID;
                    aidat.Durum = "A";
                    aidat.ZamEklendiMi = "H";
                    db.Aidats.Add(aidat);

                    var dairesorgu = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == aidat.DaireNo).FirstOrDefault();
                    dairesorgu.Borc += aidat.AidatTutar;
                    db.SaveChanges();
                    TempData["Basarili"] = "Ekstra Aidat Eklenmiştir";


                }
                else
                {
                    var eksayi = db.Eks.Where(x => x.BinaID == BinaID && x.DaireNo == aidat.DaireNo && x.EkAy.Contains(ayadi) && x.EkYil == yil).Count();
                    eksayi++;

                    Ek yeniek = new Ek()
                    {
                        EkAy = ayadi + "-" + eksayi,
                        EkYil = yil,
                        BinaID = BinaID,
                        DaireNo = aidat.DaireNo,
                        Durum = "A",
                        EkTutar = aidat.AidatTutar

                    };
                    db.Eks.Add(yeniek);

                    var dairesorgu = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == aidat.DaireNo).FirstOrDefault();
                    dairesorgu.Borc += aidat.AidatTutar;
                    db.SaveChanges();
                    TempData["Basarili"] = "Ekstra Ek Eklenmiştir";


                }

                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = aidat.DaireNo + " ekstra borçlandırılmıştır",
                    Tarih = DateTime.Now,
                    Tur = "Ekleme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();

                ViewBag.Daireler = db.Dairelers.Where(x => x.BinaID == BinaID).OrderBy(x => x.DaireNo).ToList();

            }
            catch (Exception)
            {
                TempData["Hata"] = "Bir Hata Oluştu !";
                ViewBag.Daireler = db.Dairelers.Where(x => x.BinaID == BinaID).OrderBy(x => x.DaireNo).ToList();
            }



            bool dukkanYonlendir = db.Dairelers.Any(x => x.BinaID == BinaID && x.DaireNo == aidat.DaireNo && x.DukkanMi);
            return RedirectToAction("DaireBorclandir", "AnaSayfa", new { tip = dukkanYonlendir ? "dukkan" : "daire" });
        }


        // ======================================================================
        // TOPLU GEÇMİŞE DÖNÜK BORÇLANDIRMA
        // Seçilen ay/yıl için, seçili (checkbox'u işaretli) her daireye ayrı tutar
        // ve ayrı tür (Aidat / Demirbaş) ile borç yazar. Dönem (Kasa) oluşturmaz;
        // bireysel DaireBorclandir gibi çalışır ama birden çok daireyi tek seferde
        // ve geçmiş aylara da işleyebilir. Gelecek ay engellenir, geçmiş serbesttir.
        // ======================================================================
        public ActionResult TopluGecmisBorclandir(string tip = null, string tab = null)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            bool dukkanSayfasi = string.Equals(tip, "dukkan", StringComparison.OrdinalIgnoreCase);
            ViewBag.Daireler = db.Dairelers.AsNoTracking()
                .Where(x => x.BinaID == BinaID && (!dukkanSayfasi || x.DukkanMi))
                .OrderBy(x => x.DaireNo)
                .ToList();
            ViewBag.OdenmeyenAidatlar = OdenmeyenAidatlariYukle(BinaID, dukkanSayfasi);
            ViewBag.Tip = dukkanSayfasi ? "dukkan" : "all";
            ViewBag.ActiveTab = string.Equals(tab, "gecikme", StringComparison.OrdinalIgnoreCase) ? "gecikme" : "borclandir";
            Session["Aktif"] = dukkanSayfasi ? "DukkanBorclandir" : "TopluGecmisBorclandir";
            Sabit();
            return View();
        }

        private List<OdenmeyenAidatSatir> OdenmeyenAidatlariYukle(int binaID, bool dukkanSayfasi)
        {
            int buYil = DateTime.Now.Year;
            string buAyTr = DateTime.Now.ToString("MMMM", new System.Globalization.CultureInfo("tr-TR"));

            var daireler = db.Dairelers.AsNoTracking()
                .Where(x => x.BinaID == binaID)
                .ToList()
                .Where(x => x.DaireNo.HasValue)
                .ToDictionary(x => x.DaireNo.Value, x => x);

            var ham = db.Aidats.AsNoTracking()
                .Where(x => x.BinaID == binaID && x.Durum == "A" && !(x.AidatYil == buYil && x.AidatAy == buAyTr))
                .ToList();

            var sonuc = new List<OdenmeyenAidatSatir>();
            foreach (var item in ham)
            {
                if (!item.DaireNo.HasValue) continue;
                Daireler d;
                if (!daireler.TryGetValue(item.DaireNo.Value, out d)) continue;
                if (d.DukkanMi != dukkanSayfasi) continue;

                sonuc.Add(new OdenmeyenAidatSatir
                {
                    AidatID = item.AidatID,
                    DaireNo = item.DaireNo.Value,
                    AdSoyad = d.AdSoyad ?? "",
                    DukkanMi = d.DukkanMi,
                    AidatAy = item.AidatAy ?? "",
                    AidatYil = item.AidatYil ?? 0,
                    AidatTutar = item.AidatTutar ?? 0m,
                    ZamliMi = item.ZamEklendiMi == "E"
                });
            }

            return sonuc
                .OrderByDescending(x => x.AidatYil)
                .ThenByDescending(x => AyKoduBul(x.AidatAy))
                .ThenBy(x => x.DaireNo)
                .ToList();
        }

        [HttpPost]
        public ActionResult TopluGecmisBorclandir(string AidatAy, int AidatYil, int[] DaireNolar, string[] Tutarlar, string[] Turler, string tip = null)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            bool dukkanSayfasi = string.Equals(tip, "dukkan", StringComparison.OrdinalIgnoreCase);
            ViewBag.Tip = dukkanSayfasi ? "dukkan" : "all";
            ViewBag.ActiveTab = "borclandir";
            Session["Aktif"] = dukkanSayfasi ? "DukkanBorclandir" : "TopluGecmisBorclandir";

            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    int yeniAyKodu = AyKoduBul(AidatAy);
                    if (yeniAyKodu == 0)
                    {
                        TempData["Hata"] = "Geçersiz ay seçimi.";
                        ViewBag.Daireler = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID && (!dukkanSayfasi || x.DukkanMi)).OrderBy(x => x.DaireNo).ToList();
                        ViewBag.OdenmeyenAidatlar = OdenmeyenAidatlariYukle(BinaID, dukkanSayfasi);
                        Sabit();
                        return View();
                    }

                    // Gelecek dönem engeli (geçmiş serbest, bu özelliğin amacı geçmişe dönük borçlandırmadır)
                    int buAy = DateTime.Now.Month;
                    int buYil = DateTime.Now.Year;
                    if (AidatYil > buYil || (AidatYil == buYil && yeniAyKodu > buAy))
                    {
                        TempData["Hata"] = "Vakti gelmemiş (gelecek) bir döneme borçlandırma yapamazsınız.";
                        ViewBag.Daireler = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID && (!dukkanSayfasi || x.DukkanMi)).OrderBy(x => x.DaireNo).ToList();
                        ViewBag.OdenmeyenAidatlar = OdenmeyenAidatlariYukle(BinaID, dukkanSayfasi);
                        Sabit();
                        return View();
                    }

                    if (DaireNolar == null || DaireNolar.Length == 0)
                    {
                        TempData["Hata"] = "Borçlandırılacak daire seçmediniz.";
                        ViewBag.Daireler = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID && (!dukkanSayfasi || x.DukkanMi)).OrderBy(x => x.DaireNo).ToList();
                        ViewBag.OdenmeyenAidatlar = OdenmeyenAidatlariYukle(BinaID, dukkanSayfasi);
                        Sabit();
                        return View();
                    }

                    var daireler = db.Dairelers.Where(x => x.BinaID == BinaID).ToList();

                    // MÜKERRER YÖNETİMİ (sıralı ek numara):
                    // Bu ay/yıl için (ödenmiş/ödenmemiş fark etmeksizin) daha önce HERHANGİ bir kayıt
                    // (aidat veya ek) varsa, bütün parti tek tip olacak şekilde ay adına sıralı bir
                    // numara eklenir (ör. "Mayıs - 2"). Böylece geçmişe dönük ekleme ile asıl dönem
                    // birbirine karışmaz ve iki ayrı "Mayıs 2026" mükerrer gibi görünmez.
                    // Numara, mevcut en büyük numaranın bir fazlasıdır; hiç kayıt yoksa düz ay adı kullanılır.
                    string baseAy = AidatAy;
                    string ekOnek = baseAy + " - "; // "Mayıs - "

                    var dukkanNolari = dukkanSayfasi
                        ? daireler.Where(x => x.DukkanMi && x.DaireNo.HasValue).Select(x => x.DaireNo.Value).ToList()
                        : new List<int>();

                    var mevcutAidatAylar = db.Aidats.AsNoTracking()
                        .Where(x => x.BinaID == BinaID && x.AidatYil == AidatYil
                                    && (!dukkanSayfasi || (x.DaireNo.HasValue && dukkanNolari.Contains(x.DaireNo.Value)))
                                    && (x.AidatAy == baseAy || x.AidatAy.StartsWith(ekOnek)))
                        .Select(x => x.AidatAy).ToList();
                    var mevcutEkAylar = db.Eks.AsNoTracking()
                        .Where(x => x.BinaID == BinaID && x.EkYil == AidatYil
                                    && (!dukkanSayfasi || (x.DaireNo.HasValue && dukkanNolari.Contains(x.DaireNo.Value)))
                                    && (x.EkAy == baseAy || x.EkAy.StartsWith(ekOnek)))
                        .Select(x => x.EkAy).ToList();

                    string efektifAidatAy = SiraliAyEtiketiBul(baseAy, mevcutAidatAylar);
                    string efektifEkAy = SiraliAyEtiketiBul(baseAy, mevcutEkAylar);
                    bool etiketlendi = (efektifAidatAy != baseAy || efektifEkAy != baseAy);

                    int eklenenSayisi = 0;
                    int atlananSayisi = 0;

                    for (int i = 0; i < DaireNolar.Length; i++)
                    {
                        int daireNo = DaireNolar[i];
                        string turHam = (Turler != null && i < Turler.Length) ? Turler[i] : "aidat";
                        decimal tutar = TutarParse((Tutarlar != null && i < Tutarlar.Length) ? Tutarlar[i] : null);

                        if (tutar <= 0)
                        {
                            atlananSayisi++;
                            continue; // tutar girilmemiş daire atlanır
                        }

                        var daire = daireler.FirstOrDefault(x => x.DaireNo == daireNo);
                        if (daire == null) { atlananSayisi++; continue; }

                        bool demirbasMi = (turHam == "demirbas" || turHam == "2");

                        if (demirbasMi)
                        {
                            db.Eks.Add(new Ek()
                            {
                                EkAy = efektifEkAy,
                                EkYil = AidatYil,
                                EkTutar = tutar,
                                DaireNo = daireNo,
                                BinaID = BinaID,
                                Durum = "A",
                            });
                        }
                        else
                        {
                            db.Aidats.Add(new Aidat()
                            {
                                AidatAy = efektifAidatAy,
                                AidatYil = AidatYil,
                                AidatTutar = tutar,
                                DaireNo = daireNo,
                                BinaID = BinaID,
                                Durum = "A",
                                ZamEklendiMi = "H",
                            });
                        }

                        daire.Borc += tutar;
                        eklenenSayisi++;
                    }

                    if (eklenenSayisi == 0)
                    {
                        transaction.Rollback();
                        TempData["Hata"] = "Hiçbir daire borçlandırılmadı. (Hiçbir daireye tutar girilmemiş olabilir.)";
                        ViewBag.Daireler = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID && (!dukkanSayfasi || x.DukkanMi)).OrderBy(x => x.DaireNo).ToList();
                        ViewBag.OdenmeyenAidatlar = OdenmeyenAidatlariYukle(BinaID, dukkanSayfasi);
                        Sabit();
                        return View();
                    }

                    // Tüm aidat/ek eklemeleri ve borç güncellemeleri tek SaveChanges ile
                    string birimEtiket = dukkanSayfasi ? "dükkan" : "daire";
                    string ozetAy = efektifAidatAy == efektifEkAy ? efektifAidatAy : (efektifAidatAy + " / " + efektifEkAy);
                    db.Hareketlers.Add(new Hareketler()
                    {
                        BinaID = BinaID,
                        KullaniciID = KullaniciID,
                        OlayAciklama = ozetAy + " - " + AidatYil + " dönemi için " + eklenenSayisi + " " + birimEtiket + " toplu (geçmişe dönük) borçlandırılmıştır.",
                        Tarih = DateTime.Now,
                        Tur = "Ekleme",
                    });

                    db.SaveChanges();
                    transaction.Commit();

                    TempData["Basarili"] = eklenenSayisi + " " + birimEtiket + " \"" + baseAy + " " + AidatYil + "\" dönemi için borçlandırıldı." +
                        (atlananSayisi > 0 ? " (" + atlananSayisi + " " + birimEtiket + " tutar girilmediği için atlandı.)" : "");
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    TempData["Hata"] = "Bir hata oluştu! İşlemler geri alındı. Detay: " + ex.Message;
                }
            }

            ViewBag.Daireler = db.Dairelers.AsNoTracking()
                .Where(x => x.BinaID == BinaID && (!dukkanSayfasi || x.DukkanMi))
                .OrderBy(x => x.DaireNo)
                .ToList();
            ViewBag.OdenmeyenAidatlar = OdenmeyenAidatlariYukle(BinaID, dukkanSayfasi);
            Sabit();
            return View();
        }

        // Mevcut ay etiketlerine göre çakışma yoksa düz ay adını, varsa "Ay - N" sıralı etiketini döner.
        private static string SiraliAyEtiketiBul(string baseAy, List<string> mevcutEtiketler)
        {
            string ekOnek = baseAy + " - ";
            int mevcutMaxNo = 0;
            foreach (var et in mevcutEtiketler)
            {
                if (et == baseAy)
                {
                    if (mevcutMaxNo < 1) mevcutMaxNo = 1;
                }
                else if (et != null && et.StartsWith(ekOnek))
                {
                    int no;
                    if (int.TryParse(et.Substring(ekOnek.Length).Trim(), out no) && no > mevcutMaxNo)
                        mevcutMaxNo = no;
                }
            }
            return (mevcutMaxNo == 0) ? baseAy : (ekOnek + (mevcutMaxNo + 1));
        }

        // Ay adını ay koduna çevirir (0 = geçersiz). Yardımcı.
        private int AyKoduBul(string ay)
        {
            switch (ay)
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

        // "1.500" / "1.250,50" / "1500" gibi girişleri decimal'e çevirir (binlik nokta ayracı temizlenir).
        private decimal TutarParse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            s = s.Replace(".", "").Replace(" ", "").Trim();
            decimal d;
            if (decimal.TryParse(s.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out d))
                return d;
            return 0;
        }


        public ActionResult EklenenAidatlar()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "EklenenAidatlar";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            ViewBag.Aidatlar = db.AidatViews.Where(x => x.BinaID == BinaID && x.Durum == "A").OrderByDescending(x => x.AidatID).ToList();
            return View();

        }

        public ActionResult AidatDuzenle(int? id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var Aidatlar = db.Aidats.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.AidatID == id).FirstOrDefault();
            if (id == null || Aidatlar == null)
            {
                return RedirectToAction("EklenenAidatlar", "AnaSayfa");
            }
            else
            {
                ViewBag.a = Aidatlar;
                return View();
            }
        }

        [HttpPost]
        public ActionResult AidatDuzenle(Aidat aidat, int AidatID)
        {
            try
            {
                if (aidat.AidatTutar != null)
                {
                    HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                    int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                    int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
                    var Aidatlar = db.Aidats.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.AidatID == AidatID).FirstOrDefault();
                    Aidatlar.AidatTutar = aidat.AidatTutar;
                    db.SaveChanges();

                    var daire = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == Aidatlar.DaireNo).FirstOrDefault();
                    var dairetoplam = db.Aidats.Where(x => x.BinaID == BinaID && x.DaireNo == Aidatlar.DaireNo && x.Durum == "A").Sum(x => (decimal?)x.AidatTutar) ?? 0;
                    var ektoplam = db.Eks.Where(x => x.BinaID == BinaID && x.DaireNo == Aidatlar.DaireNo && x.Durum == "A").Sum(x => (decimal?)x.EkTutar) ?? 0;

                    daire.Borc = dairetoplam + ektoplam;
                    db.SaveChanges();

                    Hareketler hareketler = new Hareketler()
                    {
                        BinaID = BinaID,
                        KullaniciID = KullaniciID,
                        OlayAciklama = daire.DaireNo + " nolu dairenin " + Aidatlar.AidatAy + " - " + Aidatlar.AidatYil + " aidatı " + aidat.AidatTutar + " tl olarak güncellenmiştir.",
                        Tarih = DateTime.Now,
                        Tur = "Güncelleme",
                    };
                    db.Hareketlers.Add(hareketler);
                    db.SaveChanges();

                    TempData["Basarili"] = "Aidat Başarıyla Güncellendi";
                }
                else
                {
                    TempData["Hata"] = "Tutarı Boş Bırakamazsınız onun yerine 0 yazınız!";

                }

            }
            catch (Exception)
            {
                TempData["Hata"] = "Bir Hata Oluştu!";

            }

            return RedirectToAction("EklenenAidatlar", "AnaSayfa");
        }


        public ActionResult AidatSil(int? id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            try
            {
                HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
                var Aidatlar = db.Aidats.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.AidatID == id).FirstOrDefault();

                if (id != null && Aidatlar != null)
                {
                    var DaireNo2 = Aidatlar.DaireNo;

                    var DaireIDsorgu = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == DaireNo2).FirstOrDefault();
                    var DaireID = DaireIDsorgu.DaireID;
                    var makbuzvarmi = db.MakbuzSatirs.Where(x => x.BinaID == BinaID && x.AyAdi == Aidatlar.AidatAy && x.YilAdi == Aidatlar.AidatYil && x.Durum == "A" && x.DaireID == DaireID).FirstOrDefault();
                    if (makbuzvarmi == null)
                    {
                        Aidatlar.Durum = "S";
                        db.SaveChanges();
                        var daire = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == Aidatlar.DaireNo).FirstOrDefault();
                        var dairetoplam = db.Aidats.Where(x => x.BinaID == BinaID && x.DaireNo == Aidatlar.DaireNo && x.Durum == "A").Sum(x => (decimal?)x.AidatTutar) ?? 0;
                        var ektoplam = db.Eks.Where(x => x.BinaID == BinaID && x.DaireNo == Aidatlar.DaireNo && x.Durum == "A").Sum(x => (decimal?)x.EkTutar) ?? 0;

                        daire.Borc = dairetoplam + ektoplam;
                        db.SaveChanges();

                        Hareketler hareketler = new Hareketler()
                        {
                            BinaID = BinaID,
                            KullaniciID = KullaniciID,
                            OlayAciklama = daire.DaireNo + " nolu dairenin " + Aidatlar.AidatAy + " - " + Aidatlar.AidatYil + " aidatı " + Aidatlar.AidatTutar + " tl tutarındaki aidatı silinmiştir.",
                            Tarih = DateTime.Now,
                            Tur = "Silme",
                        };
                        db.Hareketlers.Add(hareketler);
                        db.SaveChanges();

                        TempData["Basarili"] = "Aidat Başarıyla Silindi";
                    }
                    else
                    {
                        TempData["Hata"] = "Bu Aidatla İlgili Makbuz Oluşturulmuştur Önce Makbuzu Silmelisiniz.!";
                    }
                }


            }
            catch (Exception)
            {
                TempData["Hata"] = "Bir Hata Oluştu!";

            }

            return RedirectToAction("EklenenAidatlar", "AnaSayfa");
        }

        // Toplu aidat silme: seçili AidatID'leri soft-delete eder (Durum="S").
        // Makbuzu olan aidatlar atlanır. Etkilenen dairelerin borcu yeniden hesaplanır.
        [HttpPost]
        public ActionResult AidatTopluSil(int[] ids)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            if (ids == null || ids.Length == 0)
            {
                TempData["Hata"] = "Silinecek kayıt seçmediniz.";
                return RedirectToAction("EklenenAidatlar", "AnaSayfa");
            }

            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    var aidatlar = db.Aidats.Where(x => x.BinaID == BinaID && x.Durum == "A" && ids.Contains(x.AidatID)).ToList();

                    // Daire No -> DaireID eşlemesi
                    var daireMap = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID)
                        .ToDictionary(x => x.DaireNo, x => x.DaireID);

                    // Makbuz satırı olan (Ay+Yıl+DaireID) kombinasyonları (tek sorgu)
                    var makbuzSet = new HashSet<string>(
                        db.MakbuzSatirs.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A")
                            .Select(x => x.AyAdi + "|" + x.YilAdi + "|" + x.DaireID).ToList());

                    int silinen = 0, atlanan = 0;
                    var etkilenenDaireNolar = new HashSet<int?>();

                    foreach (var a in aidatlar)
                    {
                        int? daireID = (a.DaireNo != null && daireMap.ContainsKey(a.DaireNo)) ? daireMap[a.DaireNo] : (int?)null;
                        string anahtar = a.AidatAy + "|" + a.AidatYil + "|" + daireID;

                        if (daireID == null || makbuzSet.Contains(anahtar))
                        {
                            atlanan++;
                            continue; // makbuzu olan atlanır
                        }

                        a.Durum = "S";
                        etkilenenDaireNolar.Add(a.DaireNo);
                        silinen++;
                    }

                    if (silinen > 0)
                    {
                        db.SaveChanges(); // durum değişiklikleri DB'ye yansısın ki borç hesabı doğru olsun

                        foreach (var dno in etkilenenDaireNolar)
                        {
                            var daire = db.Dairelers.FirstOrDefault(x => x.BinaID == BinaID && x.DaireNo == dno);
                            if (daire == null) continue;
                            var dairetoplam = db.Aidats.Where(x => x.BinaID == BinaID && x.DaireNo == dno && x.Durum == "A").Sum(x => (decimal?)x.AidatTutar) ?? 0;
                            var ektoplam = db.Eks.Where(x => x.BinaID == BinaID && x.DaireNo == dno && x.Durum == "A").Sum(x => (decimal?)x.EkTutar) ?? 0;
                            daire.Borc = dairetoplam + ektoplam;
                        }

                        db.Hareketlers.Add(new Hareketler()
                        {
                            BinaID = BinaID,
                            KullaniciID = KullaniciID,
                            OlayAciklama = silinen + " aidat kaydı toplu olarak silinmiştir.",
                            Tarih = DateTime.Now,
                            Tur = "Silme",
                        });

                        db.SaveChanges();
                    }

                    transaction.Commit();

                    if (silinen > 0)
                        TempData["Basarili"] = silinen + " aidat kaydı silindi." + (atlanan > 0 ? " (" + atlanan + " kayıt makbuzu olduğu için atlandı.)" : "");
                    else
                        TempData["Hata"] = atlanan > 0 ? "Seçilen kayıtların tamamının makbuzu olduğu için hiçbiri silinmedi." : "Silinecek uygun kayıt bulunamadı.";
                }
                catch (Exception)
                {
                    transaction.Rollback();
                    TempData["Hata"] = "Bir Hata Oluştu! İşlemler geri alındı.";
                }
            }

            return RedirectToAction("EklenenAidatlar", "AnaSayfa");
        }

        public ActionResult EklenenEkler()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "EklenenEkler";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            ViewBag.Ekler = db.EkViews.Where(x => x.BinaID == BinaID && x.Durum == "A").OrderByDescending(x => x.EkID).ToList();
            return View();

        }
        public ActionResult EkDuzenle(int? id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var Ekler = db.Eks.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.EkID == id).FirstOrDefault();
            if (id == null || Ekler == null)
            {
                return RedirectToAction("EklenenAidatlar", "AnaSayfa");
            }
            else
            {
                ViewBag.a = Ekler;
                return View();
            }
        }

        [HttpPost]
        public ActionResult EkDuzenle(Ek ek, int EkID)
        {
            try
            {
                if (ek.EkTutar != null)
                {
                    HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                    int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                    int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
                    var Ekler = db.Eks.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.EkID == EkID).FirstOrDefault();
                    Ekler.EkTutar = ek.EkTutar;
                    db.SaveChanges();

                    var daire = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == Ekler.DaireNo).FirstOrDefault();
                    var dairetoplam = db.Aidats.Where(x => x.BinaID == BinaID && x.DaireNo == Ekler.DaireNo && x.Durum == "A").Sum(x => (decimal?)x.AidatTutar) ?? 0;
                    var ektoplam = db.Eks.Where(x => x.BinaID == BinaID && x.DaireNo == Ekler.DaireNo && x.Durum == "A").Sum(x => (decimal?)x.EkTutar) ?? 0;

                    daire.Borc = dairetoplam + ektoplam;
                    db.SaveChanges();

                    Hareketler hareketler = new Hareketler()
                    {
                        BinaID = BinaID,
                        KullaniciID = KullaniciID,
                        OlayAciklama = daire.DaireNo + " nolu dairenin " + Ekler.EkAy + " - " + Ekler.EkYil + " eki " + ek.EkTutar + " tl olarak güncellenmiştir.",
                        Tarih = DateTime.Now,
                        Tur = "Güncelleme",
                    };
                    db.Hareketlers.Add(hareketler);
                    db.SaveChanges();

                    TempData["Basarili"] = "Ek Başarıyla Güncellendi";
                }
                else
                {
                    TempData["Hata"] = "Tutarı Boş Bırakamazsınız onun yerine 0 yazınız!";

                }

            }
            catch (Exception)
            {
                TempData["Hata"] = "Bir Hata Oluştu!";

            }

            return RedirectToAction("EklenenEkler", "AnaSayfa");
        }


        public ActionResult EkSil(int? id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            try
            {
                HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
                var Ekler = db.Eks.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.EkID == id).FirstOrDefault();




                if (id != null && Ekler != null)
                {
                    var DaireNo2 = Ekler.DaireNo;

                    var DaireIDsorgu = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == DaireNo2).FirstOrDefault();
                    var DaireID = DaireIDsorgu.DaireID;
                    var makbuzvarmi = db.MakbuzSatirs.Where(x => x.BinaID == BinaID && x.AyAdi == Ekler.EkAy && x.YilAdi == Ekler.EkYil && x.DaireID == DaireID && x.Durum == "A").FirstOrDefault();
                    if (makbuzvarmi == null)
                    {
                        Ekler.Durum = "S";
                        db.SaveChanges();
                        var daire = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireNo == Ekler.DaireNo).FirstOrDefault();
                        var dairetoplam = db.Aidats.Where(x => x.BinaID == BinaID && x.DaireNo == Ekler.DaireNo && x.Durum == "A").Sum(x => (decimal?)x.AidatTutar) ?? 0;
                        var ektoplam = db.Eks.Where(x => x.BinaID == BinaID && x.DaireNo == Ekler.DaireNo && x.Durum == "A").Sum(x => (decimal?)x.EkTutar) ?? 0;

                        daire.Borc = dairetoplam + ektoplam;
                        db.SaveChanges();

                        Hareketler hareketler = new Hareketler()
                        {
                            BinaID = BinaID,
                            KullaniciID = KullaniciID,
                            OlayAciklama = daire.DaireNo + " nolu dairenin " + Ekler.EkAy + " - " + Ekler.EkYil + " aidatı " + Ekler.EkTutar + " tl tutarındaki aidatı silinmiştir.",
                            Tarih = DateTime.Now,
                            Tur = "Silme",
                        };
                        db.Hareketlers.Add(hareketler);
                        db.SaveChanges();

                        TempData["Basarili"] = "Ek Başarıyla Silindi";
                    }
                    else
                    {
                        TempData["Hata"] = "Bu Ekle İlgili Makbuz Oluşturulmuştur Önce Makbuzu Silmelisiniz.!";
                    }
                }


            }
            catch (Exception)
            {
                TempData["Hata"] = "Bir Hata Oluştu!";

            }

            return RedirectToAction("EklenenEkler", "AnaSayfa");
        }

        // Toplu ek/demirbaş silme: seçili EkID'leri soft-delete eder (Durum="S").
        // Makbuzu olan ekler atlanır. Etkilenen dairelerin borcu yeniden hesaplanır.
        [HttpPost]
        public ActionResult EkTopluSil(int[] ids)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            if (ids == null || ids.Length == 0)
            {
                TempData["Hata"] = "Silinecek kayıt seçmediniz.";
                return RedirectToAction("EklenenEkler", "AnaSayfa");
            }

            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    var ekler = db.Eks.Where(x => x.BinaID == BinaID && x.Durum == "A" && ids.Contains(x.EkID)).ToList();

                    var daireMap = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID)
                        .ToDictionary(x => x.DaireNo, x => x.DaireID);

                    var makbuzSet = new HashSet<string>(
                        db.MakbuzSatirs.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A")
                            .Select(x => x.AyAdi + "|" + x.YilAdi + "|" + x.DaireID).ToList());

                    int silinen = 0, atlanan = 0;
                    var etkilenenDaireNolar = new HashSet<int?>();

                    foreach (var e in ekler)
                    {
                        int? daireID = (e.DaireNo != null && daireMap.ContainsKey(e.DaireNo)) ? daireMap[e.DaireNo] : (int?)null;
                        string anahtar = e.EkAy + "|" + e.EkYil + "|" + daireID;

                        if (daireID == null || makbuzSet.Contains(anahtar))
                        {
                            atlanan++;
                            continue;
                        }

                        e.Durum = "S";
                        etkilenenDaireNolar.Add(e.DaireNo);
                        silinen++;
                    }

                    if (silinen > 0)
                    {
                        db.SaveChanges();

                        foreach (var dno in etkilenenDaireNolar)
                        {
                            var daire = db.Dairelers.FirstOrDefault(x => x.BinaID == BinaID && x.DaireNo == dno);
                            if (daire == null) continue;
                            var dairetoplam = db.Aidats.Where(x => x.BinaID == BinaID && x.DaireNo == dno && x.Durum == "A").Sum(x => (decimal?)x.AidatTutar) ?? 0;
                            var ektoplam = db.Eks.Where(x => x.BinaID == BinaID && x.DaireNo == dno && x.Durum == "A").Sum(x => (decimal?)x.EkTutar) ?? 0;
                            daire.Borc = dairetoplam + ektoplam;
                        }

                        db.Hareketlers.Add(new Hareketler()
                        {
                            BinaID = BinaID,
                            KullaniciID = KullaniciID,
                            OlayAciklama = silinen + " ek/demirbaş kaydı toplu olarak silinmiştir.",
                            Tarih = DateTime.Now,
                            Tur = "Silme",
                        });

                        db.SaveChanges();
                    }

                    transaction.Commit();

                    if (silinen > 0)
                        TempData["Basarili"] = silinen + " demirbaş kaydı silindi." + (atlanan > 0 ? " (" + atlanan + " kayıt makbuzu olduğu için atlandı.)" : "");
                    else
                        TempData["Hata"] = atlanan > 0 ? "Seçilen kayıtların tamamının makbuzu olduğu için hiçbiri silinmedi." : "Silinecek uygun kayıt bulunamadı.";
                }
                catch (Exception)
                {
                    transaction.Rollback();
                    TempData["Hata"] = "Bir Hata Oluştu! İşlemler geri alındı.";
                }
            }

            return RedirectToAction("EklenenEkler", "AnaSayfa");
        }

        public ActionResult BorcluDairelerPDF(string filtre = "all")
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            // Bina bilgilerini al
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string kullaniciAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["KullaniciAdi"]);
            string adSoyad = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["AdSoyad"]);
            string binaAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdi"]);
            string binaAdres = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdres"]);

            var daireler = db.Dairelers.Where(x => x.BinaID == BinaID && x.Borc > 0).OrderBy(x => x.DaireNo).ToList();
            var odenmemisAidatlar = db.Aidats.Where(x => x.BinaID == BinaID && x.Durum == "A").ToList();
            var aidatMap = odenmemisAidatlar.GroupBy(x => x.DaireNo).ToDictionary(g => g.Key, g => g.Count());

            var sonTanim = db.AidatTanims.Where(x => x.BinaID == BinaID).OrderByDescending(x => x.AidatYil).ThenByDescending(x => x.AidatAy).FirstOrDefault();
            decimal aylikAidatTutar = sonTanim?.Tutar ?? 0;

            var liste = daireler.Select(d =>
            {
                int aySayisi = aidatMap.ContainsKey(d.DaireNo) ? aidatMap[d.DaireNo] : 0;
                bool coklu = aySayisi > 1 || (aySayisi == 0 && aylikAidatTutar > 0 && (d.Borc ?? 0) >= (aylikAidatTutar * 1.5m));
                return new
                {
                    d.DaireNo,
                    d.AdSoyad,
                    d.DaireDurum,
                    d.Borc,
                    AySayisi = aySayisi,
                    Coklu = coklu
                };
            }).ToList();

            if (filtre == "coklu")
            {
                liste = liste.Where(x => x.Coklu).ToList();
            }
            else if (filtre == "tek")
            {
                liste = liste.Where(x => !x.Coklu).ToList();
            }

            var toplamAlacak = liste.Sum(x => x.Borc ?? 0);

            MemoryStream workStream = new MemoryStream();
            Document document = new Document(PageSize.A4, 50f, 50f, 20f, 10f);
            PdfWriter.GetInstance(document, workStream).CloseStream = false;
            document.Open();

            // Türkçe font
            string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
            BaseFont bfArialTurkish = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
            Font titleFont = new Font(bfArialTurkish, 18, Font.BOLD);
            Font subTitleFont = new Font(bfArialTurkish, 12, Font.NORMAL);
            Font tableFont = new Font(bfArialTurkish, 10, Font.NORMAL);
            Font baslik = new Font(bfArialTurkish, 11, Font.BOLD);

            // Logo ve bina adı
            string logoPath = Server.MapPath("~/Content/Admin/assets/img/binamakbuzlogo.png");
            iTextSharp.text.Image logo = iTextSharp.text.Image.GetInstance(logoPath);
            logo.ScaleAbsolute(100f, 100f);
            logo.Alignment = iTextSharp.text.Image.ALIGN_LEFT;

            PdfPTable headerTable = new PdfPTable(3);
            headerTable.WidthPercentage = 100;
            headerTable.SetWidths(new float[] { 30, 50, 20 });

            PdfPCell logoCell = new PdfPCell(logo);
            logoCell.Border = PdfPCell.NO_BORDER;
            headerTable.AddCell(logoCell);

            PdfPCell buildingInfoCell = new PdfPCell();
            buildingInfoCell.Border = PdfPCell.NO_BORDER;
            buildingInfoCell.AddElement(new Paragraph(binaAdi.ToUpper(), titleFont));
            buildingInfoCell.AddElement(new Paragraph("" + binaAdres, subTitleFont));
            headerTable.AddCell(buildingInfoCell);

            PdfPCell receiptInfoCell = new PdfPCell();
            receiptInfoCell.Border = PdfPCell.NO_BORDER;
            receiptInfoCell.AddElement(new Paragraph("Tarih: " + DateTime.Now.ToString("dd/MM/yyyy"), subTitleFont));
            receiptInfoCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            headerTable.AddCell(receiptInfoCell);

            document.Add(headerTable);

            // Başlık: Borçlular
            string baslikMetin = filtre == "coklu" ? "1 AYDAN FAZLA BORCU OLANLAR (KRİTİK)" : (filtre == "tek" ? "1 AY BORCU OLANLAR (CARİ)" : "BORÇLULAR LİSTESİ");
            Paragraph title = new Paragraph(baslikMetin, titleFont);
            title.Alignment = Element.ALIGN_CENTER;
            title.SpacingBefore = 10f;
            document.Add(title);

            // Borçlu daireler tablosu (5 kolon: Daire No, Ad Soyad, Durum, Geciken Ay, Borç)
            PdfPTable table = new PdfPTable(5);
            table.WidthPercentage = 100;
            table.SpacingBefore = 15f;
            table.SetWidths(new float[] { 12, 38, 15, 15, 20 });

            table.AddCell(new PdfPCell(new Phrase("DAİRE NO", baslik)));
            table.AddCell(new PdfPCell(new Phrase("AD SOYAD", baslik)));
            table.AddCell(new PdfPCell(new Phrase("DURUM", baslik)));
            table.AddCell(new PdfPCell(new Phrase("GECİKEN AY", baslik)));
            table.AddCell(new PdfPCell(new Phrase("BORÇ", baslik)));

            foreach (var daire in liste)
            {
                table.AddCell(new PdfPCell(new Phrase(daire.DaireNo.ToString(), tableFont)));
                table.AddCell(new PdfPCell(new Phrase(daire.AdSoyad, tableFont)));
                table.AddCell(new PdfPCell(new Phrase(daire.DaireDurum, tableFont)));
                string ayStr = daire.AySayisi > 0 ? (daire.AySayisi + " Ay") : "-";
                table.AddCell(new PdfPCell(new Phrase(ayStr, tableFont)));
                table.AddCell(new PdfPCell(new Phrase(daire.Borc.HasValue ? daire.Borc.Value.ToString("C2") : "0,00 TL", tableFont)));
            }

            // Toplam alacak kısmı
            PdfPCell totalTitleCell = new PdfPCell(new Phrase("TOPLAM ALACAK:", baslik));
            totalTitleCell.Colspan = 4;
            totalTitleCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            totalTitleCell.Border = PdfPCell.NO_BORDER;
            table.AddCell(totalTitleCell);

            PdfPCell totalAmountCell = new PdfPCell(new Phrase(toplamAlacak.ToString("C2"), baslik));
            totalAmountCell.Border = PdfPCell.NO_BORDER;
            table.AddCell(totalAmountCell);

            document.Add(table);

            document.Close();

            byte[] byteInfo = workStream.ToArray();
            workStream.Write(byteInfo, 0, byteInfo.Length);
            workStream.Position = 0;

            Response.AppendHeader("Content-Disposition", "inline; filename=BorcluDaireler.pdf");
            return File(workStream, "application/pdf");
        }

        public ActionResult BorcluDairelerExcel(string filtre = "all")
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            // Bina bilgilerini al
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(userCookie.Values["BinaAdi"]);

            var daireler = db.Dairelers
                .Where(x => x.BinaID == BinaID && x.Borc > 0)
                .OrderBy(x => x.DaireNo)
                .ToList();

            var odenmemisAidatlar = db.Aidats.Where(x => x.BinaID == BinaID && x.Durum == "A").ToList();
            var aidatMap = odenmemisAidatlar.GroupBy(x => x.DaireNo).ToDictionary(g => g.Key, g => g.ToList());

            var sonTanim = db.AidatTanims.Where(x => x.BinaID == BinaID).OrderByDescending(x => x.AidatYil).ThenByDescending(x => x.AidatAy).FirstOrDefault();
            decimal aylikAidatTutar = sonTanim?.Tutar ?? 0;

            var liste = daireler.Select(d =>
            {
                var aList = aidatMap.ContainsKey(d.DaireNo) ? aidatMap[d.DaireNo] : new List<Aidat>();
                int aySayisi = aList.Count;
                bool coklu = aySayisi > 1 || (aySayisi == 0 && aylikAidatTutar > 0 && (d.Borc ?? 0) >= (aylikAidatTutar * 1.5m));
                return new
                {
                    d.DaireNo,
                    d.AdSoyad,
                    d.DaireDurum,
                    d.Borc,
                    AySayisi = aySayisi,
                    Aylar = string.Join(", ", aList.Select(a => a.AidatAy + " " + a.AidatYil)),
                    Coklu = coklu
                };
            }).ToList();

            if (filtre == "coklu")
            {
                liste = liste.Where(x => x.Coklu).ToList();
            }
            else if (filtre == "tek")
            {
                liste = liste.Where(x => !x.Coklu).ToList();
            }

            var toplamAlacak = liste.Sum(x => x.Borc ?? 0);

            using (var workbook = new XLWorkbook())
            {
                string sayfaAdi = filtre == "coklu" ? "1 Aydan Fazla Borçlular" : (filtre == "tek" ? "1 Ay Borçlular" : "Borçlu Daireler");
                var worksheet = workbook.Worksheets.Add(sayfaAdi);

                // Başlık
                string baslikYazi = filtre == "coklu" ? "1 AYDAN FAZLA BORCU OLAN DAİRELER" : (filtre == "tek" ? "1 AY BORCU OLAN DAİRELER" : "BORÇLU DAİRELER");
                worksheet.Cell(1, 1).Value = $"{binaAdi.ToUpper()} - {baslikYazi} " + DateTime.Now.ToString("dd/MM/yyyy");
                worksheet.Range(1, 1, 1, 6).Merge().Style.Font.Bold = true;
                worksheet.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // Sütun başlıkları
                worksheet.Cell(3, 1).Value = "DAİRE NO";
                worksheet.Cell(3, 2).Value = "AD SOYAD";
                worksheet.Cell(3, 3).Value = "DURUM";
                worksheet.Cell(3, 4).Value = "GECİKEN AY";
                worksheet.Cell(3, 5).Value = "BORÇLU DÖNEMLER";
                worksheet.Cell(3, 6).Value = "BORÇ";

                worksheet.Range(3, 1, 3, 6).Style.Font.Bold = true;
                worksheet.Range(3, 1, 3, 6).Style.Fill.BackgroundColor = XLColor.LightGray;

                var row = 4;
                foreach (var daire in liste)
                {
                    worksheet.Cell(row, 1).Value = daire.DaireNo;
                    worksheet.Cell(row, 2).Value = daire.AdSoyad;
                    worksheet.Cell(row, 3).Value = daire.DaireDurum;
                    worksheet.Cell(row, 4).Value = daire.AySayisi > 0 ? (daire.AySayisi + " Ay") : "-";
                    worksheet.Cell(row, 5).Value = daire.Aylar;
                    worksheet.Cell(row, 6).Value = daire.Borc.HasValue ? daire.Borc.Value.ToString("C2") : "0,00 TL";
                    row++;
                }

                // Toplam alacak
                worksheet.Cell(row, 5).Value = "TOPLAM ALACAK:";
                worksheet.Cell(row, 5).Style.Font.Bold = true;
                worksheet.Cell(row, 6).Value = toplamAlacak.ToString("C2");
                worksheet.Cell(row, 6).Style.Font.Bold = true;

                // Sütun genişliklerini içeriğe göre ayarla
                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    byte[] content = stream.ToArray();
                    return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "BorcluDaireler.xlsx");
                }
            }
        }


        public ActionResult BorcluDaireler(string filtre = "all")
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "BorcluDaireler";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            var tumListe = BinaCacheHelper.GetOrCompute(db, BinaID, "BorcluDaireler_" + BinaID, () =>
            {
                var daireler = db.Dairelers.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Borc > 0)
                    .OrderBy(x => x.DaireNo)
                    .ToList();

                var odenmemisAidatlar = db.Aidats.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "A")
                    .OrderBy(x => x.AidatYil)
                    .ThenBy(x => x.AidatID)
                    .ToList();

                var odenmemisEkler = db.Eks.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "A")
                    .OrderBy(x => x.EkYil)
                    .ThenBy(x => x.EkID)
                    .ToList();

                var aidatMap = odenmemisAidatlar.GroupBy(x => x.DaireNo).ToDictionary(g => g.Key, g => g.ToList());
                var ekMap = odenmemisEkler.GroupBy(x => x.DaireNo).ToDictionary(g => g.Key, g => g.ToList());

                var sonTanim = db.AidatTanims.AsNoTracking()
                    .Where(x => x.BinaID == BinaID)
                    .OrderByDescending(x => x.AidatYil)
                    .ThenByDescending(x => x.AidatAy)
                    .FirstOrDefault();
                decimal aylikAidatTutar = sonTanim?.Tutar ?? 0;

                var daireIDler = daireler.Select(d => d.DaireID).ToList();
                var makbuzTarihleri = db.Makbuzs.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.DaireID != null && x.MakbuzTarihi != null && daireIDler.Contains(x.DaireID.Value))
                    .Select(x => new { x.MakbuzID, DaireID = x.DaireID.Value, Tarih = x.MakbuzTarihi.Value })
                    .ToList();

                var makbuzTarihMap = makbuzTarihleri.ToDictionary(x => x.MakbuzID, x => x.Tarih);

                var makbuzSatirlari = db.MakbuzSatirs.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.EkMiAidatMi == "A" && x.DaireID != null && x.MakbuzID != null && x.YilAdi != null && daireIDler.Contains(x.DaireID.Value))
                    .Select(x => new { DaireID = x.DaireID.Value, MakbuzID = x.MakbuzID.Value, x.AyAdi, Yil = x.YilAdi.Value })
                    .ToList();

                var donemOdemeMap = new Dictionary<int, List<Tuple<int, int, int>>>();
                foreach (var ms in makbuzSatirlari)
                {
                    DateTime mTarih;
                    if (!makbuzTarihMap.TryGetValue(ms.MakbuzID, out mTarih)) continue;
                    int ayNo = AyKoduBul(ms.AyAdi);
                    if (ayNo == 0 || ms.Yil < 2000 || ms.Yil > 2100) continue;

                    int gunFarki = (mTarih.Date - new DateTime(ms.Yil, ayNo, 1)).Days + 1;
                    if (gunFarki < 1 || gunFarki > 90) continue;

                    List<Tuple<int, int, int>> list;
                    if (!donemOdemeMap.TryGetValue(ms.DaireID, out list))
                    {
                        list = new List<Tuple<int, int, int>>();
                        donemOdemeMap[ms.DaireID] = list;
                    }
                    list.Add(Tuple.Create(ms.Yil, ayNo, gunFarki));
                }

                var fallbackMakbuzMap = makbuzTarihleri
                    .GroupBy(x => x.DaireID)
                    .ToDictionary(g => g.Key, g => g.OrderBy(m => m.Tarih).Select(m => m.Tarih.Day).ToList());

                var liste = new List<BorcluDaireListe>();
                foreach (var d in daireler)
                {
                    var aList = aidatMap.ContainsKey(d.DaireNo) ? aidatMap[d.DaireNo] : new List<Aidat>();
                    var eList = ekMap.ContainsKey(d.DaireNo) ? ekMap[d.DaireNo] : new List<Ek>();

                    int aySayisi = aList.Count;
                    int ekSayisi = eList.Count;
                    bool coklu = aySayisi > 1 || (aySayisi == 0 && aylikAidatTutar > 0 && (d.Borc ?? 0) >= (aylikAidatTutar * 1.5m));

                    int? ortGun = null;
                    bool sonOdemelerGecikiyor = false;

                    List<Tuple<int, int, int>> donemOdemeleri;
                    if (donemOdemeMap.TryGetValue(d.DaireID, out donemOdemeleri) && donemOdemeleri.Count > 0)
                    {
                        var son12 = donemOdemeleri
                            .GroupBy(x => new { Yil = x.Item1, Ay = x.Item2 })
                            .Select(g => new { g.Key.Yil, g.Key.Ay, Gun = g.Max(x => x.Item3) })
                            .OrderBy(x => x.Yil).ThenBy(x => x.Ay)
                            .ToList();

                        if (son12.Count > 12)
                        {
                            son12 = son12.Skip(son12.Count - 12).ToList();
                        }

                        var siraliGunler = son12.Select(x => x.Gun).OrderBy(x => x).ToList();
                        int sayi = siraliGunler.Count;
                        double medyan = (sayi % 2 == 1)
                            ? siraliGunler[sayi / 2]
                            : (siraliGunler[(sayi / 2) - 1] + siraliGunler[sayi / 2]) / 2.0;
                        ortGun = (int)Math.Round(medyan);

                        if (son12.Count >= 4)
                        {
                            double son3Ort = son12.Skip(son12.Count - 3).Average(x => x.Gun);
                            if (son3Ort > 30 && son3Ort >= medyan + 2.5)
                            {
                                sonOdemelerGecikiyor = true;
                            }
                        }
                    }
                    else if (fallbackMakbuzMap.ContainsKey(d.DaireID) && fallbackMakbuzMap[d.DaireID].Count > 0)
                    {
                        var gunler = fallbackMakbuzMap[d.DaireID];
                        if (gunler.Count > 12) gunler = gunler.Skip(gunler.Count - 12).ToList();
                        var sirali = gunler.OrderBy(x => x).ToList();
                        int sayi = sirali.Count;
                        double medyan = (sayi % 2 == 1)
                            ? sirali[sayi / 2]
                            : (sirali[(sayi / 2) - 1] + sirali[sayi / 2]) / 2.0;
                        ortGun = (int)Math.Round(medyan);
                    }

                    DateTime? enEskiBorcDonem = null;
                    foreach (var a in aList)
                    {
                        int ayNo = AyKoduBul(a.AidatAy);
                        if (ayNo > 0 && a.AidatYil.HasValue)
                        {
                            var dt = new DateTime(a.AidatYil.Value, ayNo, 1);
                            if (!enEskiBorcDonem.HasValue || dt < enEskiBorcDonem.Value)
                            {
                                enEskiBorcDonem = dt;
                            }
                        }
                    }

                    liste.Add(new BorcluDaireListe
                    {
                        DaireID = d.DaireID,
                        DaireNo = d.DaireNo,
                        AdSoyad = d.AdSoyad,
                        Telefon = d.Telefon,
                        TC = d.TC,
                        DaireDurum = d.DaireDurum,
                        Borc = d.Borc ?? 0,
                        GecikenAySayisi = aySayisi,
                        GecikenEkSayisi = ekSayisi,
                        BorcluAylar = aList.Select(a => a.AidatAy + " " + a.AidatYil).ToList(),
                        BorcluEkler = eList.Select(e => e.EkAy + " " + e.EkYil + " (Demirbaş)").ToList(),
                        CokluBorcluMu = coklu,
                        OrtalamaOdemeGunu = ortGun,
                        SonOdemelerGecikiyorMu = sonOdemelerGecikiyor,
                        EnEskiBorcluDonemBaslangic = enEskiBorcDonem
                    });
                }
                return liste;
            });

            DateTime bugun = DateTime.Today;
            foreach (var item in tumListe)
            {
                if (item.OrtalamaOdemeGunu.HasValue)
                {
                    DateTime referansDonem = item.EnEskiBorcluDonemBaslangic ?? new DateTime(bugun.Year, bugun.Month, 1);
                    DateTime beklenenTarih = referansDonem.AddDays(item.OrtalamaOdemeGunu.Value - 1);
                    if (bugun > beklenenTarih)
                    {
                        item.OdemeUnutulmusOlabilir = true;
                        item.GecikenGunSayisi = (bugun - beklenenTarih).Days;
                    }
                    else
                    {
                        item.OdemeUnutulmusOlabilir = false;
                        item.GecikenGunSayisi = 0;
                    }
                }
                else
                {
                    item.OdemeUnutulmusOlabilir = false;
                    item.GecikenGunSayisi = 0;
                }
            }

            ViewBag.ToplamBorcluSayisi = tumListe.Count;
            ViewBag.CokluBorcluSayisi = tumListe.Count(x => x.CokluBorcluMu);
            ViewBag.TekBorcluSayisi = tumListe.Count(x => !x.CokluBorcluMu);
            ViewBag.ToplamBorc = tumListe.Sum(x => x.Borc);
            ViewBag.CokluToplamBorc = tumListe.Where(x => x.CokluBorcluMu).Sum(x => x.Borc);
            ViewBag.TekToplamBorc = tumListe.Where(x => !x.CokluBorcluMu).Sum(x => x.Borc);
            ViewBag.Filtre = filtre ?? "all";

            var gosterilenListe = tumListe;
            if (filtre == "coklu")
            {
                gosterilenListe = tumListe.Where(x => x.CokluBorcluMu).ToList();
            }
            else if (filtre == "tek")
            {
                gosterilenListe = tumListe.Where(x => !x.CokluBorcluMu).ToList();
            }

            gosterilenListe = gosterilenListe
                .OrderByDescending(x => x.OdemeUnutulmusOlabilir)
                .ThenBy(x => x.DaireNo)
                .ToList();

            ViewBag.BorcluDaireler = gosterilenListe;
            return View();
        }

        public ActionResult GecikmeZammı(int[] AidatIDler, string tutar, string tip = null)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            string redirectTip = string.Equals(tip, "dukkan", StringComparison.OrdinalIgnoreCase) ? "dukkan" : null;

            decimal tl = TutarParse(tutar);
            if (tl <= 0)
            {
                TempData["Hata"] = "Geçerli bir gecikme zammı tutarı giriniz.";
                return RedirectToAction("TopluGecmisBorclandir", "AnaSayfa", new { tip = redirectTip, tab = "gecikme" });
            }

            if (AidatIDler == null || AidatIDler.Length == 0)
            {
                TempData["Hata"] = "Gecikme zammı uygulanacak en az bir ödenmemiş aidat seçmelisiniz.";
                return RedirectToAction("TopluGecmisBorclandir", "AnaSayfa", new { tip = redirectTip, tab = "gecikme" });
            }

            var seciliSet = AidatIDler.Distinct().ToList();
            var oa = db.Aidats
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && seciliSet.Contains(x.AidatID))
                .ToList();

            if (oa.Count == 0)
            {
                TempData["Hata"] = "Seçilen ödenmemiş aidat kaydı bulunamadı.";
                return RedirectToAction("TopluGecmisBorclandir", "AnaSayfa", new { tip = redirectTip, tab = "gecikme" });
            }

            var etkilenenDaireNolar = new HashSet<int>();
            foreach (var item in oa)
            {
                item.AidatTutar = (item.AidatTutar ?? 0m) + tl;
                item.ZamEklendiMi = "E";
                if (item.DaireNo.HasValue)
                {
                    etkilenenDaireNolar.Add(item.DaireNo.Value);
                }
            }
            db.SaveChanges();

            if (etkilenenDaireNolar.Count > 0)
            {
                var daireIDs = db.Dairelers.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.DaireNo.HasValue && etkilenenDaireNolar.Contains(x.DaireNo.Value))
                    .Select(x => x.DaireID)
                    .ToList();
                foreach (var daireID in daireIDs)
                {
                    borcduzenle(daireID);
                }
            }

            Hareketler hareketler = new Hareketler()
            {
                BinaID = BinaID,
                KullaniciID = KullaniciID,
                OlayAciklama = oa.Count + " adet ödenmemiş aidata " + tl + " tutarında gecikme zammı eklendi",
                Tarih = DateTime.Now,
                Tur = "Ekleme",
            };
            db.Hareketlers.Add(hareketler);
            db.SaveChanges();

            TempData["Basarili"] = oa.Count + " adet ödenmemiş aidat borcuna " + tl + " ₺ gecikme zammı eklendi.";
            return RedirectToAction("TopluGecmisBorclandir", "AnaSayfa", new { tip = redirectTip, tab = "gecikme" });
        }


    }
}
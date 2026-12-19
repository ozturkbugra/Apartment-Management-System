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
        private static string RastgelePinUret()
        {
            using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider())
            {
                byte[] bytes = new byte[4];
                rng.GetBytes(bytes);
                int val = Math.Abs(BitConverter.ToInt32(bytes, 0)) % 9000 + 1000;
                return val.ToString();
            }
        }

        public ActionResult PinYenile(int id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int binaId = Convert.ToInt32(userCookie.Values["BinaID"]);

            var daire = db.Dairelers.FirstOrDefault(x => x.DaireID == id && x.BinaID == binaId);
            if (daire != null)
            {
                daire.GirisKodu = RastgelePinUret();
                db.SaveChanges();
                TempData["Basarili"] = daire.DaireNo + " numaralı dairenin giriş PIN kodu yenilendi: " + daire.GirisKodu;
            }
            return RedirectToAction("Sakinler", "AnaSayfa");
        }

        public ActionResult Sakinler(string tip = "daire")
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            Sabit();
            bool dukkanMi = string.Equals(tip, "dukkan", StringComparison.OrdinalIgnoreCase);
            Session["Aktif"] = dukkanMi ? "DukkanSakinleri" : "Sakinler";

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var a = db.Binalars.Where(x => x.BinaID == BinaID).FirstOrDefault();

            int eklenen = db.Dairelers.Count(x => x.BinaID == BinaID && x.DukkanMi == dukkanMi);
            int kota = dukkanMi ? (a?.DukkanSayisi ?? 0) : (a?.DaireSayisi ?? 0);

            ViewBag.Durum = eklenen < kota;
            ViewBag.Tip = dukkanMi ? "dukkan" : "daire";
            ViewBag.KotaBilgi = eklenen + " / " + kota;
            ViewBag.Daireler = db.Dairelers
                .Where(x => x.BinaID == BinaID && x.DukkanMi == dukkanMi)
                .OrderBy(x => x.DaireNo)
                .ToList();

            return View();
        }

        [HttpPost]
        public ActionResult SakinEkle(Daireler daireler)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            try
            {
                var a = db.Binalars.Where(x => x.BinaID == BinaID).FirstOrDefault();
                int daireno = 0;

                if (daireler.DukkanMi)
                {
                    int eklenenDukkanSayisi = db.Dairelers.Count(x => x.BinaID == BinaID && x.DukkanMi);
                    int dukkanKotasi = a?.DukkanSayisi ?? 0;
                    if (eklenenDukkanSayisi >= dukkanKotasi)
                    {
                        TempData["Hata"] = "Fazla Dükkan Eklemeye Çalıştınız. (Tanımlı dükkan sayısı: " + dukkanKotasi + ")";
                        return RedirectToAction("Sakinler", "AnaSayfa", new { tip = "dukkan" });
                    }

                    int maxDukkanNo = db.Dairelers
                        .Where(x => x.BinaID == BinaID && x.DukkanMi)
                        .Select(x => x.DaireNo)
                        .DefaultIfEmpty(1000)
                        .Max() ?? 1000;
                    daireno = Math.Max(1001, maxDukkanNo + 1);
                }
                else
                {
                    var eklenensakinsayisi = db.Dairelers.Where(x => x.BinaID == BinaID && !x.DukkanMi).Count();
                    var olmasiGereken = a?.DaireSayisi ?? 0;
                    if (eklenensakinsayisi >= olmasiGereken)
                    {
                        TempData["Hata"] = "Fazla Daire Sakini Eklemeye Çalıştınız.";
                        return RedirectToAction("Sakinler", "AnaSayfa", new { tip = "daire" });
                    }
                    daireno = eklenensakinsayisi + 1;
                }

                daireler.DaireNo = daireno;
                daireler.BinaID = BinaID;
                daireler.Borc = 0;
                daireler.Telefon = TelefonHelper.Normalize10Hane(daireler.Telefon) ?? daireler.Telefon;
                daireler.GirisKodu = RastgelePinUret();
                db.Dairelers.Add(daireler);
                db.SaveChanges();

                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = daireno + (daireler.DukkanMi ? " numaralı dükkan eklendi" : " numaralı daire eklendi"),
                    Tarih = DateTime.Now,
                    Tur = "Ekleme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();
                TempData["Basarili"] = daireler.DukkanMi ? "Dükkan Başarıyla Eklendi (No: " + daireno + ")." : "Sakin Başarıyla Eklendi.";
            }
            catch (Exception)
            {
                TempData["Hata"] = "Bir Hata Oluştu !";
            }

            return RedirectToAction("Sakinler", "AnaSayfa", new { tip = daireler.DukkanMi ? "dukkan" : "daire" });
        }


        [HttpPost]
        public ActionResult SakinEkleExcel(HttpPostedFileBase file)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            var sorgu = db.Dairelers.Where(x => x.BinaID == BinaID).FirstOrDefault();

            if (sorgu != null)
            {
                TempData["Hata"] = "Bu binaya ait daire kaydı yapılmıştır. Bu yüzden toplu halde daire ekleyemezsiniz. Tek tek daireleri tanımlamanız gerekmektedir.";
                return RedirectToAction("Sakinler", "AnaSayfa");

            }

            try
            {
                if (file != null && file.ContentLength > 0)
                {
                    using (var package = new ExcelPackage(file.InputStream))
                    {
                        var worksheet = package.Workbook.Worksheets.First();
                        int rowCount = worksheet.Dimension.Rows;

                        var eklenensakinsayisi = db.Dairelers.Count(x => x.BinaID == BinaID);
                        var bina = db.Binalars.FirstOrDefault(x => x.BinaID == BinaID);
                        int olmasıgerekensakinsayisi = bina?.DaireSayisi ?? 0;

                        if (eklenensakinsayisi + (rowCount - 1) > olmasıgerekensakinsayisi)
                        {
                            TempData["Hata"] = "Fazla daire sakini eklemeye çalıştınız.";
                            return RedirectToAction("Sakinler", "AnaSayfa");
                        }

                        List<Daireler> daireListesi = new List<Daireler>();


                        int dairesayisi = 1;

                        for (int row = 2; row <= rowCount; row++) // 1. satır başlık olduğu için 2'den başlıyoruz
                        {

                            eklenensakinsayisi++; // Her yeni eklemede artır

                            var daire = new Daireler
                            {
                                DaireNo = dairesayisi, // Excel'den DaireNo al
                                AdSoyad = worksheet.Cells[row, 1].Value?.ToString() ?? "", // Excel'den AdSoyad al
                                BinaID = BinaID,
                                Telefon = worksheet.Cells[row, 2].Value?.ToString() ?? "", // Sabit değer
                                TC = worksheet.Cells[row, 3].Value?.ToString() ?? "", // Sabit değer
                                DaireDurum = worksheet.Cells[row, 4].Value?.ToString() ?? "", // Sabit değer
                                Borc = 0, // Sabit değer
                                YonetimdeMi = "H", // Sabit değer
                                GirisKodu = RastgelePinUret()
                            };

                            daireListesi.Add(daire);
                            dairesayisi++;

                        }

                        db.Dairelers.AddRange(daireListesi);
                        db.SaveChanges();

                        // Hareketler Tablosuna Kayıt
                        Hareketler hareketler = new Hareketler()
                        {
                            BinaID = BinaID,
                            KullaniciID = KullaniciID,
                            OlayAciklama = $"{daireListesi.Count} adet daire sakini eklendi",
                            Tarih = DateTime.Now,
                            Tur = "Toplu Ekleme",
                        };
                        db.Hareketlers.Add(hareketler);
                        db.SaveChanges();

                        TempData["Basarili"] = "Toplu sakin ekleme başarılı.";
                    }
                }
            }
            catch (Exception ex)
            {
                string errmsg = ex.Message;
                TempData["Hata"] = errmsg;
            }

            return RedirectToAction("Sakinler", "AnaSayfa");
        }


        public ActionResult SakinDuzenle(int id)
        {
            Sabit();
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            var a = db.Dairelers.Where(x => x.DaireID == id && x.BinaID == BinaID).FirstOrDefault();
            if (a == null)
            {
                return RedirectToAction("Sakinler", "AnaSayfa");
            }
            else
            {
                ViewBag.s = a;
                ViewBag.EkSakinler = db.DigerDaireSakinleris.Where(x => x.DaireID == id).ToList();
                ViewBag.SakinGecmisi = db.DaireSakinGecmisis
                    .Where(x => x.DaireID == id)
                    .OrderByDescending(x => x.BaslangicTarihi)
                    .ThenByDescending(x => x.ID)
                    .ToList();
                return View();
            }
        }


        [HttpPost]
        public ActionResult EkSakinEkle(int DaireID, string AdSoyad, string Telefon, string DaireDurum, string TC)
        {
            try
            {
                // Senin belirttiğin kolon yapısına birebir uygun nesne oluşturuluyor
                var yeniSakin = new DigerDaireSakinleri()
                {
                    DaireID = DaireID,
                    AdSoyad = AdSoyad,
                    Telefon = Telefon,
                    DaireDurum = DaireDurum, // "Ev Sahibi", "Eş", "Çocuk" vb. formdan ne seçilirse
                    TC = TC
                };

                db.DigerDaireSakinleris.Add(yeniSakin);
                db.SaveChanges();
                //TempData["Basarili"] = "Ek sakin/bilgi başarıyla eklendi.";
            }
            catch (Exception)
            {
                TempData["Hata"] = "Kişi eklenirken bir hata oluştu !";
            }

            return RedirectToAction("SakinDuzenle", "AnaSayfa", new { id = DaireID });
        }

        public ActionResult EkSakinSil(int id, int daireId)
        {
            var kisi = db.DigerDaireSakinleris.FirstOrDefault(x => x.ID == id && x.DaireID == daireId);
            if (kisi != null)
            {
                db.DigerDaireSakinleris.Remove(kisi);
                db.SaveChanges();
                TempData["Basarili"] = "Kişi kaydı silindi.";
            }
            return RedirectToAction("SakinDuzenle", "AnaSayfa", new { id = daireId });
        }

        [HttpPost]
        public ActionResult SakinDuzenle(Daireler daireler, int DaireID, bool YeniSakinMi = false, DateTime? TasinmaTarihi = null)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            var a = db.Dairelers.Where(x => x.DaireID == DaireID && x.BinaID == BinaID).FirstOrDefault();
            if (a == null)
            {
                TempData["Hata"] = "Bir Hata Oluştu";
                return RedirectToAction("Sakinler", "AnaSayfa");
            }
            else
            {
                int yil = DateTime.Now.Year;
                string ay = DateTime.Now.ToString("MMMM");
                var aidattutar = db.Aidats.FirstOrDefault(x => x.AidatYil == yil && x.AidatAy == ay && x.BinaID == BinaID);
                if (aidattutar != null)
                {
                    if (a.YonetimdeMi == "E" && daireler.YonetimdeMi == "H")
                    {
                        // ARAYA GİREN KONTROL: Bu adamın zaten o ay borcu var mı?
                        bool zatenBorcluMu = db.Aidats.Any(x => x.DaireNo == a.DaireNo && x.AidatYil == yil && x.AidatAy == ay && x.BinaID == BinaID && x.Durum == "A");

                        // Eğer borcu yoksa ekle (Varsa elleme, mükerrer olmasın)
                        if (!zatenBorcluMu)
                        {
                            Aidat aidat = new Aidat()
                            {
                                AidatAy = ay,
                                AidatYil = yil,
                                AidatTutar = aidattutar.AidatTutar,
                                DaireNo = a.DaireNo,
                                BinaID = BinaID,
                                ZamEklendiMi = "H",
                                Durum = "A"
                            };
                            db.Aidats.Add(aidat);
                            a.Borc += aidattutar.AidatTutar;
                            db.SaveChanges();
                        }
                    }

                    if (a.YonetimdeMi == "H" && daireler.YonetimdeMi == "E")
                    {
                        var aidatsorgu = db.Aidats.FirstOrDefault(x => x.DaireNo == a.DaireNo && x.AidatYil == yil && x.AidatAy == ay && x.BinaID == BinaID && x.Durum == "A");
                        if (aidatsorgu != null)
                        {
                            db.Aidats.Remove(aidatsorgu);
                            a.Borc -= aidattutar.AidatTutar;
                            db.SaveChanges();
                        }
                    }
                }

                string normTel = ApartmanAidatTakip.Helpers.TelefonHelper.Normalize10Hane(daireler.Telefon) ?? daireler.Telefon;

                if (YeniSakinMi)
                {
                    DateTime baslangic = (TasinmaTarihi ?? DateTime.Now).Date;
                    var mevcutAktifler = db.DaireSakinGecmisis
                        .Where(x => x.DaireID == a.DaireID && x.Durum == "A")
                        .ToList();

                    if (mevcutAktifler.Count == 0 && !string.IsNullOrWhiteSpace(a.AdSoyad))
                    {
                        db.DaireSakinGecmisis.Add(new DaireSakinGecmisi
                        {
                            DaireID = a.DaireID,
                            AdSoyad = a.AdSoyad,
                            Telefon = a.Telefon,
                            BaslangicTarihi = baslangic.AddDays(-1),
                            BitisTarihi = baslangic,
                            Durum = "P"
                        });
                    }
                    else
                    {
                        foreach (var eski in mevcutAktifler)
                        {
                            eski.BitisTarihi = baslangic;
                            eski.Durum = "P";
                        }
                    }

                    db.DaireSakinGecmisis.Add(new DaireSakinGecmisi
                    {
                        DaireID = a.DaireID,
                        AdSoyad = daireler.AdSoyad,
                        Telefon = normTel,
                        BaslangicTarihi = baslangic,
                        BitisTarihi = null,
                        Durum = "A"
                    });

                    a.GirisKodu = RastgelePinUret();
                }

                a.Aciklama = daireler.Aciklama;
                a.AdSoyad = daireler.AdSoyad;
                a.DaireDurum = daireler.DaireDurum;
                a.TC = daireler.TC;
                a.Telefon = normTel;
                a.YonetimdeMi = daireler.YonetimdeMi;
                db.SaveChanges();
                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = a.DaireNo + " numaralı daire'nin bilgileri güncellendi",
                    Tarih = DateTime.Now,
                    Tur = "Güncelleme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();
                TempData["Basarili"] = "Sakin Başarıyla Güncellendi.";
                return RedirectToAction("Sakinler", "AnaSayfa");
            }
        }

        public ActionResult AcilisBakiye()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var bakiyeler = db.AcilisBakiyes.AsNoTracking().Where(x => x.BinaID == BinaID).ToList();
            var a = bakiyeler.Count;

            Session["Aktif"] = "AcilisBakiye";
            Sabit();
            if (a > 1)
            {
                ViewBag.Durum = false;
            }

            if (a == 0)
            {
                ViewBag.Durum = true;
            }

            ViewBag.Bakiye = bakiyeler;

            return View();
        }

        [HttpPost]
        public ActionResult AcilisBakiyeEkle(AcilisBakiye acilisBakiye)
        {

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var a = db.AcilisBakiyes.Where(x => x.BinaID == BinaID).FirstOrDefault();

            if (a == null)
            {
                decimal ektutar = Convert.ToDecimal(acilisBakiye.EkTutar);
                decimal aidattutar = Convert.ToDecimal(acilisBakiye.AidatTutar);
                decimal toplam = ektutar + aidattutar;

                acilisBakiye.ToplamTutar = toplam;
                acilisBakiye.BinaID = BinaID;

                db.AcilisBakiyes.Add(acilisBakiye);
                db.SaveChanges();

                TempData["Basarili"] = "Açılış Bakiyesi Başarıyla Eklendi";
            }
            else
            {
                TempData["Hata"] = "Bir Hata Oluştu";
            }



            return RedirectToAction("AcilisBakiye", "AnaSayfa");
        }


        public ActionResult DaireSorgu(int? DaireNo)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            Session["Aktif"] = "DaireSorgu";
            Sabit();

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            if (DaireNo == null)
            {
                ViewBag.DaireNo = null;
            }

            if (DaireNo != null)
            {
                var varmi = db.Dairelers.Where(x => x.DaireNo == DaireNo && x.BinaID == BinaID).FirstOrDefault();

                if (varmi == null)
                {
                    TempData["Hata"] = "Daire Bulunamadı";
                    return View();
                }

                ViewBag.b = varmi;

                // AİDATLAR: Hem Ödenen (P) Hem Ödenmeyen (A) gelsin, ID'ye göre tersten sıralansın
                ViewBag.Aidat = db.Aidats.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.DaireNo == DaireNo && (x.Durum == "A" || x.Durum == "P"))
                    .OrderByDescending(x => x.AidatID)
                    .ToList();

                // DEMİRBAŞLAR: Hem Ödenen (P) Hem Ödenmeyen (A) gelsin, ID'ye göre tersten sıralansın
                ViewBag.Ek = db.Eks.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.DaireNo == DaireNo && (x.Durum == "A" || x.Durum == "P"))
                    .OrderByDescending(x => x.EkID)
                    .ToList();

                ViewBag.DaireNo = DaireNo;
            }

            return View();
        }


        public ActionResult DaireOdemeDurumu(int? DaireNo)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            Session["Aktif"] = "DaireOdemeDurumu";
            Sabit();

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            ViewBag.DaireNo = null;

            if (DaireNo != null)
            {
                var daire = db.Dairelers.AsNoTracking()
                    .FirstOrDefault(x => x.DaireNo == DaireNo && x.BinaID == BinaID);

                if (daire == null)
                {
                    TempData["Hata"] = "Daire Bulunamadı";
                    return View();
                }

                ViewBag.b = daire;
                ViewBag.DaireNo = DaireNo;

                // Aidat dönemleri (ödenen P / ödenmeyen A) - aylık durum ızgarası için
                var aidatlar = db.Aidats.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.DaireNo == DaireNo && (x.Durum == "A" || x.Durum == "P"))
                    .Select(x => new { x.AidatYil, x.AidatAy, x.Durum, x.AidatTutar })
                    .ToList();

                // Demirbaş dönemleri
                var ekler = db.Eks.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.DaireNo == DaireNo && (x.Durum == "A" || x.Durum == "P"))
                    .Select(x => new { x.EkYil, x.EkAy, x.Durum, x.EkTutar })
                    .ToList();

                // Fiili ödeme günleri (makbuz tarihleri) - takvimde işaretlenecek
                var makbuzlar = db.Makbuzs.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.DaireID == daire.DaireID && x.Durum == "A" && x.MakbuzTarihi != null)
                    .Select(x => new { x.MakbuzTarihi, x.MabuzTutar, x.MakbuzNo })
                    .ToList();

                var odemeGunleri = makbuzlar
                    .Where(x => x.MakbuzTarihi.HasValue)
                    .Select(x => new
                    {
                        yil = x.MakbuzTarihi.Value.Year,
                        ay = x.MakbuzTarihi.Value.Month,
                        gun = x.MakbuzTarihi.Value.Day,
                        tutar = x.MabuzTutar ?? 0,
                        no = x.MakbuzNo
                    })
                    .OrderBy(x => x.yil).ThenBy(x => x.ay).ThenBy(x => x.gun)
                    .ToList();

                ViewBag.AidatJson = Newtonsoft.Json.JsonConvert.SerializeObject(aidatlar);
                ViewBag.EkJson = Newtonsoft.Json.JsonConvert.SerializeObject(ekler);
                ViewBag.OdemeJson = Newtonsoft.Json.JsonConvert.SerializeObject(odemeGunleri);
            }

            return View();
        }


        public ActionResult Notlar()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "Notlar";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            ViewBag.n = db.Notlars.Where(x => x.BinaID == BinaID).FirstOrDefault();
            return View();
        }

        [HttpPost]
        [ValidateInput(false)]
        public ActionResult NotEkle(Notlar not)
        {


            try
            {
                HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

                var sorgu = db.Notlars.Where(x => x.BinaID == BinaID).FirstOrDefault();
                if (sorgu == null)
                {
                    not.BinaID = BinaID;
                    db.Notlars.Add(not);
                    db.SaveChanges();
                    TempData["Basarili"] = "Not Başarıyla Eklendi.";
                }
                else
                {
                    sorgu.Aciklama = not.Aciklama;
                    sorgu.BorcAciklama = not.BorcAciklama;
                    db.SaveChanges();
                    TempData["Basarili"] = "Not Başarıyla Güncellendi.";
                }


            }
            catch (Exception)
            {

                TempData["Hata"] = "Bir Hata Oluştu";

            }


            return RedirectToAction("Notlar", "AnaSayfa");
        }


        public ActionResult PesinOdemeler()
        {
            Session["Aktif"] = "PesinOdemeler";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            ViewBag.List = db.PesinOdemelerViews.AsNoTracking().Where(x => x.BinaID == BinaID).ToList();
            ViewBag.Daireler = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID).OrderBy(x => x.DaireNo).ToList();

            int minAktifYil, minAktifAy;
            bool buAyDonemVar;
            GetAktifPesinSiniri(BinaID, out minAktifYil, out minAktifAy, out buAyDonemVar);

            // AYLIK peşin ödemeler: daire + yıl bazında grupla, daire bilgisiyle birleştir (salt-okunur DTO).
            var aylikRaw = db.AylikPesinOdemelers.AsNoTracking().Where(x => x.BinaID == BinaID).ToList();
            var daireMap = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID).ToList();

            // AKTİF AYLIK PEŞİN ÖDEMELER (Bulunduğumuz ayın dönemi eklendiyse bir sonraki aydan itibaren, eklenmediyse bu aydan itibaren)
            var aktifAylikList = aylikRaw
                .Where(x => x.Yil > minAktifYil || (x.Yil == minAktifYil && x.Ay >= minAktifAy))
                .GroupBy(x => new { x.DaireID, x.Yil })
                .Select(g =>
                {
                    var d = daireMap.FirstOrDefault(dd => dd.DaireID == g.Key.DaireID);
                    return new AylikPesinOdemeListe
                    {
                        DaireID = g.Key.DaireID,
                        Yil = g.Key.Yil,
                        DaireNo = d?.DaireNo ?? 0,
                        AdSoyad = d?.AdSoyad,
                        Aylar = g.Select(z => z.Ay).OrderBy(z => z).ToList()
                    };
                })
                .OrderBy(x => x.DaireNo)
                .ThenBy(x => x.Yil)
                .ToList();

            // GEÇMİŞ AYLIK PEŞİN ÖDEMELER (Geçmiş yıllar veya aktif sınır öncesi aylar)
            var gecmisAylikList = aylikRaw
                .Where(x => x.Yil < minAktifYil || (x.Yil == minAktifYil && x.Ay < minAktifAy))
                .GroupBy(x => new { x.DaireID, x.Yil })
                .Select(g =>
                {
                    var d = daireMap.FirstOrDefault(dd => dd.DaireID == g.Key.DaireID);
                    return new AylikPesinOdemeListe
                    {
                        DaireID = g.Key.DaireID,
                        Yil = g.Key.Yil,
                        DaireNo = d?.DaireNo ?? 0,
                        AdSoyad = d?.AdSoyad,
                        Aylar = g.Select(z => z.Ay).OrderBy(z => z).ToList()
                    };
                })
                .OrderByDescending(x => x.Yil)
                .ThenBy(x => x.DaireNo)
                .ToList();

            ViewBag.AylikList = aktifAylikList;
            ViewBag.AylikGecmisList = gecmisAylikList;
            ViewBag.MinAktifYil = minAktifYil;
            ViewBag.MinAktifAy = minAktifAy;
            ViewBag.BuAyDonemVar = buAyDonemVar;
            return View();
        }

        [HttpPost]
        public ActionResult PesinOdemeEkle(PesinOdemeler pesinOdemeler)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            int daireid = pesinOdemeler.DaireID;

            var kontrol = db.PesinOdemelers.Where(x => x.BinaID == BinaID && x.DaireID == daireid && x.Yil == DateTime.Now.Year).FirstOrDefault();
            if (kontrol != null)
            {
                TempData["Hata"] = "Bu Daire İçin Peşin Ödeme Zaten Eklenmiş";
                return RedirectToAction("PesinOdemeler", "AnaSayfa");
            }

            pesinOdemeler.DaireID = daireid;
            pesinOdemeler.BinaID = BinaID;
            pesinOdemeler.Yil = DateTime.Now.Year;
            db.PesinOdemelers.Add(pesinOdemeler);
            db.SaveChanges();
            TempData["Basarili"] = "Peşin Ödeme Başarıyla Eklendi";

            return RedirectToAction("PesinOdemeler");
        }

        //PesinOdemeSil

        public ActionResult PesinOdemeSil(int id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var pesinodeme = db.PesinOdemelers.Where(x => x.BinaID == BinaID && x.ID == id).FirstOrDefault();
            if (pesinodeme != null)
            {
                db.PesinOdemelers.Remove(pesinodeme);
                db.SaveChanges();
                TempData["Basarili"] = "Peşin Ödeme Başarıyla Silindi";
            }
            else
            {
                TempData["Hata"] = "Bir Hata Oluştu!";
            }
            return RedirectToAction("PesinOdemeler", "AnaSayfa");
        }

        // =====================================================================
        // AYLIK PEŞİN ÖDEME (ay bazlı) — AylikPesinOdemeler tablosu
        // Her ödenen ay için bir satır (DaireID + Yil + Ay). Dönem eklenirken
        // o aylara aidat yine eklenir ama borç artmaz; anında makbuz kesilir.
        // =====================================================================

        /// <summary>
        /// Aktif peşin ödeme için başlangıç yıl/ay sınırını döner.
        /// Bulunduğumuz ayın dönemi (Kasa) zaten eklendiyse bulunduğumuz ay geçmiş sayılır ve sınır bir sonraki aya kayar.
        /// </summary>
        private void GetAktifPesinSiniri(int binaID, out int minAktifYil, out int minAktifAy, out bool buAyDonemVar)
        {
            int simdikiYil = DateTime.Now.Year;
            int simdikiAy = DateTime.Now.Month;
            buAyDonemVar = db.Kasas.AsNoTracking()
                .Any(x => x.BinaID == binaID && x.KasaYil == simdikiYil && x.AyKodu == simdikiAy);

            if (buAyDonemVar)
            {
                if (simdikiAy < 12)
                {
                    minAktifYil = simdikiYil;
                    minAktifAy = simdikiAy + 1;
                }
                else
                {
                    minAktifYil = simdikiYil + 1;
                    minAktifAy = 1;
                }
            }
            else
            {
                minAktifYil = simdikiYil;
                minAktifAy = simdikiAy;
            }
        }

        [HttpPost]
        public ActionResult AylikPesinOdemeEkle(int DaireID, string[] YilAylar)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int simdikiYil = DateTime.Now.Year;
            int minAktifYil, minAktifAy;
            bool buAyDonemVar;
            GetAktifPesinSiniri(BinaID, out minAktifYil, out minAktifAy, out buAyDonemVar);

            if (YilAylar == null || YilAylar.Length == 0)
            {
                TempData["Hata"] = "En az bir ay seçmelisiniz.";
                return RedirectToAction("PesinOdemeler", "AnaSayfa");
            }

            // "YYYY-M" biçimindeki seçimleri ayrıştır ve yalnızca cari yıl (aktif aylar) + sonraki yıl (1-12) için izin ver.
            var secimler = new List<Tuple<int, int>>();
            foreach (var raw in YilAylar)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var parts = raw.Split('-');
                int yil, ay;
                if (parts.Length != 2 || !int.TryParse(parts[0], out yil) || !int.TryParse(parts[1], out ay)) continue;

                if (yil != simdikiYil && yil != simdikiYil + 1) continue;
                if (ay < 1 || ay > 12) continue;
                if (yil < minAktifYil || (yil == minAktifYil && ay < minAktifAy)) continue; // Geçmiş/dönemi eklenmiş aylar eklenemez

                var key = Tuple.Create(yil, ay);
                if (!secimler.Contains(key))
                    secimler.Add(key);
            }

            if (secimler.Count == 0)
            {
                TempData["Hata"] = "Geçerli bir ay seçilmedi.";
                return RedirectToAction("PesinOdemeler", "AnaSayfa");
            }

            var seciliYillar = secimler.Select(s => s.Item1).Distinct().ToList();

            // Yıllık peşin ödemesi olan daireye o yıl için ayrıca aylık eklenmez (çakışma).
            var yillikVarYillar = db.PesinOdemelers
                .Where(x => x.BinaID == BinaID && x.DaireID == DaireID && seciliYillar.Contains(x.Yil))
                .Select(x => x.Yil)
                .Distinct()
                .ToList();
            if (yillikVarYillar.Any())
            {
                TempData["Hata"] = string.Join(", ", yillikVarYillar) + " yılı için bu dairede zaten YILLIK peşin ödeme var. Aylık eklenemez.";
                return RedirectToAction("PesinOdemeler", "AnaSayfa");
            }

            // Mevcut ayları tek sorguda çek, sadece eksik olanları ekle (çift kayıt önleme).
            var mevcutKayitlar = db.AylikPesinOdemelers
                .Where(x => x.BinaID == BinaID && x.DaireID == DaireID && seciliYillar.Contains(x.Yil))
                .Select(x => new { x.Yil, x.Ay })
                .ToList();

            int eklenenSayisi = 0;
            foreach (var secim in secimler)
            {
                if (mevcutKayitlar.Any(m => m.Yil == secim.Item1 && m.Ay == secim.Item2)) continue;
                db.AylikPesinOdemelers.Add(new AylikPesinOdemeler
                {
                    DaireID = DaireID,
                    Yil = secim.Item1,
                    Ay = secim.Item2,
                    BinaID = BinaID,
                });
                eklenenSayisi++;
            }

            if (eklenenSayisi > 0)
            {
                db.SaveChanges();
                TempData["Basarili"] = "Aylık peşin ödeme başarıyla kaydedildi.";
            }
            else
            {
                TempData["Hata"] = "Seçilen aylar zaten kayıtlıdır.";
            }
            return RedirectToAction("PesinOdemeler", "AnaSayfa");
        }

        [HttpPost]
        public ActionResult AylikPesinOdemeGuncelle(int DaireID, int Yil, int[] Aylar)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int minAktifYil, minAktifAy;
            bool buAyDonemVar;
            GetAktifPesinSiniri(BinaID, out minAktifYil, out minAktifAy, out buAyDonemVar);

            if (Aylar == null || Aylar.Length == 0)
            {
                TempData["Hata"] = "En az bir ay seçmelisiniz. Tümünü kaldırmak için kaydı silin.";
                return RedirectToAction("PesinOdemeler", "AnaSayfa");
            }

            // İlgili daire+yıl grubunun SADECE AKTİF kayıtlarını kaldır, yeni seçimi ekle.
            // Geçmiş aylar geçmiş kayıt olarak korunur.
            var aktifEskiler = db.AylikPesinOdemelers
                .Where(x => x.BinaID == BinaID && x.DaireID == DaireID && x.Yil == Yil
                       && (Yil > minAktifYil || (Yil == minAktifYil && x.Ay >= minAktifAy)))
                .ToList();
            if (aktifEskiler.Any())
                db.AylikPesinOdemelers.RemoveRange(aktifEskiler);

            foreach (var ay in Aylar.Distinct())
            {
                if (ay < 1 || ay > 12) continue;
                // Geçmiş / dönemi eklenmiş aylar aktif olarak güncellenemez
                if (Yil < minAktifYil || (Yil == minAktifYil && ay < minAktifAy)) continue;

                db.AylikPesinOdemelers.Add(new AylikPesinOdemeler
                {
                    DaireID = DaireID,
                    Yil = Yil,
                    Ay = ay,
                    BinaID = BinaID,
                });
            }
            db.SaveChanges();
            TempData["Basarili"] = "Aylık peşin ödeme güncellendi.";
            return RedirectToAction("PesinOdemeler", "AnaSayfa");
        }

        public ActionResult AylikPesinOdemeSil(int DaireID, int Yil)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int minAktifYil, minAktifAy;
            bool buAyDonemVar;
            GetAktifPesinSiniri(BinaID, out minAktifYil, out minAktifAy, out buAyDonemVar);

            // Aktif listeden silindiğinde sadece aktif ayları sil (geçmiş ayları koru)
            var aktifKayitlar = db.AylikPesinOdemelers
                .Where(x => x.BinaID == BinaID && x.DaireID == DaireID && x.Yil == Yil
                       && (Yil > minAktifYil || (Yil == minAktifYil && x.Ay >= minAktifAy)))
                .ToList();

            if (aktifKayitlar.Any())
            {
                db.AylikPesinOdemelers.RemoveRange(aktifKayitlar);
                db.SaveChanges();
                TempData["Basarili"] = "Aylık peşin ödeme kaydı silindi.";
            }
            else
            {
                // Eğer aktif kayıt bulunamadıysa (veya geçmişten silinmek istenirse)
                var kayitlar = db.AylikPesinOdemelers
                    .Where(x => x.BinaID == BinaID && x.DaireID == DaireID && x.Yil == Yil)
                    .ToList();
                if (kayitlar.Any())
                {
                    db.AylikPesinOdemelers.RemoveRange(kayitlar);
                    db.SaveChanges();
                    TempData["Basarili"] = "Aylık peşin ödeme kaydı silindi.";
                }
                else
                {
                    TempData["Hata"] = "Kayıt bulunamadı!";
                }
            }
            return RedirectToAction("PesinOdemeler", "AnaSayfa");
        }

        // ============================================================
        //  AİDAT HESAPLAMA / TAHMİNİ AİDAT BELİRLEME
        //  Bir yılın giderlerini gider türüne göre gruplayıp (demirbaş ayrı),
        //  toplanan aidat geliriyle ve geçmiş yılla kıyaslar; daire başına
        //  gereken aylık aidatı ve enflasyon/artış oranıyla tahmini aidatı hesaplar.
        // ============================================================

        // Bir yıl için toplanan aidat ve demirbaş gelirini hesaplar
        // (makbuz satırları + tahsilatlar) — DetayliGelirGider ile aynı mantık.
    }
}
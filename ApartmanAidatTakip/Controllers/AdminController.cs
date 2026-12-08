using ApartmanAidatTakip.Helpers;
using ApartmanAidatTakip.Models;
using Microsoft.Ajax.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;

namespace ApartmanAidatTakip.Controllers
{
    public class AdminController : Controller
    {
        AptVTEntities db = new AptVTEntities();
        public ActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public ActionResult Login(Kullanicilar kullanicilar, string Parola)
        {
            string ipKey = Request.UserHostAddress ?? "unknown";
            int kalanKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            if (kalanKilit > 0)
            {
                ViewBag.Uyari = LoginRateLimiter.KilitMesaji(kalanKilit);
                return View();
            }

            var s = Crypto.Hash(Parola, "MD5");
            var l = db.Kullanicilars.FirstOrDefault(x => x.KullaniciAdi == kullanicilar.KullaniciAdi && x.Yetki == "1" && x.Durum=="A");

            if (l != null && l.Parola == s)
            {
                LoginRateLimiter.Sifirla(ipKey);

                // İki adımlı doğrulama aktifse önce kod istenir.
                if (Ad_TwoFactorEnabled(l.KullaniciID))
                {
                    Session["Pending2FA_AdminID"] = l.KullaniciID;
                    Session["Pending2FA_AdminAd"] = l.KullaniciAdi;
                    return RedirectToAction("LoginDogrula", "Admin");
                }

                Session["AdminID"] = l.KullaniciID;
                Session["KullaniciAdi"] = l.KullaniciAdi;
                return RedirectToAction("Index", "Admin");
            }

            LoginRateLimiter.HataKaydet(ipKey);
            int yeniKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            ViewBag.Uyari = yeniKilit > 0 ? LoginRateLimiter.KilitMesaji(yeniKilit) : "Kullanıcı adı veya şifre yanlış";
            return View();
        }

        // ================== ADMIN 2FA ORTAK YARDIMCILAR ==================
        private bool Ad_TwoFactorEnabled(int kullaniciID)
        {
            return db.Database.SqlQuery<bool>(
                "SELECT ISNULL(TwoFactorEnabled, 0) FROM Kullanicilar WHERE KullaniciID = @p0",
                kullaniciID).FirstOrDefault();
        }

        private string Ad_TwoFactorSecret(int kullaniciID)
        {
            return db.Database.SqlQuery<string>(
                "SELECT TwoFactorSecret FROM Kullanicilar WHERE KullaniciID = @p0",
                kullaniciID).FirstOrDefault();
        }

        // Girilen kod bir yedek koda uyuyorsa tüketir (tek kullanımlık) ve true döner.
        private bool Ad_YedekKoduTuket(int kullaniciID, string kod)
        {
            string kodlar = db.Database.SqlQuery<string>(
                "SELECT TwoFactorRecoveryCodes FROM Kullanicilar WHERE KullaniciID = @p0",
                kullaniciID).FirstOrDefault();
            if (string.IsNullOrEmpty(kodlar)) return false;

            var liste = kodlar.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            string hash = TwoFactorHelper.HashRecoveryCode(kod);
            if (!liste.Contains(hash)) return false;

            liste.Remove(hash);
            string yeni = string.Join(";", liste);
            object yeniParam = string.IsNullOrEmpty(yeni) ? (object)DBNull.Value : yeni;
            db.Database.ExecuteSqlCommand(
                "UPDATE Kullanicilar SET TwoFactorRecoveryCodes = @p0 WHERE KullaniciID = @p1",
                yeniParam, kullaniciID);
            return true;
        }

        // ================== ADMIN GİRİŞ 2FA DOĞRULAMA ==================
        public ActionResult LoginDogrula()
        {
            if (Session["Pending2FA_AdminID"] == null)
                return RedirectToAction("Login", "Admin");
            return View();
        }

        [HttpPost]
        public ActionResult LoginDogrula(string kod)
        {
            if (Session["Pending2FA_AdminID"] == null)
                return RedirectToAction("Login", "Admin");

            string ipKey = Request.UserHostAddress ?? "unknown";
            int kalanKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            if (kalanKilit > 0)
            {
                ViewBag.Uyari = LoginRateLimiter.KilitMesaji(kalanKilit);
                return View();
            }

            int kullaniciID = Convert.ToInt32(Session["Pending2FA_AdminID"]);
            string secret = Ad_TwoFactorSecret(kullaniciID);

            bool dogru = TwoFactorHelper.ValidateCode(secret, kod);
            if (!dogru) dogru = Ad_YedekKoduTuket(kullaniciID, kod);

            if (!dogru)
            {
                LoginRateLimiter.HataKaydet(ipKey);
                int yeniKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
                ViewBag.Uyari = yeniKilit > 0
                    ? LoginRateLimiter.KilitMesaji(yeniKilit)
                    : "Doğrulama kodu hatalı veya süresi dolmuş. Lütfen tekrar deneyin.";
                return View();
            }

            LoginRateLimiter.Sifirla(ipKey);
            Session["AdminID"] = kullaniciID;
            Session["KullaniciAdi"] = Session["Pending2FA_AdminAd"];
            Session.Remove("Pending2FA_AdminID");
            Session.Remove("Pending2FA_AdminAd");
            return RedirectToAction("Index", "Admin");
        }

        // ================== ADMIN GÜVENLİK (2FA KURULUM) ==================
        public ActionResult Guvenlik()
        {
            if (Session["AdminID"] == null)
                return RedirectToAction("Login", "Admin");

            int kullaniciID = Convert.ToInt32(Session["AdminID"]);
            bool aktif = Ad_TwoFactorEnabled(kullaniciID);
            ViewBag.IkiAdimAktif = aktif;

            if (aktif)
            {
                string kodlar = db.Database.SqlQuery<string>(
                    "SELECT TwoFactorRecoveryCodes FROM Kullanicilar WHERE KullaniciID = @p0",
                    kullaniciID).FirstOrDefault();
                ViewBag.IkiAdimYedekKalan = string.IsNullOrEmpty(kodlar)
                    ? 0 : kodlar.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
            }
            else
            {
                string secret = Ad_TwoFactorSecret(kullaniciID);
                if (string.IsNullOrEmpty(secret))
                {
                    secret = TwoFactorHelper.GenerateSecret();
                    db.Database.ExecuteSqlCommand(
                        "UPDATE Kullanicilar SET TwoFactorSecret = @p0 WHERE KullaniciID = @p1",
                        secret, kullaniciID);
                }
                string ad = Session["KullaniciAdi"]?.ToString() ?? "admin";
                ViewBag.IkiAdimSecret = secret;
                ViewBag.IkiAdimOtpUri = TwoFactorHelper.GetOtpAuthUri(secret, ad, "Apartman Aidat - Admin");
            }
            return View();
        }

        [HttpPost]
        public JsonResult IkiAdimAktiflestir(string kod)
        {
            if (Session["AdminID"] == null) return Json(new { success = false, message = "Oturum süresi dolmuş." });
            int kullaniciID = Convert.ToInt32(Session["AdminID"]);
            string secret = Ad_TwoFactorSecret(kullaniciID);

            if (string.IsNullOrEmpty(secret))
                return Json(new { success = false, message = "Gizli anahtar bulunamadı, sayfayı yenileyin." });
            if (Ad_TwoFactorEnabled(kullaniciID))
                return Json(new { success = true, message = "İki adımlı doğrulama zaten aktif." });
            if (!TwoFactorHelper.ValidateCode(secret, kod))
                return Json(new { success = false, message = "Girdiğiniz kod hatalı veya süresi dolmuş." });

            var yedekKodlar = TwoFactorHelper.GenerateRecoveryCodes(8);
            string hashler = string.Join(";", yedekKodlar.Select(TwoFactorHelper.HashRecoveryCode));
            db.Database.ExecuteSqlCommand(
                "UPDATE Kullanicilar SET TwoFactorEnabled = 1, TwoFactorRecoveryCodes = @p0 WHERE KullaniciID = @p1",
                hashler, kullaniciID);

            return Json(new { success = true, message = "İki adımlı doğrulama aktifleştirildi.", recoveryCodes = yedekKodlar });
        }

        [HttpPost]
        public JsonResult IkiAdimYedekYenile()
        {
            if (Session["AdminID"] == null) return Json(new { success = false, message = "Oturum süresi dolmuş." });
            int kullaniciID = Convert.ToInt32(Session["AdminID"]);
            if (!Ad_TwoFactorEnabled(kullaniciID))
                return Json(new { success = false, message = "İki adımlı doğrulama aktif değil." });

            var yedekKodlar = TwoFactorHelper.GenerateRecoveryCodes(8);
            string hashler = string.Join(";", yedekKodlar.Select(TwoFactorHelper.HashRecoveryCode));
            db.Database.ExecuteSqlCommand(
                "UPDATE Kullanicilar SET TwoFactorRecoveryCodes = @p0 WHERE KullaniciID = @p1",
                hashler, kullaniciID);
            return Json(new { success = true, recoveryCodes = yedekKodlar });
        }

        [HttpPost]
        public JsonResult IkiAdimKapat()
        {
            if (Session["AdminID"] == null) return Json(new { success = false, message = "Oturum süresi dolmuş." });
            int kullaniciID = Convert.ToInt32(Session["AdminID"]);
            db.Database.ExecuteSqlCommand(
                "UPDATE Kullanicilar SET TwoFactorEnabled = 0, TwoFactorSecret = NULL, TwoFactorRecoveryCodes = NULL WHERE KullaniciID = @p0",
                kullaniciID);
            return Json(new { success = true, message = "İki adımlı doğrulama kapatıldı." });
        }

        // ================== ADMIN ŞİFREMİ UNUTTUM ==================
        public ActionResult SifremiUnuttum()
        {
            return View();
        }

        [HttpPost]
        public ActionResult SifremiUnuttum(string KullaniciAdi)
        {
            var l = db.Kullanicilars.FirstOrDefault(x => x.KullaniciAdi == KullaniciAdi && x.Yetki == "1" && x.Durum == "A");
            if (l != null)
            {
                if (Ad_TwoFactorEnabled(l.KullaniciID))
                {
                    Session["AdminReset_KullaniciID"] = l.KullaniciID;
                    return RedirectToAction("SifreYenile", "Admin");
                }
                ViewBag.Uyari = "Bu hesapta iki adımlı doğrulama aktif olmadığı için şifre sıfırlanamıyor.";
            }
            else
            {
                ViewBag.Uyari = "Yönetici kullanıcı adı hatalı.";
            }
            return View();
        }

        public ActionResult SifreYenile()
        {
            if (Session["AdminReset_KullaniciID"] == null)
                return RedirectToAction("SifremiUnuttum", "Admin");
            return View();
        }

        [HttpPost]
        public ActionResult SifreYenile(string kod, string Parola, string Parola2)
        {
            if (Session["AdminReset_KullaniciID"] == null)
                return RedirectToAction("SifremiUnuttum", "Admin");

            int kullaniciID = Convert.ToInt32(Session["AdminReset_KullaniciID"]);

            if (string.IsNullOrWhiteSpace(Parola) || Parola != Parola2)
            {
                ViewBag.Uyari = "Şifreler boş olamaz ve birbiriyle uyuşmalıdır.";
                return View();
            }

            string secret = Ad_TwoFactorSecret(kullaniciID);
            bool dogru = TwoFactorHelper.ValidateCode(secret, kod);
            if (!dogru) dogru = Ad_YedekKoduTuket(kullaniciID, kod);

            if (!dogru)
            {
                ViewBag.Uyari = "Doğrulama kodu hatalı veya süresi dolmuş. Lütfen tekrar deneyin.";
                return View();
            }

            var k = db.Kullanicilars.FirstOrDefault(x => x.KullaniciID == kullaniciID);
            if (k == null)
            {
                Session.Remove("AdminReset_KullaniciID");
                return RedirectToAction("Login", "Admin");
            }

            k.Parola = Crypto.Hash(Parola, "MD5");
            db.SaveChanges();

            db.Hareketlers.Add(new Hareketler()
            {
                BinaID = k.BinaID ?? 0,
                KullaniciID = kullaniciID,
                OlayAciklama = "Yönetici iki adımlı doğrulama ile şifresini sıfırladı",
                Tarih = DateTime.Now,
                Tur = "Güncelleme",
            });
            db.SaveChanges();

            Session.Remove("AdminReset_KullaniciID");
            TempData["Basarili"] = "Şifreniz başarıyla güncellendi. Yeni şifrenizle giriş yapabilirsiniz.";
            return RedirectToAction("Login", "Admin");
        }
        public ActionResult Index()
        {
            DateTime today = DateTime.Today;
            DateTime sevenDaysFromNow = today.AddDays(7);
            DateTime thirtyDaysFromNow = today.AddDays(30);

            var Son7gun = db.Binalars
                .Where(e => e.SozlesmeBitisTarihi <= sevenDaysFromNow && e.SozlesmeBitisTarihi >= today && e.Durum == "A")
                .OrderBy(e => e.SozlesmeBitisTarihi)
                .ToList();
            var Son30gun = db.Binalars
                .Where(e => e.SozlesmeBitisTarihi <= thirtyDaysFromNow && e.SozlesmeBitisTarihi >= today && e.Durum == "A")
                .OrderBy(e => e.SozlesmeBitisTarihi)
                .ToList();
            var Biten = db.Binalars
                .Where(e => e.SozlesmeBitisTarihi < today && e.Durum == "A")
                .OrderByDescending(e => e.SozlesmeBitisTarihi)
                .ToList();

            var aktifBinalar = db.Binalars.Where(e => e.Durum == "A" && e.SozlesmeBitisTarihi >= today).ToList();

            ViewBag.Son7gun = Son7gun;
            ViewBag.Son30gun = Son30gun;
            ViewBag.Biten = Biten;
            ViewBag.AktifBinaSayisi = aktifBinalar.Count;
            ViewBag.ToplamDaireSayisi = aktifBinalar.Sum(x => x.DaireSayisi ?? 0);
            return View();
        }

        public ActionResult Binalar()
        {
            DateTime Tarih = DateTime.Now.Date;
            var tumAktif = db.Binalars
                .Where(x => x.Durum == "A")
                .ToList()
                .OrderBy(x => (x.SozlesmeBitisTarihi ?? DateTime.MinValue) < Tarih ? 1 : 0)
                .ThenBy(x => (x.SozlesmeBitisTarihi ?? DateTime.MinValue) >= Tarih ? (x.SozlesmeBitisTarihi ?? DateTime.MaxValue) : DateTime.MaxValue)
                .ThenByDescending(x => x.SozlesmeBitisTarihi ?? DateTime.MinValue)
                .ToList();

            var gecerliBinalar = tumAktif.Where(x => x.SozlesmeBitisTarihi >= Tarih).ToList();
            ViewBag.Binalar = tumAktif;
            ViewBag.AktifSayisi = gecerliBinalar.Count;
            ViewBag.BitenSayisi = tumAktif.Count - gecerliBinalar.Count;
            ViewBag.ToplamDaire = gecerliBinalar.Sum(x => x.DaireSayisi ?? 0);
            return View();
        }

        [HttpPost]
        public JsonResult BitisTarihiGuncelle(int BinaID, DateTime SozlesmeBitisTarihi)
        {
            if (Session["AdminID"] == null)
                return Json(new { success = false, message = "Oturum süresi dolmuş." });

            var bina = db.Binalars.FirstOrDefault(x => x.BinaID == BinaID);
            if (bina == null)
                return Json(new { success = false, message = "Bina bulunamadı." });

            bina.SozlesmeBitisTarihi = SozlesmeBitisTarihi.Date;
            db.SaveChanges();

            return Json(new
            {
                success = true,
                message = "Sözleşme bitiş tarihi güncellendi.",
                yeniTarih = SozlesmeBitisTarihi.ToString("dd.MM.yyyy"),
                yeniTarihIso = SozlesmeBitisTarihi.ToString("yyyy-MM-dd")
            });
        }

        public ActionResult BinaEkle(Binalar binalar)
        {
            var binavarmi = db.Binalars.Where(x => x.BinaKullaniciAdi == binalar.BinaKullaniciAdi).FirstOrDefault();
            if(binavarmi == null && binalar.BinaKullaniciAdi != null)
            {
                binalar.SozlesmeBaslamaTarihi = DateTime.Now.Date;
                binalar.Durum = "A";
                binalar.DukkanSayisi = binalar.DukkanSayisi ?? 0;
                db.Binalars.Add(binalar);
                db.SaveChanges();
                TempData["Basarili"] = "Bina Ekleme İşlemi Başarılı.";
            }
            else
            {
                TempData["Hata"] = "Bu Bina Adında Bir Bina Zaten Kayıtlı!";
            }

            return RedirectToAction("Binalar","Admin");
        }

        public ActionResult BinaDuzenle(int id)
        {
            ViewBag.b = db.Binalars.Where(x => x.BinaID == id).FirstOrDefault();
            return View();
        }

        [HttpPost]
        public ActionResult BinaDuzenle(int BinaID, Binalar binalar)
        {
            var eskibina = db.Binalars.Where(x => x.BinaID == BinaID).FirstOrDefault();
            var binavarmi = db.Binalars.Where(x => x.BinaKullaniciAdi == binalar.BinaKullaniciAdi && x.BinaID != binalar.BinaID).FirstOrDefault();

            if(binavarmi == null && binalar.BinaKullaniciAdi != null)
            {
                eskibina.BinaAdi = binalar.BinaAdi;
                eskibina.BinaKullaniciAdi = binalar.BinaKullaniciAdi;
                eskibina.Adres = binalar.Adres;
                eskibina.VergiNo = binalar.VergiNo;
                eskibina.DaireSayisi = binalar.DaireSayisi;
                eskibina.DukkanSayisi = binalar.DukkanSayisi ?? 0;
                eskibina.SozlesmeBitisTarihi = binalar.SozlesmeBitisTarihi;
                db.SaveChanges();
                TempData["Basarili"] = "Bina Güncelleme İşlemi Başarılı.";
            }
            else
            {
                TempData["Hata"] = "Bu Bina Adında Bir Bina Zaten Kayıtlı!";
            }


            return RedirectToAction("Binalar","Admin");
        }

        public ActionResult BinaSil(int id)
        {
            var bina = db.Binalars.Where(x => x.BinaID == id).FirstOrDefault();
            bina.Durum = "P";
            db.SaveChanges();
            TempData["Basarili"] = "Bina Silme İşlemi Başarılı.";
            return RedirectToAction("Binalar", "Admin");
        }

        public ActionResult SilinenBinalar()
        {
            DateTime Tarih = DateTime.Now.Date;
            ViewBag.Binalar = db.Binalars.Where(x => x.Durum == "P").ToList();
            return View();
        }

        public ActionResult BinaGeriAl(int id)
        {
            var bina = db.Binalars.Where(x => x.BinaID == id).FirstOrDefault();
            bina.Durum = "A";
            db.SaveChanges();
            TempData["Basarili"] = "Bina Geri Alma İşlemi Başarılı.";
            return RedirectToAction("SilinenBinalar", "Admin");
        }
        public ActionResult BinaTamamenSil(int id)
        {
            var bina = db.Binalars.Where(x => x.BinaID == id).FirstOrDefault();
            db.Binalars.Remove(bina);
            db.SaveChanges();
            TempData["Basarili"] = "Bina Silme İşlemi Başarılı.";
            return RedirectToAction("SilinenBinalar", "Admin");
        }

        public ActionResult Kullanicilar(int? BinaID)
        {
            DateTime Tarih = DateTime.Now.Date;
            ViewBag.Binalar = db.Binalars.Where(x => x.Durum == "A" && x.SozlesmeBitisTarihi >= Tarih).ToList();
            if (BinaID == null)
            {
                ViewBag.Kullanicilar = db.KullanicilarViews.Where(x => x.KullaniciDurumu == "A" && x.BinaDurumu == "A" && x.SozlesmeBitisTarihi >= Tarih).ToList();
            }
            else
            {
                var binaKullaniciIdler = db.KullaniciBinalars
                    .Where(kb => kb.BinaID == BinaID.Value && kb.Durum == "A")
                    .Select(kb => kb.KullaniciID)
                    .ToList();
                ViewBag.Kullanicilar = db.KullanicilarViews
                    .Where(x => x.KullaniciDurumu == "A" && (x.BinaID == BinaID || binaKullaniciIdler.Contains(x.KullaniciID)))
                    .ToList();
            }

            ViewBag.KullaniciBinaSayilari = (from kb in db.KullaniciBinalars
                                             join b in db.Binalars on kb.BinaID equals b.BinaID
                                             where kb.Durum == "A" && b.Durum == "A" && b.SozlesmeBitisTarihi >= Tarih
                                             group kb by kb.KullaniciID into g
                                             select new { KullaniciID = g.Key, Sayi = g.Count() })
                                             .ToDictionary(x => x.KullaniciID, x => x.Sayi);

            return View();
        }

        [HttpGet]
        public JsonResult KullaniciAdiKontrol(string kullaniciAdi, int? haricKullaniciId)
        {
            string temizAd = (kullaniciAdi ?? "").Trim();
            if (string.IsNullOrEmpty(temizAd))
            {
                return Json(new { musait = false }, JsonRequestBehavior.AllowGet);
            }

            bool varMi = db.Kullanicilars.Any(x =>
                x.KullaniciAdi.ToLower() == temizAd.ToLower() &&
                (!haricKullaniciId.HasValue || x.KullaniciID != haricKullaniciId.Value));

            return Json(new { musait = !varMi }, JsonRequestBehavior.AllowGet);
        }

        public ActionResult KullaniciEkle(Kullanicilar kullanicilar, int[] BinaIDler)
        {
            string temizAd = (kullanicilar.KullaniciAdi ?? "").Trim();
            var secilenBinalar = (BinaIDler ?? new int[0]).Distinct().ToList();
            if (secilenBinalar.Count == 0 && kullanicilar.BinaID.HasValue)
            {
                secilenBinalar.Add(kullanicilar.BinaID.Value);
            }

            if (string.IsNullOrEmpty(temizAd))
            {
                TempData["Hata"] = "Kullanıcı adı boş olamaz!";
                return RedirectToAction("Kullanicilar", "Admin", new { BinaID = secilenBinalar.FirstOrDefault() });
            }

            kullanicilar.KullaniciAdi = temizAd;
            kullanicilar.Telefon = ApartmanAidatTakip.Helpers.TelefonHelper.Normalize10Hane(kullanicilar.Telefon);
            var kullanicivarmi = db.Kullanicilars.FirstOrDefault(x => x.KullaniciAdi.ToLower() == temizAd.ToLower());
            if (kullanicivarmi == null)
            {
                string Sifre = "123456";
                kullanicilar.Durum = "A";
                if (kullanicilar.Yetki == "1")
                {
                    kullanicilar.BinaID = null;
                    secilenBinalar.Clear();
                }
                else
                {
                    kullanicilar.BinaID = secilenBinalar.Count > 0 ? (int?)secilenBinalar[0] : null;
                }
                kullanicilar.Parola = Crypto.Hash(Sifre, "MD5");
                db.Kullanicilars.Add(kullanicilar);
                db.SaveChanges();

                for (int i = 0; i < secilenBinalar.Count; i++)
                {
                    db.KullaniciBinalars.Add(new KullaniciBinalar
                    {
                        KullaniciID = kullanicilar.KullaniciID,
                        BinaID = secilenBinalar[i],
                        VarsayilanMi = (i == 0),
                        Durum = "A",
                        KayitTarihi = DateTime.Now
                    });
                }
                if (secilenBinalar.Count > 0)
                {
                    db.SaveChanges();
                }

                TempData["Basarili"] = "Kullanıcı Ekleme İşlemi Başarılı.";
            }
            else
            {
                TempData["Hata"] = "Bu kullanıcı adı zaten kayıtlı!";
            }

            return RedirectToAction("Kullanicilar", "Admin", new { BinaID = kullanicilar.BinaID });
        }

        public ActionResult KullaniciSil(int id)
        {
            var kullanici = db.Kullanicilars.Where(x => x.KullaniciID == id).FirstOrDefault();
            kullanici.Durum = "P";
            db.SaveChanges();
            TempData["Basarili"] = "Kullanıcı Silme İşlemi Başarılı.";
            return RedirectToAction("Kullanicilar", "Admin");
        }

        public ActionResult KullaniciDuzenle(int id)
        {
            DateTime Tarih = DateTime.Now.Date;
            ViewBag.Binalar = db.Binalars.Where(x => x.Durum == "A" && x.SozlesmeBitisTarihi >= Tarih).ToList();
            ViewBag.b = db.Kullanicilars.Where(x => x.KullaniciID == id).FirstOrDefault();
            ViewBag.YetkiliBinaIDler = db.KullaniciBinalars
                .Where(kb => kb.KullaniciID == id && kb.Durum == "A")
                .OrderByDescending(kb => kb.VarsayilanMi)
                .Select(kb => kb.BinaID)
                .ToList();
            ViewBag.IkiAdimAktif = db.Database.SqlQuery<bool>(
                "SELECT ISNULL(TwoFactorEnabled, 0) FROM Kullanicilar WHERE KullaniciID = @p0", id).FirstOrDefault();
            return View();
        }

        // Admin, bir kullanıcının şifresini yeniler (kullanıcı giriş yapamadığında).
        [HttpPost]
        public ActionResult SifreSifirla(int KullaniciID, string YeniParola, string YeniParola2)
        {
            var kullanici = db.Kullanicilars.FirstOrDefault(x => x.KullaniciID == KullaniciID);
            if (kullanici == null)
            {
                TempData["Hata"] = "Kullanıcı bulunamadı.";
                return RedirectToAction("Kullanicilar", "Admin");
            }

            if (string.IsNullOrWhiteSpace(YeniParola) || YeniParola != YeniParola2)
            {
                TempData["Hata"] = "Şifreler boş olamaz ve birbiriyle uyuşmalıdır.";
                return RedirectToAction("KullaniciDuzenle", "Admin", new { id = KullaniciID });
            }

            kullanici.Parola = Crypto.Hash(YeniParola, "MD5");
            db.SaveChanges();

            db.Hareketlers.Add(new Hareketler()
            {
                BinaID = kullanici.BinaID ?? 0,
                KullaniciID = KullaniciID,
                OlayAciklama = "Yönetici tarafından kullanıcı şifresi sıfırlandı",
                Tarih = DateTime.Now,
                Tur = "Güncelleme",
            });
            db.SaveChanges();

            TempData["Basarili"] = "Kullanıcının şifresi başarıyla güncellendi.";
            return RedirectToAction("KullaniciDuzenle", "Admin", new { id = KullaniciID });
        }

        // Kullanıcı Authenticator'a ve yedek kodlarına erişimini tamamen kaybederse,
        // yöneticinin (admin) 2FA'yı sıfırlaması için yedek kapı.
        public ActionResult IkiAdimSifirla(int id)
        {
            db.Database.ExecuteSqlCommand(
                "UPDATE Kullanicilar SET TwoFactorEnabled = 0, TwoFactorSecret = NULL, TwoFactorRecoveryCodes = NULL WHERE KullaniciID = @p0",
                id);
            TempData["Basarili"] = "Kullanıcının iki adımlı doğrulaması sıfırlandı. Kullanıcı tekrar kurulum yapabilir.";
            return RedirectToAction("KullaniciDuzenle", "Admin", new { id = id });
        }

        [HttpPost]
        public ActionResult KullaniciDuzenle(int KullaniciID, Kullanicilar kullanicilar, int[] BinaIDler)
        {
            var eskikullanici = db.Kullanicilars.Where(x => x.KullaniciID == KullaniciID).FirstOrDefault();
            string temizAd = (kullanicilar.KullaniciAdi ?? "").Trim();
            if (string.IsNullOrEmpty(temizAd))
            {
                TempData["Hata"] = "Kullanıcı adı boş olamaz!";
                return RedirectToAction("KullaniciDuzenle", "Admin", new { id = KullaniciID });
            }

            var kullanicivarmi = db.Kullanicilars.FirstOrDefault(x =>
                x.KullaniciAdi.ToLower() == temizAd.ToLower() && x.KullaniciID != kullanicilar.KullaniciID);

            if (kullanicivarmi == null)
            {
                var secilenBinalar = (BinaIDler ?? new int[0]).Distinct().ToList();
                if (secilenBinalar.Count == 0 && kullanicilar.BinaID.HasValue)
                {
                    secilenBinalar.Add(kullanicilar.BinaID.Value);
                }

                eskikullanici.KullaniciAdi = temizAd;
                eskikullanici.AdSoyad = kullanicilar.AdSoyad;
                eskikullanici.Telefon = ApartmanAidatTakip.Helpers.TelefonHelper.Normalize10Hane(kullanicilar.Telefon);

                if (eskikullanici.Yetki != "1")
                {
                    eskikullanici.BinaID = secilenBinalar.Count > 0 ? (int?)secilenBinalar[0] : null;
                    int? varsayilanBinaId = secilenBinalar.Count > 0 ? (int?)secilenBinalar[0] : null;

                    var mevcutKayitlar = db.KullaniciBinalars.Where(kb => kb.KullaniciID == eskikullanici.KullaniciID).ToList();
                    foreach (var kayit in mevcutKayitlar)
                    {
                        if (secilenBinalar.Contains(kayit.BinaID))
                        {
                            kayit.Durum = "A";
                            kayit.VarsayilanMi = (varsayilanBinaId.HasValue && kayit.BinaID == varsayilanBinaId.Value);
                        }
                        else
                        {
                            kayit.Durum = "P";
                            kayit.VarsayilanMi = false;
                        }
                    }

                    foreach (int binaId in secilenBinalar)
                    {
                        if (!mevcutKayitlar.Any(kb => kb.BinaID == binaId))
                        {
                            db.KullaniciBinalars.Add(new KullaniciBinalar
                            {
                                KullaniciID = eskikullanici.KullaniciID,
                                BinaID = binaId,
                                VarsayilanMi = (varsayilanBinaId.HasValue && binaId == varsayilanBinaId.Value),
                                Durum = "A",
                                KayitTarihi = DateTime.Now
                            });
                        }
                    }
                }

                db.SaveChanges();
                TempData["Basarili"] = "Kullanıcı Güncelleme İşlemi Başarılı.";
            }
            else
            {
                TempData["Hata"] = "Bu kullanıcı adı zaten kayıtlı!";
            }


            return RedirectToAction("Kullanicilar", "Admin", new { BinaID = eskikullanici.BinaID });
        }


        public ActionResult SilinenKullanicilar()
        {
            DateTime Tarih = DateTime.Now.Date;
            ViewBag.Kullanicilar = db.KullanicilarViews.Where(x => x.KullaniciDurumu == "P").ToList();
            return View();
        }

        public ActionResult KullaniciGeriAl(int id)
        {
            var kullanici = db.Kullanicilars.Where(x => x.KullaniciID == id).FirstOrDefault();
            kullanici.Durum = "A";
            db.SaveChanges();
            TempData["Basarili"] = "Kullanıcı Geri Alma İşlemi Başarılı.";
            return RedirectToAction("SilinenKullanicilar", "Admin");
        }
        public ActionResult KullaniciTamamenSil(int id)
        {
            var kullanici = db.Kullanicilars.Where(x => x.KullaniciID == id).FirstOrDefault();
            db.Kullanicilars.Remove(kullanici);
            db.SaveChanges();
            TempData["Basarili"] = "Kullanici Silme İşlemi Başarılı.";
            return RedirectToAction("SilinenKullanicilar", "Admin");
        }
        public ActionResult Logout()
        {
            Session["AdminID"] = null;
            Session["KullaniciAdi"] = null;
            Session.Abandon();
            return RedirectToAction("Login", "Admin");

        }
        public ActionResult Password()
        {
            
            return View();

        }
        
        [HttpPost]
        public ActionResult Password(string eskiparola, string Parola, string Parola2)
        {
            int KullaniciID = Convert.ToInt32(Session["AdminID"]);
            var a = db.Kullanicilars.Where(x => x.KullaniciID == KullaniciID).FirstOrDefault();
            var eskisifre = Crypto.Hash(eskiparola, "MD5");
            if (a.Parola == eskisifre)
            {
                if(Parola == Parola2)
                {

                    a.Parola = Crypto.Hash(Parola, "MD5");
                    db.SaveChanges();
                    TempData["Basarili"] = "Şifreniz Başarıyla Güncellendi.";

                }
                else
                {
                    TempData["Hata"] = "Şifreleriniz Birbiriyle Uyuşmuyor.";

                }
            }
            else
            {
                TempData["Hata"] = "Eski Şifreniz Hatalı.";
            }

            return View();

        }
        public ActionResult Hareketler(int? BinaID, DateTime? tarih1, DateTime? tarih2)
        {
            DateTime Tarih = DateTime.Now.Date;
            ViewBag.Binalar = db.Binalars.Where(x => x.Durum == "A" && x.SozlesmeBitisTarihi >= Tarih).OrderBy(x => x.BinaAdi).ToList();
            ViewBag.tarihdeger1 = (tarih1 ?? DateTime.Today.AddDays(-7)).ToString("yyyy-MM-dd");
            ViewBag.tarihdeger2 = (tarih2 ?? DateTime.Today).ToString("yyyy-MM-dd");
            ViewBag.BinaID2 = BinaID;
            return View();
        }

        [HttpGet]
        public JsonResult HareketlerGetir(int? binaId, DateTime? tarih1, DateTime? tarih2, string tur, string arama, int sayfa = 1, int adet = 30)
        {
            if (Session["AdminID"] == null)
                return Json(new { success = false, message = "Oturum süresi dolmuş." }, JsonRequestBehavior.AllowGet);

            if (sayfa < 1) sayfa = 1;
            if (adet < 1 || adet > 100) adet = 30;

            var query = db.HareketViews.AsQueryable();

            if (binaId.HasValue)
            {
                query = query.Where(x => x.BinaID == binaId.Value);
            }

            if (tarih1.HasValue)
            {
                DateTime bas = tarih1.Value.Date;
                query = query.Where(x => x.Tarih >= bas);
            }

            if (tarih2.HasValue)
            {
                DateTime bit = tarih2.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(x => x.Tarih <= bit);
            }

            if (!string.IsNullOrWhiteSpace(tur))
            {
                string t = tur.Trim();
                query = query.Where(x => x.Tur == t);
            }

            if (!string.IsNullOrWhiteSpace(arama))
            {
                string q = arama.Trim().ToLower();
                query = query.Where(x =>
                    (x.BinaAdi != null && x.BinaAdi.ToLower().Contains(q)) ||
                    (x.KullaniciAdi != null && x.KullaniciAdi.ToLower().Contains(q)) ||
                    (x.AdSoyad != null && x.AdSoyad.ToLower().Contains(q)) ||
                    (x.OlayAciklama != null && x.OlayAciklama.ToLower().Contains(q)));
            }

            int toplamKayit = query.Count();
            int toplamSayfa = Math.Max(1, (int)Math.Ceiling((double)toplamKayit / adet));
            if (sayfa > toplamSayfa) sayfa = toplamSayfa;

            var liste = query
                .OrderByDescending(x => x.HareketID)
                .Skip((sayfa - 1) * adet)
                .Take(adet)
                .ToList()
                .Select(x => new
                {
                    x.HareketID,
                    x.BinaID,
                    BinaAdi = x.BinaAdi ?? "-",
                    KullaniciAdi = x.KullaniciAdi ?? "-",
                    AdSoyad = x.AdSoyad ?? "-",
                    OlayAciklama = x.OlayAciklama ?? "",
                    Tarih = x.Tarih.HasValue ? x.Tarih.Value.ToString("dd.MM.yyyy HH:mm") : "-",
                    Tur = x.Tur ?? "-"
                })
                .ToList();

            return Json(new
            {
                success = true,
                toplamKayit,
                toplamSayfa,
                sayfa,
                adet,
                liste
            }, JsonRequestBehavior.AllowGet);
        }


        public ActionResult Duyurular()
        {
            ViewBag.Duyurular = db.Duyurulars.OrderByDescending(x => x.ID).ToList();
            return View();

        }

        [HttpPost]
        public ActionResult DuyuruEkle(Duyurular duyurular)
        {
            duyurular.Tarih = DateTime.Now.Date;
            duyurular.Durum = "A";
            db.Duyurulars.Add(duyurular);
            db.SaveChanges();
            System.Web.HttpRuntime.Cache.Remove("Duyurular_Aktif");
            TempData["Basarili"] = "Duyuru başarıyla eklendi";
            ViewBag.Duyurular = db.Duyurulars.OrderByDescending(x => x.ID).ToList();
            return RedirectToAction("Duyurular","Admin");

        }

        public ActionResult DuyuruPasifeAl(int id)
        {
            var varmi = db.Duyurulars.Where(x => x.ID == id).FirstOrDefault();
            varmi.Durum = "P";
            db.SaveChanges();
            System.Web.HttpRuntime.Cache.Remove("Duyurular_Aktif");
            TempData["Basarili"] = "Duyuru başarıyla pasife alındı";
            return RedirectToAction("Duyurular", "Admin");
        }

        public ActionResult DuyuruAktifeAl(int id)
        {
            var varmi = db.Duyurulars.Where(x => x.ID == id).FirstOrDefault();
            varmi.Durum = "A";
            db.SaveChanges();
            System.Web.HttpRuntime.Cache.Remove("Duyurular_Aktif");
            TempData["Basarili"] = "Duyuru başarıyla aktife alındı";
            return RedirectToAction("Duyurular", "Admin");
        }

    }
}
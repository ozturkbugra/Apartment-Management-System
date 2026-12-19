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
        AptVTEntities db = new AptVTEntities();

        public void Sabit()
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var yetkiliBinalar = ViewBag.YetkiliBinalar as List<Binalar>;
            var tarih = yetkiliBinalar != null ? yetkiliBinalar.FirstOrDefault(x => x.BinaID == BinaID) : null;
            if (tarih == null)
            {
                tarih = db.Binalars.AsNoTracking().FirstOrDefault(x => x.BinaID == BinaID);
            }
            DateTime Lisans = Convert.ToDateTime(tarih.SozlesmeBitisTarihi);
            DateTime Bugun = DateTime.Now.Date;
            // Tarihleri çıkararak farkı hesapla

            ViewBag.LisansTarih = tarih.SozlesmeBitisTarihi.Value.ToString("dd/MM/yyyy");

            // Lisans süresi ile bugünkü tarih arasındaki farkı hesapla
            TimeSpan fark = Lisans - Bugun;

            // Toplam süre 365 gün, bu yüzden kalan gün sayısını hesapla
            int kalanGun = fark.Days;

            // Eğer kalan gün 365'i geçerse, minimum 0 olacak şekilde ayarlanır
            if (kalanGun < 0)
            {
                kalanGun = 0;
            }

            // Progress bar'a kalan gün sayısını ve doluluk oranını gönder
            ViewBag.KalanGun = kalanGun;
            double percent = (kalanGun / 365.0) * 100;


            ViewBag.Percent = Math.Round(percent);

            var duyurular = System.Web.HttpRuntime.Cache["Duyurular_Aktif"] as System.Collections.Generic.List<ApartmanAidatTakip.Models.Duyurular>;
            if (duyurular == null)
            {
                duyurular = db.Duyurulars.AsNoTracking().Where(x => x.Durum == "A").OrderByDescending(x => x.ID).ToList();
                System.Web.HttpRuntime.Cache.Insert("Duyurular_Aktif", duyurular, null,
                    DateTime.Now.AddMinutes(5), System.Web.Caching.Cache.NoSlidingExpiration);
            }
            ViewBag.Duyurular = duyurular;

        }
        public void DonemEklendiMi()
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int Yil = DateTime.Now.Year;
            int Ay = DateTime.Now.Month;
            var donemeklendimi = db.Kasas.Where(x => x.BinaID == BinaID && x.KasaYil == Yil && x.AyKodu == Ay).FirstOrDefault();
            if (donemeklendimi == null)
            {
                ViewBag.DonemSorgu = false;
                Session["DonemSorgu"] = "1";
            }
            else
            {
                ViewBag.DonemSorgu = true;
                Session["DonemSorgu"] = "1";
            }
        }
        public ActionResult Login()
        {
            DateTime simdi = DateTime.Now.Date;
            ViewBag.Binalar = db.Binalars.Where(x => x.SozlesmeBitisTarihi >= simdi && x.Durum == "A").OrderBy(x => x.BinaKullaniciAdi).ToList();
            return View();
        }

        [HttpPost]
        public ActionResult Login(string Parola, int? BinaID, string KullaniciAdi, bool? remember)
        {
            string ipKey = Request.UserHostAddress ?? "unknown";
            int kalanKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            if (kalanKilit > 0)
            {
                ViewBag.Uyari = LoginRateLimiter.KilitMesaji(kalanKilit);
                DateTime kilitSimdi = DateTime.Now.Date;
                ViewBag.Binalar = db.Binalars.Where(x => x.SozlesmeBitisTarihi >= kilitSimdi && x.Durum == "A").OrderBy(x => x.BinaKullaniciAdi).ToList();
                return View();
            }

            string temizAd = (KullaniciAdi ?? "").Trim();
            string p = Crypto.Hash(Parola ?? "", "MD5");

            // Çoklu bina desteği: Kullanıcı adı + parola ile aktif yönetici/kullanıcıyı bul (süper admin hariç)
            var kullanici = db.Kullanicilars.FirstOrDefault(x =>
                x.KullaniciAdi == temizAd && x.Parola == p && x.Durum == "A" && x.Yetki != "1");

            if (kullanici != null)
            {
                // İsteğe bağlı olarak formdan BinaID geldiyse yetkisi var mı kontrol et
                DateTime simdi = DateTime.Now.Date;
                var yetkiliBinalar = YetkiliBinalariGetir(kullanici.KullaniciID, simdi);

                if (yetkiliBinalar.Count == 0 || (BinaID.HasValue && !yetkiliBinalar.Any(b => b.BinaID == BinaID.Value)))
                {
                    LoginRateLimiter.HataKaydet(ipKey);
                    ViewBag.Uyari = yetkiliBinalar.Count == 0
                        ? "Aktif veya sözleşmesi geçerli bir binanız bulunmamaktadır."
                        : "Bu binaya giriş yetkiniz bulunmamaktadır.";
                    ViewBag.Binalar = db.Binalars.Where(x => x.SozlesmeBitisTarihi >= simdi && x.Durum == "A").OrderBy(x => x.BinaKullaniciAdi).ToList();
                    return View();
                }

                LoginRateLimiter.Sifirla(ipKey);
                // İki adımlı doğrulama aktif mi? (Google Authenticator)
                bool ikiAdimAktif = db.Database.SqlQuery<bool>(
                    "SELECT ISNULL(TwoFactorEnabled, 0) FROM Kullanicilar WHERE KullaniciID = @p0",
                    kullanici.KullaniciID).FirstOrDefault();

                if (ikiAdimAktif)
                {
                    // Parola doğru; henüz oturum açmıyoruz. Kod doğrulama ekranına yönlendiriyoruz.
                    Session["Pending2FA_KullaniciID"] = kullanici.KullaniciID;
                    Session["Pending2FA_Remember"] = (remember != null);
                    Session["Pending2FA_BinaID"] = BinaID;
                    return RedirectToAction("LoginDogrula", "AnaSayfa");
                }

                return OturumuYonlendir(kullanici, BinaID, remember != null);
            }
            else
            {
                LoginRateLimiter.HataKaydet(ipKey);
                int yeniKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
                ViewBag.Uyari = yeniKilit > 0
                    ? LoginRateLimiter.KilitMesaji(yeniKilit)
                    : "Kullanıcı Adı veya Şifre yanlış";
                DateTime simdi = DateTime.Now.Date;
                ViewBag.Binalar = db.Binalars.Where(x => x.SozlesmeBitisTarihi >= simdi && x.Durum == "A").OrderBy(x => x.BinaKullaniciAdi).ToList();

                return View();
            }

        }

        private List<Binalar> YetkiliBinalariGetir(int kullaniciId, DateTime tarih)
        {
            return (from kb in db.KullaniciBinalars
                    join b in db.Binalars on kb.BinaID equals b.BinaID
                    where kb.KullaniciID == kullaniciId
                          && kb.Durum == "A"
                          && b.Durum == "A"
                          && b.SozlesmeBitisTarihi >= tarih
                    orderby kb.VarsayilanMi descending, b.BinaAdi
                    select b).ToList();
        }

        private ActionResult OturumuYonlendir(Kullanicilar kullanici, int? tercihBinaId, bool remember)
        {
            var yetkiliBinalar = YetkiliBinalariGetir(kullanici.KullaniciID, DateTime.Now.Date);
            if (yetkiliBinalar.Count == 0)
            {
                ViewBag.Uyari = "Aktif veya sözleşmesi geçerli bir binanız bulunmamaktadır.";
                ViewBag.Binalar = db.Binalars.Where(x => x.SozlesmeBitisTarihi >= DateTime.Now.Date && x.Durum == "A").OrderBy(x => x.BinaKullaniciAdi).ToList();
                return View("Login");
            }

            if (tercihBinaId.HasValue)
            {
                var secilen = yetkiliBinalar.FirstOrDefault(b => b.BinaID == tercihBinaId.Value);
                if (secilen != null)
                {
                    GirisCereziOlustur(kullanici, secilen, remember);
                    return RedirectToAction("Index", "AnaSayfa");
                }
            }

            if (yetkiliBinalar.Count == 1)
            {
                GirisCereziOlustur(kullanici, yetkiliBinalar[0], remember);
                return RedirectToAction("Index", "AnaSayfa");
            }

            Session["BinaSec_KullaniciID"] = kullanici.KullaniciID;
            Session["BinaSec_Remember"] = remember;
            return RedirectToAction("BinaSec", "AnaSayfa");
        }

        // Başarılı giriş sonrası kullanıcı çerezini oluşturur (normal giriş, 2FA ve bina değiştirme ortak kullanır).
        private void GirisCereziOlustur(Kullanicilar k, Binalar b, bool remember)
        {
            string kullaniciIdStr = k.KullaniciID.ToString();
            string binaIdStr = b.BinaID.ToString();
            string adSoyadStr = k.AdSoyad ?? "";
            string kullaniciAdiStr = k.KullaniciAdi ?? "";
            string binaAdiStr = b.BinaAdi ?? "";
            string binaAdresStr = b.Adres ?? "";
            string parolaStr = k.Parola ?? "";
            string lisansTarihStr = b.SozlesmeBitisTarihi.HasValue ? b.SozlesmeBitisTarihi.Value.ToString("dd/MM/yyyy") : "";

            HttpCookie userCookie = new HttpCookie("KullaniciBilgileri");
            userCookie.Values["KullaniciID"] = kullaniciIdStr;
            userCookie.Values["AdSoyad"] = HttpUtility.UrlEncode(adSoyadStr);
            userCookie.Values["KullaniciAdi"] = HttpUtility.UrlEncode(kullaniciAdiStr);
            userCookie.Values["BinaID"] = binaIdStr;
            userCookie.Values["BinaAdi"] = HttpUtility.UrlEncode(binaAdiStr);
            userCookie.Values["BinaAdres"] = HttpUtility.UrlEncode(binaAdresStr);
            userCookie.Values["Parola"] = HttpUtility.UrlEncode(parolaStr);
            userCookie.Values["LisansTarih"] = HttpUtility.UrlEncode(lisansTarihStr);
            userCookie.Values["Sig"] = CookieSecurityHelper.ImzaOlustur(kullaniciIdStr, binaIdStr, kullaniciAdiStr, parolaStr);

            userCookie.HttpOnly = true;
            userCookie.Expires = remember ? DateTime.Now.AddDays(365) : DateTime.Now.AddDays(1);

            Response.Cookies.Add(userCookie);
        }

        public ActionResult BinaSec()
        {
            if (Session["BinaSec_KullaniciID"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            int kullaniciId = Convert.ToInt32(Session["BinaSec_KullaniciID"]);
            var binalar = YetkiliBinalariGetir(kullaniciId, DateTime.Now.Date);
            if (binalar.Count == 0)
            {
                Session.Remove("BinaSec_KullaniciID");
                Session.Remove("BinaSec_Remember");
                return RedirectToAction("Login", "AnaSayfa");
            }

            ViewBag.YetkiliBinalar = binalar;
            return View();
        }

        [HttpPost]
        public ActionResult BinaSec(int binaId)
        {
            if (Session["BinaSec_KullaniciID"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            int kullaniciId = Convert.ToInt32(Session["BinaSec_KullaniciID"]);
            bool remember = Session["BinaSec_Remember"] != null && (bool)Session["BinaSec_Remember"];

            var kullanici = db.Kullanicilars.FirstOrDefault(x => x.KullaniciID == kullaniciId && x.Durum == "A");
            var secilenBina = YetkiliBinalariGetir(kullaniciId, DateTime.Now.Date).FirstOrDefault(b => b.BinaID == binaId);

            if (kullanici == null || secilenBina == null)
            {
                ViewBag.Uyari = "Seçilen binaya erişim yetkiniz bulunmamaktadır.";
                ViewBag.YetkiliBinalar = YetkiliBinalariGetir(kullaniciId, DateTime.Now.Date);
                return View();
            }

            GirisCereziOlustur(kullanici, secilenBina, remember);
            Session.Remove("BinaSec_KullaniciID");
            Session.Remove("BinaSec_Remember");
            return RedirectToAction("Index", "AnaSayfa");
        }

        public ActionResult BinaDegistir(int binaId)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int kullaniciId;
            if (userCookie == null || !CookieSecurityHelper.ImzaDogrula(userCookie) ||
                !int.TryParse(userCookie.Values["KullaniciID"], out kullaniciId))
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            var kullanici = db.Kullanicilars.FirstOrDefault(x => x.KullaniciID == kullaniciId && x.Durum == "A");
            var hedefBina = YetkiliBinalariGetir(kullaniciId, DateTime.Now.Date).FirstOrDefault(b => b.BinaID == binaId);
            if (kullanici == null || hedefBina == null)
            {
                TempData["Hata"] = "Bu binaya geçiş yetkiniz bulunmamaktadır.";
                return RedirectToAction("Index", "AnaSayfa");
            }

            bool uzunOturum = userCookie.Expires > DateTime.Now.AddDays(2);
            GirisCereziOlustur(kullanici, hedefBina, uzunOturum);

            if (Request.UrlReferrer != null && !string.IsNullOrEmpty(Request.UrlReferrer.PathAndQuery))
            {
                return Redirect(Request.UrlReferrer.PathAndQuery);
            }
            return RedirectToAction("Index", "AnaSayfa");
        }

        // 2FA aktif kullanıcılar için kod giriş ekranı.
        public ActionResult LoginDogrula()
        {
            if (Session["Pending2FA_KullaniciID"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            return View();
        }

        [HttpPost]
        public ActionResult LoginDogrula(string kod)
        {
            if (Session["Pending2FA_KullaniciID"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            string ipKey = Request.UserHostAddress ?? "unknown";
            int kalanKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            if (kalanKilit > 0)
            {
                ViewBag.Uyari = LoginRateLimiter.KilitMesaji(kalanKilit);
                return View();
            }

            int kullaniciID = Convert.ToInt32(Session["Pending2FA_KullaniciID"]);
            bool remember = Session["Pending2FA_Remember"] != null && (bool)Session["Pending2FA_Remember"];

            string secret = db.Database.SqlQuery<string>(
                "SELECT TwoFactorSecret FROM Kullanicilar WHERE KullaniciID = @p0",
                kullaniciID).FirstOrDefault();

            // Önce Authenticator kodu, olmadıysa tek kullanımlık yedek kod denenir.
            bool dogru = TwoFactorHelper.ValidateCode(secret, kod);
            if (!dogru)
            {
                dogru = YedekKoduTuket(kullaniciID, kod);
            }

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

            // Kod doğru: kullanıcıyı yeniden çekip çoklu bina akışına yönlendir.
            var kullanici = db.Kullanicilars.FirstOrDefault(x => x.KullaniciID == kullaniciID && x.Durum == "A");
            int? tercihBinaId = Session["Pending2FA_BinaID"] as int?;

            Session.Remove("Pending2FA_KullaniciID");
            Session.Remove("Pending2FA_Remember");
            Session.Remove("Pending2FA_BinaID");

            if (kullanici == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            return OturumuYonlendir(kullanici, tercihBinaId, remember);
        }

        // --- ŞİFREMİ UNUTTUM (self-servis, 2FA ile kimlik doğrulamalı) ---
        public ActionResult SifremiUnuttum()
        {
            DateTime simdi = DateTime.Now.Date;
            ViewBag.Binalar = db.Binalars.Where(x => x.SozlesmeBitisTarihi >= simdi && x.Durum == "A").OrderBy(x => x.BinaKullaniciAdi).ToList();
            return View();
        }

        [HttpPost]
        public ActionResult SifremiUnuttum(int? BinaID, string KullaniciAdi)
        {
            var a = db.KullanicilarViews.FirstOrDefault(x => x.KullaniciAdi == KullaniciAdi && x.BinaID == BinaID && x.KullaniciDurumu == "A");
            if (a != null)
            {
                bool ikiAdimAktif = db.Database.SqlQuery<bool>(
                    "SELECT ISNULL(TwoFactorEnabled, 0) FROM Kullanicilar WHERE KullaniciID = @p0",
                    a.KullaniciID).FirstOrDefault();

                if (ikiAdimAktif)
                {
                    // Kimlik, bir sonraki adımda Authenticator kodu / yedek kod ile doğrulanacak.
                    Session["Reset_KullaniciID"] = a.KullaniciID;
                    return RedirectToAction("SifreYenile", "AnaSayfa");
                }

                ViewBag.Uyari = "Bu hesapta iki adımlı doğrulama aktif olmadığı için kendiniz şifre sıfırlayamazsınız. Lütfen sistem yöneticinize başvurun.";
            }
            else
            {
                ViewBag.Uyari = "Kullanıcı adı veya bina hatalı.";
            }

            DateTime simdi = DateTime.Now.Date;
            ViewBag.Binalar = db.Binalars.Where(x => x.SozlesmeBitisTarihi >= simdi && x.Durum == "A").OrderBy(x => x.BinaKullaniciAdi).ToList();
            return View();
        }

        public ActionResult SifreYenile()
        {
            if (Session["Reset_KullaniciID"] == null)
            {
                return RedirectToAction("SifremiUnuttum", "AnaSayfa");
            }
            return View();
        }

        [HttpPost]
        public ActionResult SifreYenile(string kod, string Parola, string Parola2)
        {
            if (Session["Reset_KullaniciID"] == null)
            {
                return RedirectToAction("SifremiUnuttum", "AnaSayfa");
            }

            int kullaniciID = Convert.ToInt32(Session["Reset_KullaniciID"]);

            // Önce parolaları kontrol et (yanlışsa yedek kodu boşuna tüketmemek için).
            if (string.IsNullOrWhiteSpace(Parola) || Parola != Parola2)
            {
                ViewBag.Uyari = "Şifreler boş olamaz ve birbiriyle uyuşmalıdır.";
                return View();
            }

            // Kimlik doğrulama: önce Authenticator kodu, olmadıysa yedek kod (tek kullanımlık).
            string secret = db.Database.SqlQuery<string>(
                "SELECT TwoFactorSecret FROM Kullanicilar WHERE KullaniciID = @p0",
                kullaniciID).FirstOrDefault();

            bool dogru = TwoFactorHelper.ValidateCode(secret, kod);
            if (!dogru)
            {
                dogru = YedekKoduTuket(kullaniciID, kod);
            }

            if (!dogru)
            {
                ViewBag.Uyari = "Doğrulama kodu hatalı veya süresi dolmuş. Lütfen tekrar deneyin.";
                return View();
            }

            var k = db.Kullanicilars.FirstOrDefault(x => x.KullaniciID == kullaniciID);
            if (k == null)
            {
                Session.Remove("Reset_KullaniciID");
                return RedirectToAction("Login", "AnaSayfa");
            }

            k.Parola = Crypto.Hash(Parola, "MD5");
            db.SaveChanges();

            db.Hareketlers.Add(new Hareketler()
            {
                BinaID = k.BinaID ?? 0,
                KullaniciID = kullaniciID,
                OlayAciklama = "Kullanıcı iki adımlı doğrulama ile şifresini sıfırladı",
                Tarih = DateTime.Now,
                Tur = "Güncelleme",
            });
            db.SaveChanges();

            Session.Remove("Reset_KullaniciID");
            TempData["Basarili"] = "Şifreniz başarıyla güncellendi. Yeni şifrenizle giriş yapabilirsiniz.";
            return RedirectToAction("Login", "AnaSayfa");
        }

        // Girilen kod bir yedek koda uyuyorsa onu tüketir (bir daha kullanılamaz) ve true döner.
        private bool YedekKoduTuket(int kullaniciID, string kod)
        {
            string kodlar = db.Database.SqlQuery<string>(
                "SELECT TwoFactorRecoveryCodes FROM Kullanicilar WHERE KullaniciID = @p0",
                kullaniciID).FirstOrDefault();

            if (string.IsNullOrEmpty(kodlar))
                return false;

            var hashListesi = kodlar.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            string girilenHash = TwoFactorHelper.HashRecoveryCode(kod);

            if (!hashListesi.Contains(girilenHash))
                return false;

            hashListesi.Remove(girilenHash); // tek kullanımlık: listeden çıkar
            string yeni = string.Join(";", hashListesi);
            object yeniParam = string.IsNullOrEmpty(yeni) ? (object)DBNull.Value : yeni;

            db.Database.ExecuteSqlCommand(
                "UPDATE Kullanicilar SET TwoFactorRecoveryCodes = @p0 WHERE KullaniciID = @p1",
                yeniParam, kullaniciID);

            return true;
        }

        public class MakbuzGrupModel
        {
            public int MakbuzID { get; set; }
            public int MakbuzNo { get; set; }
            public int DaireNo { get; set; }
            public DateTime? Tarih { get; set; }
            public decimal Toplam { get; set; }
            public bool VarAidat { get; set; }
            public bool VarEk { get; set; }
        }

        public ActionResult Index()
        {
            // --- 1. GİRİŞ KONTROLLERİ ---
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            // AsNoTracking ile sadece okuma (HIZLI)
            var aktifmi = db.KullanicilarViews.AsNoTracking().FirstOrDefault(x => x.KullaniciID == KullaniciID);

            Session["Aktif"] = "Anasayfa";
            Sabit();
            Session["DaireID"] = "0";

            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            DateTime nowtime = DateTime.Now;
            DateTime licence = DateTime.Parse(userCookie.Values["LisansTarih"]);

            if (licence < nowtime)
            {
                return RedirectToAction("Logout", "AnaSayfa");
            }

            // --- 2. TARİH DEĞİŞKENLERİ ---
            int currentYear = DateTime.Now.Year;
            int currentMonth = DateTime.Now.Month;
            int previousMonth = (currentMonth == 1) ? 12 : currentMonth - 1;
            int previousYear = (currentMonth == 1) ? currentYear - 1 : currentYear;

            // --- 2.5 PARMAK İZİ TABANLI CACHE KONTROLÜ ---
            string parmakIzi = BinaCacheHelper.ParmakIziGetir(db, BinaID);
            string cacheKey = string.Format("AnaSayfaOzet_{0}_{1}_{2}", BinaID, currentYear, currentMonth);
            var cachedOzet = System.Web.HttpRuntime.Cache[cacheKey] as AnaSayfaOzetCache;
            if (cachedOzet != null && cachedOzet.ParmakIzi == parmakIzi)
            {
                OzetViewBagDoldur(cachedOzet);
                return View();
            }

            // --- 3. BU AYIN VERİLERİ (RAM DOSTU - AsNoTracking) ---
            var buAyGiderListesi = db.GiderViews.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTarih.Value.Year == currentYear && x.GiderTarih.Value.Month == currentMonth)
                .OrderByDescending(x => x.GiderID).ToList();

            // Mevcut bu satırın ALTINA ekle:
            var buAyMakbuzSatirListesi = db.MakbuzSatirViews.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.MakbuzSatirDurum == "A"
                         && x.MakbuzTarihi.Value.Year == currentYear
                         && x.MakbuzTarihi.Value.Month == currentMonth)
                .OrderByDescending(x => x.MakbuzID)
                .ToList();

            // MakbuzID bazında grupla
            var grupluMakbuzlar = buAyMakbuzSatirListesi
            .GroupBy(x => x.MakbuzID)
            .Select(g => new MakbuzGrupModel
            {
                MakbuzID = g.Key ?? 0,
                MakbuzNo = g.First().MakbuzNo ?? 0,
                DaireNo = g.First().DaireNo ?? 0,
                Tarih = g.First().MakbuzTarihi,
                Toplam = g.Sum(x => x.Tutar ?? 0),
                VarAidat = g.Any(x => x.EkMiAidatMi == "A"),
                VarEk = g.Any(x => x.EkMiAidatMi == "E")
            })
            .OrderByDescending(x => x.MakbuzID)
            .ToList();

            ViewBag.MakbuzSatirlar = grupluMakbuzlar;


            var buAyTahsilatListesi = db.Tahsilats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih.Value.Year == currentYear && x.TahsilatTarih.Value.Month == currentMonth)
                .OrderByDescending(x => x.TahsilatID).ToList();

            // --- 4. HESAPLAMALAR ---
            decimal aygider = buAyGiderListesi.Sum(x => x.GiderTutar) ?? 0;
            decimal makbuzgelir = buAyMakbuzSatirListesi.Sum(x => x.Tutar ?? 0);
            decimal tahsilatgelir = buAyTahsilatListesi.Sum(x => x.TahsilatTutar) ?? 0;

            ViewBag.aygelir = makbuzgelir + tahsilatgelir;
            ViewBag.aygider = aygider;
            ViewBag.Giderler = buAyGiderListesi.ToList(); // Ekrana sadece son 10 taneyi bas, hepsini değil
            ViewBag.Tahsilatlar = buAyTahsilatListesi.ToList();

            // TOPLAM ALACAK (HIZLI COUNT)
            // Tüm daireleri çekmeye gerek yok, sadece borcu topla
            decimal toplamBorc = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID).Sum(x => (decimal?)x.Borc) ?? 0;
            ViewBag.alacak = toplamBorc;
            ViewBag.ToplamAlacak = toplamBorc;

            // --- 5. YILLIK HESAPLAMALAR (OPTIMIZE EDİLDİ) ---
            // Join kullanarak tek sorguda çekiyoruz (N+1 engellendi)

            decimal yilMakbuz = (from ms in db.MakbuzSatirs
                                 join m in db.Makbuzs on ms.MakbuzID equals m.MakbuzID
                                 where m.BinaID == BinaID && m.Durum == "A" && m.MakbuzTarihi.Value.Year == currentYear
                                 select ms.Tutar).Sum() ?? 0;

            decimal yilTahsilatDemirbas = db.Tahsilats.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih.Value.Year == currentYear && x.DemirbasMi == true).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;
            decimal yilTahsilatAidat = db.Tahsilats.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih.Value.Year == currentYear && x.DemirbasMi == false).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;
            decimal yilGider = db.Giders.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTarih.Value.Year == currentYear).Sum(x => (decimal?)x.GiderTutar) ?? 0;

            ViewBag.ToplamGelir = yilMakbuz + yilTahsilatDemirbas + yilTahsilatAidat;
            ViewBag.ToplamGider = yilGider;

            // --- 6. KASA HESABI (FİNAL DÜZELTME - DEVİR KONTROLLÜ VE AYRIŞTIRMALI) ---
            var acilis = db.AcilisBakiyes.AsNoTracking().FirstOrDefault(x => x.BinaID == BinaID);
            decimal acilisbakiye = acilis?.ToplamTutar ?? 0;
            decimal ekacilis = acilis?.EkTutar ?? 0;

            // Bu aya ait (Örn: Ocak 2026) kapatılmış kasa var mı?
            var son_kasa = db.Kasas.AsNoTracking().FirstOrDefault(x => x.KasaYil == currentYear && x.AyKodu == currentMonth && x.BinaID == BinaID);

            if (son_kasa != null)
            {
                // Bu ayın kasası zaten kapatılmış.
                // NOT: MakbuzView üzerinden detay (E/A) gelmediği için burada da makbuz detayına inmemiz lazım.
                // Ancak pratiklik açısından, son kasa kapandıysa üzerine eklenen makbuzları detaylı sorgulayalım:

                var buAyEkMakbuzTutar = (from ms in db.MakbuzSatirs
                                         join m in db.Makbuzs on ms.MakbuzID equals m.MakbuzID
                                         where m.BinaID == BinaID && m.Durum == "A"
                                         && m.MakbuzTarihi.Value.Year == currentYear
                                         && m.MakbuzTarihi.Value.Month == currentMonth
                                         && ms.EkMiAidatMi == "E"
                                         select ms.Tutar).Sum() ?? 0;

                decimal demirbasgider = buAyGiderListesi.Where(x => x.GiderTuruID == 6).Sum(x => x.GiderTutar) ?? 0;

                ViewBag.Kasa = (son_kasa.KasaToplam + makbuzgelir + tahsilatgelir) - aygider;

                // DÜZELTME: Ek Bakiyeye "buAyEkMakbuzTutar" eklendi
                ViewBag.EkBakiye = (buAyTahsilatListesi.Where(x => x.DemirbasMi == true).Sum(x => x.TahsilatTutar) + buAyEkMakbuzTutar + son_kasa.KasaEk) - demirbasgider;

                ViewBag.AidatBakiye = (decimal)ViewBag.Kasa - (decimal)ViewBag.EkBakiye;
            }
            else
            {
                // Bu ayın kasası yok. Geçmişteki EN SON kasayı bul.
                var bironcekikasa = db.Kasas.AsNoTracking()
                    .Where(x => x.BinaID == BinaID)
                    .OrderByDescending(x => x.KasaYil)
                    .ThenByDescending(x => x.AyKodu)
                    .FirstOrDefault();

                if (bironcekikasa == null)
                {
                    // HİÇ KASA YOKSA: Her şeyi baştan sona topla.
                    decimal tummakbuz = (from ms in db.MakbuzSatirs
                                         join m in db.Makbuzs on ms.MakbuzID equals m.MakbuzID
                                         where m.BinaID == BinaID && m.Durum == "A"
                                         select ms.Tutar).Sum() ?? 0;

                    // Burada değişken ismin tumtahsilatEk kalmış ama sorgu MakbuzSatir'dan yapılıyor, DOĞRU.
                    decimal tumMakbuzEk = (from ms in db.MakbuzSatirs
                                           join m in db.Makbuzs on ms.MakbuzID equals m.MakbuzID
                                           where m.BinaID == BinaID && m.Durum == "A" && ms.EkMiAidatMi == "E"
                                           select ms.Tutar).Sum() ?? 0;

                    decimal gider2 = db.Giders.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;

                    var tumTahsilatlar = db.Tahsilats.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A").Select(x => new { x.TahsilatTutar, x.DemirbasMi }).ToList();
                    decimal tahsilat3 = tumTahsilatlar.Where(x => x.DemirbasMi == true).Sum(x => x.TahsilatTutar) ?? 0;
                    decimal aidattahsilat = tumTahsilatlar.Where(x => x.DemirbasMi == false).Sum(x => x.TahsilatTutar) ?? 0;
                    decimal demirbasgider = db.Giders.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTuruID == 6).Sum(x => (decimal?)x.GiderTutar) ?? 0;

                    ViewBag.Kasa = (acilisbakiye + tummakbuz + tahsilat3 + aidattahsilat) - gider2;
                    // DÜZELTME: tumtahsilatEk (aslında makbuz ek) mantığı doğruydu, isim karmaşası vardı, kontrol edildi.
                    ViewBag.EkBakiye = (tahsilat3 + ekacilis + tumMakbuzEk) - demirbasgider;
                    ViewBag.AidatBakiye = (decimal)ViewBag.Kasa - (decimal)ViewBag.EkBakiye;
                }
                else
                {
                    // --- KRİTİK DÜZELTME BURADA ---
                    int sonKasaYil = bironcekikasa.KasaYil ?? 0;
                    int sonKasaAy = bironcekikasa.AyKodu ?? 0;

                    bool hemenOncekiAyMi = (currentYear == sonKasaYil && currentMonth - 1 == sonKasaAy) || (currentYear == sonKasaYil + 1 && currentMonth == 1 && sonKasaAy == 12);

                    // 1. MAKBUZLAR (ARTIK DETAYLI ÇEKİYORUZ)
                    // Select kısmına 'ms.EkMiAidatMi' eklendi.
                    var makbuzSorgu = from ms in db.MakbuzSatirs
                                      join m in db.Makbuzs on ms.MakbuzID equals m.MakbuzID
                                      where m.BinaID == BinaID && m.Durum == "A"
                                      select new { m.MakbuzTarihi, ms.Tutar, ms.EkMiAidatMi };

                    decimal araDonemMakbuzToplam = 0;
                    decimal araDonemMakbuzEk = 0; // Demirbaş Makbuzları için yeni değişken

                    // Sorguyu listeye çekip RAM'de işlem yapalım (LINQ to SQL karmaşasını önlemek için)
                    // Tarih filtresini önce uyguluyoruz
                    var filtrelenmisMakbuzlar = hemenOncekiAyMi
                        ? makbuzSorgu.Where(x => x.MakbuzTarihi.Value.Year > sonKasaYil || (x.MakbuzTarihi.Value.Year == sonKasaYil && x.MakbuzTarihi.Value.Month >= sonKasaAy)).ToList()
                        : makbuzSorgu.Where(x => x.MakbuzTarihi.Value.Year > sonKasaYil || (x.MakbuzTarihi.Value.Year == sonKasaYil && x.MakbuzTarihi.Value.Month > sonKasaAy)).ToList();

                    // Şimdi Ayrıştırıyoruz
                    araDonemMakbuzToplam = filtrelenmisMakbuzlar.Sum(x => (decimal?)x.Tutar) ?? 0;
                    araDonemMakbuzEk = filtrelenmisMakbuzlar.Where(x => x.EkMiAidatMi == "E").Sum(x => (decimal?)x.Tutar) ?? 0;

                    // 2. GİDERLER
                    var giderQuery = db.GiderViews.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A");
                    List<GiderView> araDonemGiderListesi;

                    if (hemenOncekiAyMi)
                        araDonemGiderListesi = giderQuery.Where(x => x.GiderTarih.Value.Year > sonKasaYil || (x.GiderTarih.Value.Year == sonKasaYil && x.GiderTarih.Value.Month >= sonKasaAy)).ToList();
                    else
                        araDonemGiderListesi = giderQuery.Where(x => x.GiderTarih.Value.Year > sonKasaYil || (x.GiderTarih.Value.Year == sonKasaYil && x.GiderTarih.Value.Month > sonKasaAy)).ToList();

                    decimal araDonemGiderToplam = araDonemGiderListesi.Sum(x => x.GiderTutar) ?? 0;
                    decimal araDonemDemirbasGider = araDonemGiderListesi.Where(x => x.GiderTuruID == 6).Sum(x => x.GiderTutar) ?? 0;

                    // 3. TAHSİLATLAR
                    var tahsilatQuery = db.Tahsilats.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A");
                    List<Tahsilat> araDonemTahsilatListesi;

                    if (hemenOncekiAyMi)
                        araDonemTahsilatListesi = tahsilatQuery.Where(x => x.TahsilatTarih.Value.Year > sonKasaYil || (x.TahsilatTarih.Value.Year == sonKasaYil && x.TahsilatTarih.Value.Month >= sonKasaAy)).ToList();
                    else
                        araDonemTahsilatListesi = tahsilatQuery.Where(x => x.TahsilatTarih.Value.Year > sonKasaYil || (x.TahsilatTarih.Value.Year == sonKasaYil && x.TahsilatTarih.Value.Month > sonKasaAy)).ToList();

                    decimal araDonemTahsilatToplam = araDonemTahsilatListesi.Sum(x => x.TahsilatTutar) ?? 0;
                    decimal araDonemDemirbasTahsilat = araDonemTahsilatListesi.Where(x => x.DemirbasMi == true).Sum(x => x.TahsilatTutar) ?? 0;

                    // HESAPLAMA (DÜZELTİLDİ)
                    ViewBag.Kasa = (bironcekikasa.KasaToplam + araDonemMakbuzToplam + araDonemTahsilatToplam) - araDonemGiderToplam;

                    // BURAYA DİKKAT: araDonemMakbuzEk eklendi!
                    ViewBag.EkBakiye = (bironcekikasa.KasaEk + araDonemDemirbasTahsilat + araDonemMakbuzEk) - araDonemDemirbasGider;

                    ViewBag.AidatBakiye = (decimal)ViewBag.Kasa - (decimal)ViewBag.EkBakiye;
                }
            }

            // --- 7. DEĞİŞİM GRAFİKLERİ (AsNoTracking ile) ---
            // Tek tek Sum çekmek yerine hızlıca hallediyoruz.
            decimal eskimakbuz = db.Makbuzs.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A" && x.MakbuzTarihi.Value.Month == previousMonth && x.MakbuzTarihi.Value.Year == previousYear).Sum(x => (decimal?)x.MabuzTutar) ?? 0;
            decimal eskitahsilat = db.Tahsilats.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih.Value.Month == previousMonth && x.TahsilatTarih.Value.Year == previousYear).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;
            decimal eskigider = db.Giders.AsNoTracking().Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTarih.Value.Month == previousMonth && x.GiderTarih.Value.Year == previousYear).Sum(x => (decimal?)x.GiderTutar) ?? 0;

            decimal eskigelir = eskimakbuz + eskitahsilat;
            decimal yenigelir = makbuzgelir + tahsilatgelir;
            decimal yenigider = aygider;

            // Yüzde hesapları aynı kalıyor...
            decimal yuzdeDegisim;
            if (eskigelir == 0) yuzdeDegisim = (yenigelir > 0) ? 100 : 0;
            else yuzdeDegisim = Math.Round(((yenigelir - eskigelir) / eskigelir) * 100, 2);

            ViewBag.Degisim = yuzdeDegisim < 0 ? 0 : 1;
            ViewBag.DegisimTutar = Math.Abs(yuzdeDegisim);

            decimal gideryuzdedegisim;
            if (eskigider == 0) gideryuzdedegisim = (yenigider > 0) ? 100 : 0;
            else gideryuzdedegisim = Math.Round(((yenigider - eskigider) / eskigider) * 100, 2);

            ViewBag.GiderDegisim = gideryuzdedegisim < 0 ? 0 : 1;
            ViewBag.GiderDegisimTutar = Math.Abs(gideryuzdedegisim);

            decimal kasadegisim = yuzdeDegisim - gideryuzdedegisim;
            ViewBag.KasaDegisim = kasadegisim < 0 ? 0 : 1;
            ViewBag.KasaDegisimTutar = Math.Abs(kasadegisim);

            // --- BORÇLU DAİRE SAYISI (HIZLI COUNT) ---
            // Tüm daireleri çekip RAM'e atmak yerine, sadece Borc kolonunu sorguluyoruz.
            var borclar = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID).Select(x => x.Borc).ToList();

            ViewBag.BorcuOlmayanlar = borclar.Count(x => x <= 0);
            ViewBag.BorcuOlanlar = borclar.Count(x => x > 0);

            var yeniCache = new AnaSayfaOzetCache
            {
                ParmakIzi = parmakIzi,
                MakbuzSatirlar = grupluMakbuzlar,
                AyGelir = makbuzgelir + tahsilatgelir,
                AyGider = aygider,
                Giderler = ViewBag.Giderler as List<GiderView>,
                Tahsilatlar = ViewBag.Tahsilatlar as List<Tahsilat>,
                Alacak = toplamBorc,
                ToplamAlacak = toplamBorc,
                ToplamGelir = ViewBag.ToplamGelir,
                ToplamGider = ViewBag.ToplamGider,
                Kasa = ViewBag.Kasa,
                EkBakiye = ViewBag.EkBakiye,
                AidatBakiye = ViewBag.AidatBakiye,
                Degisim = ViewBag.Degisim,
                DegisimTutar = ViewBag.DegisimTutar,
                GiderDegisim = ViewBag.GiderDegisim,
                GiderDegisimTutar = ViewBag.GiderDegisimTutar,
                KasaDegisim = ViewBag.KasaDegisim,
                KasaDegisimTutar = ViewBag.KasaDegisimTutar,
                BorcuOlmayanlar = ViewBag.BorcuOlmayanlar,
                BorcuOlanlar = ViewBag.BorcuOlanlar
            };
            System.Web.HttpRuntime.Cache.Insert(
                cacheKey,
                yeniCache,
                null,
                System.Web.Caching.Cache.NoAbsoluteExpiration,
                System.Web.Caching.Cache.NoSlidingExpiration);

            return View();
        }

        private class AnaSayfaOzetCache
        {
            public string ParmakIzi { get; set; }
            public List<MakbuzGrupModel> MakbuzSatirlar { get; set; }
            public decimal AyGelir { get; set; }
            public decimal AyGider { get; set; }
            public List<GiderView> Giderler { get; set; }
            public List<Tahsilat> Tahsilatlar { get; set; }
            public decimal Alacak { get; set; }
            public decimal ToplamAlacak { get; set; }
            public decimal ToplamGelir { get; set; }
            public decimal ToplamGider { get; set; }
            public decimal? Kasa { get; set; }
            public decimal? EkBakiye { get; set; }
            public decimal? AidatBakiye { get; set; }
            public int Degisim { get; set; }
            public decimal DegisimTutar { get; set; }
            public int GiderDegisim { get; set; }
            public decimal GiderDegisimTutar { get; set; }
            public int KasaDegisim { get; set; }
            public decimal KasaDegisimTutar { get; set; }
            public int BorcuOlmayanlar { get; set; }
            public int BorcuOlanlar { get; set; }
        }

        private void OzetViewBagDoldur(AnaSayfaOzetCache c)
        {
            ViewBag.MakbuzSatirlar = c.MakbuzSatirlar;
            ViewBag.aygelir = c.AyGelir;
            ViewBag.aygider = c.AyGider;
            ViewBag.Giderler = c.Giderler;
            ViewBag.Tahsilatlar = c.Tahsilatlar;
            ViewBag.alacak = c.Alacak;
            ViewBag.ToplamAlacak = c.ToplamAlacak;
            ViewBag.ToplamGelir = c.ToplamGelir;
            ViewBag.ToplamGider = c.ToplamGider;
            ViewBag.Kasa = c.Kasa;
            ViewBag.EkBakiye = c.EkBakiye;
            ViewBag.AidatBakiye = c.AidatBakiye;
            ViewBag.Degisim = c.Degisim;
            ViewBag.DegisimTutar = c.DegisimTutar;
            ViewBag.GiderDegisim = c.GiderDegisim;
            ViewBag.GiderDegisimTutar = c.GiderDegisimTutar;
            ViewBag.KasaDegisim = c.KasaDegisim;
            ViewBag.KasaDegisimTutar = c.KasaDegisimTutar;
            ViewBag.BorcuOlmayanlar = c.BorcuOlmayanlar;
            ViewBag.BorcuOlanlar = c.BorcuOlanlar;
        }

        public ActionResult Password()
        {

            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Sabit();
            return View();
        }

        [HttpPost]
        public ActionResult Password(string eskiparola, string Parola, string Parola2)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            var a = db.Kullanicilars.Where(x => x.KullaniciID == KullaniciID).FirstOrDefault();
            var eskisifre = Crypto.Hash(eskiparola, "MD5");
            if (a.Parola == eskisifre)
            {
                if (Parola == Parola2)
                {

                    a.Parola = Crypto.Hash(Parola, "MD5");
                    db.SaveChanges();
                    Hareketler hareketler = new Hareketler()
                    {
                        BinaID = BinaID,
                        KullaniciID = KullaniciID,
                        OlayAciklama = "Kullanıcı şifresini güncellendi",
                        Tarih = DateTime.Now,
                        Tur = "Güncelleme",
                    };
                    db.Hareketlers.Add(hareketler);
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
        public ActionResult Logout()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }

            if (Request.Cookies["KullaniciBilgileri"] != null)
            {
                // Cookie'nin süresini geçmiş bir zamana ayarla
                HttpCookie userCookie = new HttpCookie("KullaniciBilgileri");
                userCookie.Expires = DateTime.Now.AddDays(-1);
                Response.Cookies.Add(userCookie);
            }
            return RedirectToAction("Index", "AnaSayfa");

        }

        public void MakbuzNoDuzenle()
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            DonemTarihHelper.MakbuzNoDuzenle(db, BinaID);
        }

        // ================== DÖNEM İPTAL (Son dönemi sıfırlama) ==================
        // Yanlış tutarla açılan SON dönemi geri alır: o ay/yıla ait makbuz+satır, gider, tahsilat,
        // aidat, ek ve kasa kayıtlarını siler, daire borçlarını yeniden hesaplar.
        // Güvenlik: yöneticinin parolası + (2FA açıksa) Google Authenticator kodu gerekir.
        public void GiderNoDuzenle()
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            DonemTarihHelper.GiderNoDuzenle(db, BinaID);
        }

        public void TahsilatNoDuzenle()
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            DonemTarihHelper.TahsilatNoDuzenle(db, BinaID);
        }


        public void borcduzenle(int DaireID)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var borc = db.Dairelers.Where(x => x.BinaID == BinaID && x.DaireID == DaireID).FirstOrDefault();

            var aidat = db.Aidats.Where(x => x.Durum == "A" && x.DaireNo == borc.DaireNo && x.BinaID == BinaID).Sum(x => (decimal?)x.AidatTutar) ?? 0;
            var ek = db.Eks.Where(x => x.Durum == "A" && x.DaireNo == borc.DaireNo && x.BinaID == BinaID).Sum(x => (decimal?)x.EkTutar) ?? 0;
            decimal toplam = aidat + ek;

            borc.Borc = toplam;
            db.SaveChanges();

        }

    }

    public class OdenmeyenAidatSatir
    {
        public int AidatID { get; set; }
        public int DaireNo { get; set; }
        public string AdSoyad { get; set; }
        public bool DukkanMi { get; set; }
        public string AidatAy { get; set; }
        public int AidatYil { get; set; }
        public decimal AidatTutar { get; set; }
        public bool ZamliMi { get; set; }
    }
}
using ApartmanAidatTakip.Helpers;
using ApartmanAidatTakip.Models;
using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace ApartmanAidatTakip.Controllers
{
    public class AyarlarController : Controller
    {
        AptVTEntities db = new AptVTEntities();

        public void Sabit()
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var yetkiliBinalar = ViewBag.YetkiliBinalar as System.Collections.Generic.List<Binalar>;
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
        public ActionResult Index()
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];

            if (userCookie != null && userCookie.Values["BinaID"] != null)
            {
                int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

                // Eşleşen bina bulunamazsa null referans hatası almamak için önlem alıyoruz
                var binaAyar = db.Binalars.FirstOrDefault(x => x.BinaID == BinaID);
                ViewBag.Ayar = binaAyar;

                // --- İKİ ADIMLI DOĞRULAMA (Google Authenticator) DURUMU ---
                bool ikiAdimAktif = TwoFactorEnabled(KullaniciID);
                ViewBag.IkiAdimAktif = ikiAdimAktif;

                if (ikiAdimAktif)
                {
                    // Kalan (kullanılmamış) yedek kod sayısı
                    string kodlar = db.Database.SqlQuery<string>(
                        "SELECT TwoFactorRecoveryCodes FROM Kullanicilar WHERE KullaniciID = @p0",
                        KullaniciID).FirstOrDefault();
                    ViewBag.IkiAdimYedekKalan = string.IsNullOrEmpty(kodlar)
                        ? 0
                        : kodlar.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
                }

                if (!ikiAdimAktif)
                {
                    // Henüz aktifleştirilmemiş: kalıcı bir bekleyen gizli anahtar hazırla
                    // (sayfa yenilendiğinde QR kodun değişmemesi için DB'de saklanır, doğrulanınca aktif edilir).
                    string secret = TwoFactorSecret(KullaniciID);
                    if (string.IsNullOrEmpty(secret))
                    {
                        secret = TwoFactorHelper.GenerateSecret();
                        db.Database.ExecuteSqlCommand(
                            "UPDATE Kullanicilar SET TwoFactorSecret = @p0 WHERE KullaniciID = @p1",
                            secret, KullaniciID);
                    }

                    string kullaniciAdi = HttpUtility.UrlDecode(userCookie.Values["KullaniciAdi"] ?? "");
                    string binaAdi = HttpUtility.UrlDecode(userCookie.Values["BinaAdi"] ?? "Apartman");
                    string hesapAdi = string.IsNullOrEmpty(kullaniciAdi) ? "kullanici" : kullaniciAdi;

                    ViewBag.IkiAdimSecret = secret;
                    ViewBag.IkiAdimOtpUri = TwoFactorHelper.GetOtpAuthUri(secret, hesapAdi, "Apartman Aidat - " + binaAdi);
                }
            }
            else
            {
                // Cookie bulunamazsa giriş sayfasına yönlendirebilir veya boş bir obje geçebilirsiniz
                return RedirectToAction("Login", "Hesap");
            }

            Sabit();
            return View();
        }

        // Kullanıcının iki adımlı doğrulamasının aktif olup olmadığını döner.
        private bool TwoFactorEnabled(int kullaniciID)
        {
            return db.Database.SqlQuery<bool>(
                "SELECT ISNULL(TwoFactorEnabled, 0) FROM Kullanicilar WHERE KullaniciID = @p0",
                kullaniciID).FirstOrDefault();
        }

        // Kullanıcıya ait (bekleyen veya aktif) gizli anahtarı döner.
        private string TwoFactorSecret(int kullaniciID)
        {
            return db.Database.SqlQuery<string>(
                "SELECT TwoFactorSecret FROM Kullanicilar WHERE KullaniciID = @p0",
                kullaniciID).FirstOrDefault();
        }

        // Kullanıcının Authenticator uygulamasından girdiği kodu doğrulayıp 2FA'yı aktifleştirir.
        [HttpPost]
        public JsonResult IkiAdimAktiflestir(string kod)
        {
            try
            {
                HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                if (userCookie == null) return Json(new { success = false, message = "Oturum süresi dolmuş." });

                int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
                string secret = TwoFactorSecret(KullaniciID);

                if (string.IsNullOrEmpty(secret))
                    return Json(new { success = false, message = "Gizli anahtar bulunamadı, lütfen sayfayı yenileyin." });

                if (TwoFactorEnabled(KullaniciID))
                    return Json(new { success = true, message = "İki adımlı doğrulama zaten aktif." });

                if (!TwoFactorHelper.ValidateCode(secret, kod))
                    return Json(new { success = false, message = "Girdiğiniz kod hatalı veya süresi dolmuş. Lütfen tekrar deneyin." });

                // Tek kullanımlık yedek kodları üret, hash'lerini sakla, düz metinleri bir kez göster.
                var yedekKodlar = TwoFactorHelper.GenerateRecoveryCodes(8);
                string hashler = string.Join(";", yedekKodlar.Select(TwoFactorHelper.HashRecoveryCode));

                db.Database.ExecuteSqlCommand(
                    "UPDATE Kullanicilar SET TwoFactorEnabled = 1, TwoFactorRecoveryCodes = @p0 WHERE KullaniciID = @p1",
                    hashler, KullaniciID);

                int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                db.Hareketlers.Add(new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = "İki adımlı doğrulama (Google Authenticator) aktifleştirildi",
                    Tarih = DateTime.Now,
                    Tur = "Güncelleme",
                });
                db.SaveChanges();

                return Json(new
                {
                    success = true,
                    message = "İki adımlı doğrulama başarıyla aktifleştirildi.",
                    recoveryCodes = yedekKodlar
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Hata oluştu: " + ex.Message });
            }
        }

        // Mevcut yedek kodları geçersiz kılıp yeni bir set üretir (yalnızca 2FA aktifse).
        [HttpPost]
        public JsonResult IkiAdimYedekYenile()
        {
            try
            {
                HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                if (userCookie == null) return Json(new { success = false, message = "Oturum süresi dolmuş." });

                int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
                if (!TwoFactorEnabled(KullaniciID))
                    return Json(new { success = false, message = "İki adımlı doğrulama aktif değil." });

                var yedekKodlar = TwoFactorHelper.GenerateRecoveryCodes(8);
                string hashler = string.Join(";", yedekKodlar.Select(TwoFactorHelper.HashRecoveryCode));

                db.Database.ExecuteSqlCommand(
                    "UPDATE Kullanicilar SET TwoFactorRecoveryCodes = @p0 WHERE KullaniciID = @p1",
                    hashler, KullaniciID);

                int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                db.Hareketlers.Add(new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = "İki adımlı doğrulama yedek kodları yenilendi",
                    Tarih = DateTime.Now,
                    Tur = "Güncelleme",
                });
                db.SaveChanges();

                return Json(new { success = true, recoveryCodes = yedekKodlar });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Hata oluştu: " + ex.Message });
            }
        }

        // İki adımlı doğrulamayı kapatır ve gizli anahtarı temizler.
        [HttpPost]
        public JsonResult IkiAdimKapat()
        {
            try
            {
                HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                if (userCookie == null) return Json(new { success = false, message = "Oturum süresi dolmuş." });

                int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
                int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

                db.Database.ExecuteSqlCommand(
                    "UPDATE Kullanicilar SET TwoFactorEnabled = 0, TwoFactorSecret = NULL, TwoFactorRecoveryCodes = NULL WHERE KullaniciID = @p0",
                    KullaniciID);

                db.Hareketlers.Add(new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = "İki adımlı doğrulama (Google Authenticator) devre dışı bırakıldı",
                    Tarih = DateTime.Now,
                    Tur = "Güncelleme",
                });
                db.SaveChanges();

                return Json(new { success = true, message = "İki adımlı doğrulama kapatıldı." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Hata oluştu: " + ex.Message });
            }
        }

        [HttpPost]
        public JsonResult AyarlariGuncelle(string alanAdi, bool durum)
        {
            try
            {
                HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
                if (userCookie == null) return Json(new { success = false, message = "Oturum süresi dolmuş." });

                int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
                var bina = db.Binalars.FirstOrDefault(x => x.BinaID == BinaID);

                if (bina == null) return Json(new { success = false, message = "Bina bulunamadı." });

                // Gelen alan adına göre ilgili bit alanını güncelliyoruz
                if (alanAdi == "MakbuzOnayKaldir")
                {
                    bina.MakbuzOnayKaldir = durum;
                }
                else if (alanAdi == "YoneticiAidatEkleme")
                {
                    bina.YoneticiAidatEkleme = durum;
                }

                db.SaveChanges();
                return Json(new { success = true, message = "Ayarlar başarıyla güncellendi." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Hata oluştu: " + ex.Message });
            }
        }

        [HttpGet]
        public ActionResult VeriYedekle(string[] tablolar = null, bool pasifDahilEt = false)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            if (userCookie == null || userCookie.Values["BinaID"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            int binaId = Convert.ToInt32(userCookie.Values["BinaID"]);
            var bina = db.Binalars.AsNoTracking().FirstOrDefault(x => x.BinaID == binaId);
            if (bina == null)
            {
                return RedirectToAction("Index", "Ayarlar");
            }

            var secilen = new HashSet<string>(
                (tablolar != null && tablolar.Length > 0)
                    ? tablolar
                    : new[] { "bina", "daireler", "gecmis", "kasalar", "aidatlar", "ekler", "giderler", "tahsilatlar", "makbuzlar", "pesinler" },
                StringComparer.OrdinalIgnoreCase);

            using (var wb = new XLWorkbook())
            {
                // 1. Bina Bilgileri
                if (secilen.Contains("bina"))
                {
                    var wsBina = wb.Worksheets.Add("Bina Bilgileri");
                    BaslikYaz(wsBina, new[] { "BinaID", "Bina Adı", "Adres", "Vergi No", "Daire Sayısı", "Dükkan Sayısı", "Sözleşme Başlangıç", "Sözleşme Bitiş" });
                    wsBina.Cell(2, 1).Value = bina.BinaID;
                    wsBina.Cell(2, 2).Value = bina.BinaAdi ?? "";
                    wsBina.Cell(2, 3).Value = bina.Adres ?? "";
                    wsBina.Cell(2, 4).Value = bina.VergiNo ?? "";
                    wsBina.Cell(2, 5).Value = bina.DaireSayisi ?? 0;
                    wsBina.Cell(2, 6).Value = bina.DukkanSayisi ?? 0;
                    wsBina.Cell(2, 7).Value = bina.SozlesmeBaslamaTarihi?.ToString("dd.MM.yyyy") ?? "";
                    wsBina.Cell(2, 8).Value = bina.SozlesmeBitisTarihi?.ToString("dd.MM.yyyy") ?? "";
                    wsBina.Columns().AdjustToContents();
                }

                List<Daireler> daireler = null;
                if (secilen.Contains("daireler") || secilen.Contains("gecmis"))
                {
                    daireler = db.Dairelers.AsNoTracking().Where(x => x.BinaID == binaId).OrderBy(x => x.DaireNo).ToList();
                }

                // 2. Daire ve Dükkanlar
                if (secilen.Contains("daireler"))
                {
                    var wsDaire = wb.Worksheets.Add("Daire ve Dükkanlar");
                    BaslikYaz(wsDaire, new[] { "DaireID", "No", "Tip", "Ad Soyad", "Telefon", "TC", "Durum", "Borç", "Yönetimde Mi", "PIN", "Açıklama" });
                    for (int i = 0; i < daireler.Count; i++)
                    {
                        var d = daireler[i];
                        int r = i + 2;
                        wsDaire.Cell(r, 1).Value = d.DaireID;
                        wsDaire.Cell(r, 2).Value = d.DaireNo ?? 0;
                        wsDaire.Cell(r, 3).Value = d.DukkanMi ? "Dükkan" : "Daire";
                        wsDaire.Cell(r, 4).Value = d.AdSoyad ?? "";
                        wsDaire.Cell(r, 5).Value = d.Telefon ?? "";
                        wsDaire.Cell(r, 6).Value = d.TC ?? "";
                        wsDaire.Cell(r, 7).Value = d.DaireDurum ?? "";
                        wsDaire.Cell(r, 8).Value = d.Borc ?? 0m;
                        wsDaire.Cell(r, 9).Value = d.YonetimdeMi ?? "";
                        wsDaire.Cell(r, 10).Value = d.GirisKodu ?? "";
                        wsDaire.Cell(r, 11).Value = d.Aciklama ?? "";
                    }
                    wsDaire.Columns().AdjustToContents();
                }

                // 3. Sakin Geçmişi
                if (secilen.Contains("gecmis"))
                {
                    var daireIdler = daireler.Select(d => d.DaireID).ToList();
                    var daireNoMap = daireler.ToDictionary(x => x.DaireID, x => x.DaireNo ?? 0);
                    var sakinQuery = db.DaireSakinGecmisis.AsNoTracking().Where(x => daireIdler.Contains(x.DaireID));
                    if (!pasifDahilEt) sakinQuery = sakinQuery.Where(x => x.Durum == "A");
                    var sakinGecmisi = sakinQuery.OrderByDescending(x => x.BaslangicTarihi).ToList();

                    var wsGecmis = wb.Worksheets.Add("Sakin Geçmişi");
                    BaslikYaz(wsGecmis, new[] { "DaireID", "No", "Ad Soyad", "Telefon", "Başlangıç", "Bitiş", "Durum" });
                    for (int i = 0; i < sakinGecmisi.Count; i++)
                    {
                        var g = sakinGecmisi[i];
                        int r = i + 2;
                        wsGecmis.Cell(r, 1).Value = g.DaireID;
                        wsGecmis.Cell(r, 2).Value = daireNoMap.ContainsKey(g.DaireID) ? daireNoMap[g.DaireID] : 0;
                        wsGecmis.Cell(r, 3).Value = g.AdSoyad ?? "";
                        wsGecmis.Cell(r, 4).Value = g.Telefon ?? "";
                        wsGecmis.Cell(r, 5).Value = g.BaslangicTarihi.ToString("dd.MM.yyyy");
                        wsGecmis.Cell(r, 6).Value = g.BitisTarihi?.ToString("dd.MM.yyyy") ?? "Aktif";
                        wsGecmis.Cell(r, 7).Value = g.Durum ?? "";
                        if (g.Durum != "A") PasifSatirBoya(wsGecmis, r, 7);
                    }
                    wsGecmis.Columns().AdjustToContents();
                }

                // 4. Kasalar
                if (secilen.Contains("kasalar"))
                {
                    var kasalar = db.Kasas.AsNoTracking().Where(x => x.BinaID == binaId).OrderBy(x => x.KasaYil).ThenBy(x => x.AyKodu).ToList();
                    var wsKasa = wb.Worksheets.Add("Kasalar");
                    BaslikYaz(wsKasa, new[] { "Yıl", "Ay", "Ay Kodu", "Aidat Kasa", "Ek Kasa", "Toplam" });
                    for (int i = 0; i < kasalar.Count; i++)
                    {
                        var k = kasalar[i];
                        int r = i + 2;
                        wsKasa.Cell(r, 1).Value = k.KasaYil ?? 0;
                        wsKasa.Cell(r, 2).Value = k.KasaAy ?? "";
                        wsKasa.Cell(r, 3).Value = k.AyKodu ?? 0;
                        wsKasa.Cell(r, 4).Value = k.KasaAidat ?? 0m;
                        wsKasa.Cell(r, 5).Value = k.KasaEk ?? 0m;
                        wsKasa.Cell(r, 6).Value = k.KasaToplam ?? 0m;
                    }
                    wsKasa.Columns().AdjustToContents();
                }

                // 5. Aidatlar (Aidat tablosunda Durum="P" ödenmiş demektir, yalnızca "S" silinmiş/pasif kayıttır)
                if (secilen.Contains("aidatlar"))
                {
                    var aidatQuery = db.Aidats.AsNoTracking().Where(x => x.BinaID == binaId);
                    if (!pasifDahilEt) aidatQuery = aidatQuery.Where(x => x.Durum != "S");
                    var aidatlar = aidatQuery.OrderBy(x => x.AidatYil).ThenBy(x => x.DaireNo).ToList();

                    var wsAidat = wb.Worksheets.Add("Aidatlar");
                    BaslikYaz(wsAidat, new[] { "AidatID", "Daire No", "Yıl", "Ay", "Tutar", "Durum", "Zam Eklendi Mi" });
                    for (int i = 0; i < aidatlar.Count; i++)
                    {
                        var a = aidatlar[i];
                        int r = i + 2;
                        wsAidat.Cell(r, 1).Value = a.AidatID;
                        wsAidat.Cell(r, 2).Value = a.DaireNo ?? 0;
                        wsAidat.Cell(r, 3).Value = a.AidatYil ?? 0;
                        wsAidat.Cell(r, 4).Value = a.AidatAy ?? "";
                        wsAidat.Cell(r, 5).Value = a.AidatTutar ?? 0m;
                        wsAidat.Cell(r, 6).Value = a.Durum ?? "";
                        wsAidat.Cell(r, 7).Value = a.ZamEklendiMi ?? "";
                        if (a.Durum == "S") PasifSatirBoya(wsAidat, r, 7);
                    }
                    wsAidat.Columns().AdjustToContents();
                }

                // 6. Demirbaş - Ekler (Ek tablosunda Durum="P" ödenmiş demektir, yalnızca "S" silinmiş/pasif kayıttır)
                if (secilen.Contains("ekler"))
                {
                    var ekQuery = db.Eks.AsNoTracking().Where(x => x.BinaID == binaId);
                    if (!pasifDahilEt) ekQuery = ekQuery.Where(x => x.Durum != "S");
                    var ekler = ekQuery.OrderBy(x => x.EkYil).ThenBy(x => x.DaireNo).ToList();

                    var wsEk = wb.Worksheets.Add("Demirbaş-Ekler");
                    BaslikYaz(wsEk, new[] { "EkID", "Daire No", "Yıl", "Ay", "Tutar", "Durum" });
                    for (int i = 0; i < ekler.Count; i++)
                    {
                        var e = ekler[i];
                        int r = i + 2;
                        wsEk.Cell(r, 1).Value = e.EkID;
                        wsEk.Cell(r, 2).Value = e.DaireNo ?? 0;
                        wsEk.Cell(r, 3).Value = e.EkYil ?? 0;
                        wsEk.Cell(r, 4).Value = e.EkAy ?? "";
                        wsEk.Cell(r, 5).Value = e.EkTutar ?? 0m;
                        wsEk.Cell(r, 6).Value = e.Durum ?? "";
                        if (e.Durum == "S") PasifSatirBoya(wsEk, r, 6);
                    }
                    wsEk.Columns().AdjustToContents();
                }

                // 7. Giderler
                if (secilen.Contains("giderler"))
                {
                    var giderQuery = db.Giders.AsNoTracking().Where(x => x.BinaID == binaId);
                    if (!pasifDahilEt) giderQuery = giderQuery.Where(x => x.Durum == "A");
                    var giderler = giderQuery.OrderBy(x => x.GiderTarih).ToList();

                    var wsGider = wb.Worksheets.Add("Giderler");
                    BaslikYaz(wsGider, new[] { "GiderID", "Gider No", "Tarih", "Tür ID", "Açıklama", "Tutar", "Durum" });
                    for (int i = 0; i < giderler.Count; i++)
                    {
                        var g = giderler[i];
                        int r = i + 2;
                        wsGider.Cell(r, 1).Value = g.GiderID;
                        wsGider.Cell(r, 2).Value = g.GiderNo ?? 0;
                        wsGider.Cell(r, 3).Value = g.GiderTarih?.ToString("dd.MM.yyyy") ?? "";
                        wsGider.Cell(r, 4).Value = g.GiderTuruID ?? 0;
                        wsGider.Cell(r, 5).Value = g.GiderAciklama ?? "";
                        wsGider.Cell(r, 6).Value = g.GiderTutar ?? 0m;
                        wsGider.Cell(r, 7).Value = g.Durum ?? "";
                        if (g.Durum != "A") PasifSatirBoya(wsGider, r, 7);
                    }
                    wsGider.Columns().AdjustToContents();
                }

                // 8. Tahsilatlar
                if (secilen.Contains("tahsilatlar"))
                {
                    var tahQuery = db.Tahsilats.AsNoTracking().Where(x => x.BinaID == binaId);
                    if (!pasifDahilEt) tahQuery = tahQuery.Where(x => x.Durum == "A");
                    var tahsilatlar = tahQuery.OrderBy(x => x.TahsilatTarih).ToList();

                    var wsTah = wb.Worksheets.Add("Tahsilatlar");
                    BaslikYaz(wsTah, new[] { "TahsilatID", "Tahsilat No", "Tarih", "Açıklama", "Tutar", "Demirbaş Mı", "Durum" });
                    for (int i = 0; i < tahsilatlar.Count; i++)
                    {
                        var t = tahsilatlar[i];
                        int r = i + 2;
                        wsTah.Cell(r, 1).Value = t.TahsilatID;
                        wsTah.Cell(r, 2).Value = t.TahsilatNo ?? 0;
                        wsTah.Cell(r, 3).Value = t.TahsilatTarih?.ToString("dd.MM.yyyy") ?? "";
                        wsTah.Cell(r, 4).Value = t.TahsilatAciklama ?? "";
                        wsTah.Cell(r, 5).Value = t.TahsilatTutar ?? 0m;
                        wsTah.Cell(r, 6).Value = t.DemirbasMi == true ? "Evet" : "Hayır";
                        wsTah.Cell(r, 7).Value = t.Durum ?? "";
                        if (t.Durum != "A") PasifSatirBoya(wsTah, r, 7);
                    }
                    wsTah.Columns().AdjustToContents();
                }

                // 9 & 10. Makbuzlar & Makbuz Satırları
                if (secilen.Contains("makbuzlar"))
                {
                    var makQuery = db.Makbuzs.AsNoTracking().Where(x => x.BinaID == binaId);
                    if (!pasifDahilEt) makQuery = makQuery.Where(x => x.Durum == "A");
                    var makbuzlar = makQuery.OrderBy(x => x.MakbuzNo).ToList();

                    var wsMak = wb.Worksheets.Add("Makbuzlar");
                    BaslikYaz(wsMak, new[] { "MakbuzID", "Makbuz No", "Tarih", "DaireID", "Tutar", "Onaylı Mı", "Açıklama", "Durum" });
                    for (int i = 0; i < makbuzlar.Count; i++)
                    {
                        var m = makbuzlar[i];
                        int r = i + 2;
                        wsMak.Cell(r, 1).Value = m.MakbuzID;
                        wsMak.Cell(r, 2).Value = m.MakbuzNo ?? 0;
                        wsMak.Cell(r, 3).Value = m.MakbuzTarihi?.ToString("dd.MM.yyyy") ?? "";
                        wsMak.Cell(r, 4).Value = m.DaireID ?? 0;
                        wsMak.Cell(r, 5).Value = m.MabuzTutar ?? 0m;
                        wsMak.Cell(r, 6).Value = m.OnayliMi == true ? "Evet" : "Hayır";
                        wsMak.Cell(r, 7).Value = m.Aciklama ?? "";
                        wsMak.Cell(r, 8).Value = m.Durum ?? "";
                        if (m.Durum != "A") PasifSatirBoya(wsMak, r, 8);
                    }
                    wsMak.Columns().AdjustToContents();

                    var satirQuery = db.MakbuzSatirs.AsNoTracking().Where(x => x.BinaID == binaId);
                    if (!pasifDahilEt) satirQuery = satirQuery.Where(x => x.Durum == "A");
                    var makbuzSatirlar = satirQuery.OrderBy(x => x.MakbuzID).ToList();

                    var wsSatir = wb.Worksheets.Add("Makbuz Satırları");
                    BaslikYaz(wsSatir, new[] { "MakbuzSatirID", "MakbuzID", "DaireID", "Ay", "Yıl", "Tür", "Tutar", "Durum" });
                    for (int i = 0; i < makbuzSatirlar.Count; i++)
                    {
                        var s = makbuzSatirlar[i];
                        int r = i + 2;
                        wsSatir.Cell(r, 1).Value = s.MakbuzSatirID;
                        wsSatir.Cell(r, 2).Value = s.MakbuzID ?? 0;
                        wsSatir.Cell(r, 3).Value = s.DaireID ?? 0;
                        wsSatir.Cell(r, 4).Value = s.AyAdi ?? "";
                        wsSatir.Cell(r, 5).Value = s.YilAdi ?? 0;
                        wsSatir.Cell(r, 6).Value = s.EkMiAidatMi == "E" ? "Demirbaş" : "Aidat";
                        wsSatir.Cell(r, 7).Value = s.Tutar ?? 0m;
                        wsSatir.Cell(r, 8).Value = s.Durum ?? "";
                        if (s.Durum != "A") PasifSatirBoya(wsSatir, r, 8);
                    }
                    wsSatir.Columns().AdjustToContents();
                }

                // 11 & 12. Peşin Ödemeler & Açılış Bakiyesi
                if (secilen.Contains("pesinler"))
                {
                    var pesinler = db.PesinOdemelers.AsNoTracking().Where(x => x.BinaID == binaId).ToList();
                    var aylikPesinler = db.AylikPesinOdemelers.AsNoTracking().Where(x => x.BinaID == binaId).ToList();
                    var acilis = db.AcilisBakiyes.AsNoTracking().Where(x => x.BinaID == binaId).ToList();

                    var wsPesin = wb.Worksheets.Add("Peşin Ödemeler");
                    BaslikYaz(wsPesin, new[] { "Tip", "DaireID", "Yıl", "Ay" });
                    int pr = 2;
                    foreach (var p in pesinler)
                    {
                        wsPesin.Cell(pr, 1).Value = "Yıllık";
                        wsPesin.Cell(pr, 2).Value = p.DaireID;
                        wsPesin.Cell(pr, 3).Value = p.Yil;
                        wsPesin.Cell(pr, 4).Value = "Tüm Yıl";
                        pr++;
                    }
                    foreach (var ap in aylikPesinler)
                    {
                        wsPesin.Cell(pr, 1).Value = "Aylık";
                        wsPesin.Cell(pr, 2).Value = ap.DaireID;
                        wsPesin.Cell(pr, 3).Value = ap.Yil;
                        wsPesin.Cell(pr, 4).Value = ap.Ay;
                        pr++;
                    }
                    wsPesin.Columns().AdjustToContents();

                    var wsAcilis = wb.Worksheets.Add("Açılış Bakiyesi");
                    BaslikYaz(wsAcilis, new[] { "Aidat Tutar", "Ek Tutar", "Toplam Tutar" });
                    for (int i = 0; i < acilis.Count; i++)
                    {
                        var ab = acilis[i];
                        int r = i + 2;
                        wsAcilis.Cell(r, 1).Value = ab.AidatTutar ?? 0m;
                        wsAcilis.Cell(r, 2).Value = ab.EkTutar ?? 0m;
                        wsAcilis.Cell(r, 3).Value = ab.ToplamTutar ?? 0m;
                    }
                    wsAcilis.Columns().AdjustToContents();
                }

                string dosyaBinaAdi = new string((bina.BinaAdi ?? "Bina")
                    .Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()).Trim();
                string dosyaAdi = string.Format("{0}_Yedek_{1:yyyyMMdd_HHmm}.xlsx", dosyaBinaAdi, DateTime.Now);

                using (var ms = new MemoryStream())
                {
                    wb.SaveAs(ms);
                    return File(ms.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        dosyaAdi);
                }
            }
        }

        private static void PasifSatirBoya(IXLWorksheet ws, int row, int colCount)
        {
            var range = ws.Range(row, 1, row, colCount);
            range.Style.Fill.BackgroundColor = XLColor.FromHtml("#DC2626");
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Font.Bold = true;
        }

        private static void BaslikYaz(IXLWorksheet ws, string[] basliklar)
        {
            for (int i = 0; i < basliklar.Length; i++)
            {
                var cell = ws.Cell(1, i + 1);
                cell.Value = basliklar[i];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E2E8F0");
            }
        }
    }
}
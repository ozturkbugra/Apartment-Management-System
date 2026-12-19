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
        public ActionResult Giderler()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "Giderler";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            var aralik = DonemTarihHelper.AktifIslemAraligi(db, BinaID);
            ViewBag.TarihAralik = aralik;
            int ay = aralik.SonKasaAy;
            int yil = aralik.SonKasaYil;
            ViewBag.Giderler = db.GiderViews
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTarih >= aralik.MinTarih && x.GiderTarih <= aralik.MaxTarih)
                .OrderByDescending(x => x.GiderNo)
                .ToList();
            ViewBag.SilinenGiderler = db.GiderViews.Where(x => x.BinaID == BinaID && x.Durum == "P").OrderByDescending(x => x.GiderID).ToList();
            
            // Sabit (tekrar eden) gider şablonları & aylık ödeme/vade durumu
            var buAyGiderler = db.Giders.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A"
                       && x.GiderTarih.HasValue
                       && x.GiderTarih.Value.Month == ay
                       && x.GiderTarih.Value.Year == yil)
                .OrderBy(x => x.GiderTarih)
                .ToList();

            var hamSabitler = (from s in db.SabitGiders.AsNoTracking()
                               join t in db.GiderTurus on s.GiderTuruID equals t.GiderTuruID into tg
                               from t in tg.DefaultIfEmpty()
                               where s.BinaID == BinaID && s.Durum == "A"
                               orderby s.SabitGiderID descending
                               select new
                               {
                                   s.SabitGiderID,
                                   s.GiderAciklama,
                                   s.GiderTuruID,
                                   GiderTuruAdi = t.GiderTuruAdi,
                                   s.GiderTutar,
                                   s.SonOdemeGunu
                               }).ToList();

            var sabitListe = new List<SabitGiderListe>();
            var eslesenGiderIdler = new HashSet<int>();
            DateTime bugun = DateTime.Today;

            foreach (var s in hamSabitler)
            {
                var item = new SabitGiderListe
                {
                    SabitGiderID = s.SabitGiderID,
                    GiderAciklama = s.GiderAciklama,
                    GiderTuruID = s.GiderTuruID,
                    GiderTuruAdi = s.GiderTuruAdi,
                    GiderTutar = s.GiderTutar,
                    SonOdemeGunu = s.SonOdemeGunu
                };

                // 1) Eşleşen bu ayki giderleri bul:
                // Kural 1 (Kesin): SabitGiderID eşitse açıklamaya ASLA bakılmaz, doğrudan ödendi sayılır!
                var eslesenGiderler = buAyGiderler
                    .Where(g => !eslesenGiderIdler.Contains(g.GiderID) && g.SabitGiderID.HasValue && g.SabitGiderID.Value == s.SabitGiderID)
                    .OrderBy(g => g.GiderTarih)
                    .ThenBy(g => g.GiderID)
                    .ToList();

                // Kural 2 (Yedek): SabitGiderID ile eşleşme yoksa, açıklaması birebir aynı olanlar kontrol edilir
                string sNorm = SabitGiderMetinNormalize(s.GiderAciklama);
                if (eslesenGiderler.Count == 0 && !string.IsNullOrEmpty(sNorm))
                {
                    eslesenGiderler = buAyGiderler
                        .Where(g => !eslesenGiderIdler.Contains(g.GiderID) && !g.SabitGiderID.HasValue && SabitGiderMetinNormalize(g.GiderAciklama) == sNorm)
                        .OrderBy(g => g.GiderTarih)
                        .ThenBy(g => g.GiderID)
                        .ToList();
                }

                if (eslesenGiderler.Count > 0)
                {
                    foreach (var g in eslesenGiderler)
                    {
                        eslesenGiderIdler.Add(g.GiderID);
                    }

                    var sonGider = eslesenGiderler.OrderByDescending(g => g.GiderTarih).ThenByDescending(g => g.GiderID).First();

                    item.OdendiMi = true;
                    item.OdemeAdedi = eslesenGiderler.Count;
                    item.OdenenTutar = eslesenGiderler.Sum(g => (decimal?)g.GiderTutar) ?? 0;
                    item.OdemeTarihi = sonGider.GiderTarih;
                    item.OdenenGiderID = sonGider.GiderID;
                    item.OdenenGiderNo = sonGider.GiderNo;
                }
                else
                {
                    item.OdendiMi = false;
                    item.OdemeAdedi = 0;
                }

                // 2) Son Ödeme Tarihi ve Durum Rozeti hesabı
                int sonGun = s.SonOdemeGunu.HasValue && s.SonOdemeGunu.Value >= 1 && s.SonOdemeGunu.Value <= 31
                    ? Math.Min(s.SonOdemeGunu.Value, DateTime.DaysInMonth(yil, ay))
                    : DateTime.DaysInMonth(yil, ay);

                DateTime sonTarih = new DateTime(yil, ay, sonGun);
                item.SonOdemeTarihi = sonTarih;

                if (item.OdendiMi)
                {
                    item.DurumKodu = "odendi";
                    string tarihStr = item.OdemeTarihi.HasValue ? item.OdemeTarihi.Value.ToString("dd.MM.yyyy") : "";
                    item.DurumMesaji = item.OdemeAdedi > 1 
                        ? (item.OdemeAdedi + " kez ödendi (" + tarihStr + ")") 
                        : ("Ödendi (" + tarihStr + ")");
                    item.KalanGun = 0;
                }
                else
                {
                    int fark = (sonTarih.Date - bugun).Days;
                    item.KalanGun = fark;
                    if (fark < 0)
                    {
                        item.DurumKodu = "gecikti";
                        item.DurumMesaji = Math.Abs(fark) + " gün gecikti";
                    }
                    else if (fark == 0)
                    {
                        item.DurumKodu = "bugun";
                        item.DurumMesaji = "Son gün bugün!";
                    }
                    else if (fark <= 5)
                    {
                        item.DurumKodu = "yaklasti";
                        item.DurumMesaji = fark + " gün kaldı";
                    }
                    else
                    {
                        item.DurumKodu = "bekliyor";
                        item.DurumMesaji = fark + " gün kaldı";
                    }
                }

                sabitListe.Add(item);
            }

            ViewBag.SabitGiderler = sabitListe;
            ViewBag.GiderSabitMap = buAyGiderler.Where(x => x.SabitGiderID.HasValue).ToDictionary(x => x.GiderID, x => x.SabitGiderID.Value);
            DonemEklendiMi();
            ViewBag.GiderTuru = db.GiderTurus.OrderBy(x => x.GiderTuruAdi).ToList();
            return View();

        }


        [HttpPost]

        public ActionResult GiderEkle(Gider gider, string GiderTutar, int? SabitGiderID)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            try
            {
                // Formdan doğrudan veya parametreden SabitGiderID geldiyse ata
                if (SabitGiderID.HasValue && SabitGiderID.Value > 0)
                {
                    gider.SabitGiderID = SabitGiderID.Value;
                }

                // --- PARA BİRİMİ ÇEVİRME ---
                decimal parsedTutar = 0;
                if (!string.IsNullOrEmpty(GiderTutar))
                {
                    // Türk formatına göre (nokta binlik, virgül kuruş) çevir
                    parsedTutar = decimal.Parse(GiderTutar, new CultureInfo("tr-TR"));
                }
                gider.GiderTutar = parsedTutar;
                // ---------------------------

                var songider = db.Giders.Where(x => x.BinaID == BinaID && x.Durum == "A").OrderByDescending(x => x.GiderNo).FirstOrDefault();
                int gno = songider?.GiderNo ?? 0;

                int songiderno = gno + 1;
                gider.GiderNo = songiderno;

                if (!DonemTarihHelper.TarihDogrula(db, BinaID, gider.GiderTarih, out DateTime gecerliTarih, out string tarihHata))
                {
                    TempData["Hata"] = tarihHata;
                    return RedirectToAction("Giderler", "AnaSayfa");
                }

                gider.BinaID = BinaID;
                gider.GiderTarih = gecerliTarih;
                gider.IslemTarihi = DateTime.Now;
                gider.Durum = "A";

                // Eğer formdan doğrudan SabitGiderID gelmemişse, açıklama veya kategoriye göre otomatik eşleştir
                if (!gider.SabitGiderID.HasValue && !string.IsNullOrWhiteSpace(gider.GiderAciklama))
                {
                    string gNorm = SabitGiderMetinNormalize(gider.GiderAciklama);
                    var adaySabit = db.SabitGiders
                        .Where(s => s.BinaID == BinaID && s.Durum == "A")
                        .ToList()
                        .FirstOrDefault(s => SabitGiderMetinNormalize(s.GiderAciklama) == gNorm);

                    if (adaySabit != null)
                    {
                        gider.SabitGiderID = adaySabit.SabitGiderID;
                    }
                }

                db.Giders.Add(gider);
                db.SaveChanges();

                GiderNoDuzenle(); // Bu metodun varsa çalışır

                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    // Burada gider.GiderTutar kullanıyoruz (decimal hali)
                    OlayAciklama = gider.GiderTutar + " Tutarında " + gider.GiderNo + " numaralı gider eklendi.",
                    Tarih = DateTime.Now,
                    Tur = "Ekleme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();

                // Eklenen giderin makbuzunu Giderler sayfasında yeni sekmede aç
                TempData["YeniGiderMakbuzID"] = gider.GiderID;
                TempData["Basarili"] = "Gider Başarıyla Eklendi";
            }
            catch (Exception ex) // Hata detayını görmek için ex ekledim
            {
                TempData["Hata"] = "Bir Hata Oluştu! " + ex.Message;
            }

            // Viewbag doldurma kısımların...
            ViewBag.Giderler = db.GiderViews.Where(x => x.BinaID == BinaID && x.Durum == "A").OrderByDescending(x => x.GiderID).ToList();
            ViewBag.SilinenGiderler = db.GiderViews.Where(x => x.BinaID == BinaID && x.Durum == "P").OrderByDescending(x => x.GiderID).ToList();
            ViewBag.GiderTuru = db.GiderTurus.OrderBy(x => x.GiderTuruAdi).ToList();

            return RedirectToAction("Giderler", "AnaSayfa");
        }

        // ============================================================
        // SABİT (TEKRAR EDEN) GİDER ŞABLONLARI
        // ============================================================

        private static string SabitGiderMetinNormalize(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            text = text.Trim().ToLowerInvariant();
            text = text.Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u')
                       .Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c');
            var sb = new System.Text.StringBuilder();
            foreach (char c in text)
            {
                if (char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
                    sb.Append(c);
                else
                    sb.Append(' ');
            }
            return string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        [HttpPost]
        public ActionResult SabitGiderEkle(SabitGider sabitGider, string GiderTutar, int? SonOdemeGunu)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            try
            {
                decimal parsedTutar = 0;
                if (!string.IsNullOrEmpty(GiderTutar))
                {
                    parsedTutar = decimal.Parse(GiderTutar, new CultureInfo("tr-TR"));
                }
                sabitGider.GiderTutar = parsedTutar;
                sabitGider.BinaID = BinaID;
                sabitGider.Durum = "A";
                sabitGider.SonOdemeGunu = (SonOdemeGunu.HasValue && SonOdemeGunu.Value >= 1 && SonOdemeGunu.Value <= 31) ? SonOdemeGunu : null;

                db.SabitGiders.Add(sabitGider);
                db.SaveChanges();

                TempData["Basarili"] = "Sabit Gider Başarıyla Eklendi";
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Bir Hata Oluştu! " + ex.Message;
            }

            return RedirectToAction("Giderler", "AnaSayfa");
        }

        public ActionResult SabitGiderSil(int id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            try
            {
                var sabit = db.SabitGiders.FirstOrDefault(x => x.SabitGiderID == id && x.BinaID == BinaID);
                if (sabit != null)
                {
                    sabit.Durum = "P";
                    db.SaveChanges();
                    TempData["Basarili"] = "Sabit Gider Silindi";
                }
                else
                {
                    TempData["Hata"] = "Sabit gider bulunamadı!";
                }
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Bir Hata Oluştu! " + ex.Message;
            }

            return RedirectToAction("Giderler", "AnaSayfa");
        }

        [HttpPost]
        public ActionResult SabitGiderGuncelle(SabitGider sabitGider, string GiderTutar, int? SonOdemeGunu)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            try
            {
                decimal parsedTutar = 0;
                if (!string.IsNullOrEmpty(GiderTutar))
                {
                    parsedTutar = decimal.Parse(GiderTutar, new CultureInfo("tr-TR"));
                }

                var mevcut = db.SabitGiders.FirstOrDefault(x => x.SabitGiderID == sabitGider.SabitGiderID && x.BinaID == BinaID);
                if (mevcut == null)
                {
                    TempData["Hata"] = "Sabit gider bulunamadı!";
                    return RedirectToAction("Giderler", "AnaSayfa");
                }

                mevcut.GiderTuruID = sabitGider.GiderTuruID;
                mevcut.GiderAciklama = sabitGider.GiderAciklama;
                mevcut.GiderTutar = parsedTutar;
                mevcut.SonOdemeGunu = (SonOdemeGunu.HasValue && SonOdemeGunu.Value >= 1 && SonOdemeGunu.Value <= 31) ? SonOdemeGunu : null;
                db.SaveChanges();

                TempData["Basarili"] = "Sabit Gider Başarıyla Güncellendi";
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Bir Hata Oluştu! " + ex.Message;
            }

            return RedirectToAction("Giderler", "AnaSayfa");
        }

        // Seçili sabit giderden gerçek bir Gider kaydı oluşturur ve makbuzunu açar (Hızlı default mod).
        public ActionResult SabitGiderOlustur(int id)
        {
            return SabitGiderOde(id, null, null, null, null, true);
        }

        // Sabit gideri kullanıcının girdiği tutar, açıklama ve tarih ile öder (Gider kaydı açar ve makbuz oluşturur)
        // Aynı ay içinde 2 veya daha fazla kez de ödenebilir (parçalı veya ikinci fatura vb.).
        [HttpPost]
        public ActionResult SabitGiderOde(int? id, int? SabitGiderID, string GiderTutar, string GiderAciklama, string GiderTarih, bool? SabitTutarGuncelle)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            // Dönem açık değilse gider eklenemez (GiderEkle ile aynı kural)
            DonemEklendiMi();
            if (ViewBag.DonemSorgu != true)
            {
                TempData["Hata"] = "Dönem kapalı. Önce dönemi başlatmalısınız.";
                return RedirectToAction("Giderler", "AnaSayfa");
            }

            int hedefId = (id.HasValue && id.Value > 0) ? id.Value : ((SabitGiderID.HasValue && SabitGiderID.Value > 0) ? SabitGiderID.Value : 0);
            var sabit = db.SabitGiders.FirstOrDefault(x => x.SabitGiderID == hedefId && x.BinaID == BinaID && x.Durum == "A");
            if (sabit == null)
            {
                TempData["Hata"] = "Sabit gider bulunamadı!";
                return RedirectToAction("Giderler", "AnaSayfa");
            }

            try
            {
                decimal parsedTutar = 0;
                if (!string.IsNullOrEmpty(GiderTutar))
                {
                    parsedTutar = decimal.Parse(GiderTutar, new CultureInfo("tr-TR"));
                }
                else
                {
                    parsedTutar = sabit.GiderTutar ?? 0;
                }

                // Kullanıcı sabit giderin kayıtlı tutarını da güncellemek istiyorsa
                if ((SabitTutarGuncelle ?? true) && parsedTutar > 0 && sabit.GiderTutar != parsedTutar)
                {
                    sabit.GiderTutar = parsedTutar;
                }

                DateTime? secilenOdemeTarihi = null;
                if (!string.IsNullOrEmpty(GiderTarih) && DateTime.TryParse(GiderTarih, out DateTime dt))
                {
                    secilenOdemeTarihi = dt.Date;
                }
                if (!DonemTarihHelper.TarihDogrula(db, BinaID, secilenOdemeTarihi, out DateTime odemeTarihi, out string tarihHata))
                {
                    TempData["Hata"] = tarihHata;
                    return RedirectToAction("Giderler", "AnaSayfa");
                }

                string aciklama = !string.IsNullOrWhiteSpace(GiderAciklama) ? GiderAciklama.Trim() : sabit.GiderAciklama;

                var songider = db.Giders.Where(x => x.BinaID == BinaID && x.Durum == "A").OrderByDescending(x => x.GiderNo).FirstOrDefault();
                int songiderno = (songider?.GiderNo ?? 0) + 1;

                Gider gider = new Gider()
                {
                    GiderAciklama = aciklama,
                    GiderTuruID = sabit.GiderTuruID,
                    GiderTutar = parsedTutar,
                    GiderNo = songiderno,
                    BinaID = BinaID,
                    GiderTarih = odemeTarihi,
                    IslemTarihi = DateTime.Now,
                    Durum = "A",
                    SabitGiderID = sabit.SabitGiderID
                };

                db.Giders.Add(gider);

                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = gider.GiderTutar + " Tutarında sabit giderden (" + sabit.GiderAciklama + ") " + gider.GiderNo + " numaralı gider ödendi.",
                    Tarih = DateTime.Now,
                    Tur = "Ekleme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();

                GiderNoDuzenle();

                // Oluşturulan giderin makbuzunu yeni sekmede açmak için TempData'ya ver
                TempData["YeniGiderMakbuzID"] = gider.GiderID;
                TempData["Basarili"] = "Sabit Gider Ödemesi Başarıyla Kaydedildi";

                return RedirectToAction("Giderler", "AnaSayfa");
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Bir Hata Oluştu! " + ex.Message;
                return RedirectToAction("Giderler", "AnaSayfa");
            }
        }

        public ActionResult GiderMakbuz(int? GiderID)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            if (GiderID == null)
            {
                return RedirectToAction("Index", "AnaSayfa");
            }

            // Gider ve bina bilgilerini al
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var gider = db.Giders.FirstOrDefault(x => x.GiderID == GiderID && x.BinaID == BinaID);

            if (gider == null)
            {
                return RedirectToAction("Index", "AnaSayfa");
            }

            string binaAdi2 = HttpUtility.UrlDecode(userCookie["BinaAdi"]);
            string binaAdres = HttpUtility.UrlDecode(userCookie["BinaAdres"]);

            MemoryStream workStream = new MemoryStream();
            Document document = new Document(PageSize.A4, 50f, 50f, 20f, 10f);
            PdfWriter.GetInstance(document, workStream).CloseStream = false;
            document.Open();

            // Fontlar
            string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
            BaseFont bfArialTurkish = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
            Font titleFont = new Font(bfArialTurkish, 18, Font.BOLD);
            Font subTitleFont = new Font(bfArialTurkish, 12, Font.NORMAL);
            Font tableFont = new Font(bfArialTurkish, 10, Font.NORMAL);
            Font baslik = new Font(bfArialTurkish, 12, Font.BOLD);
            Font vukFont = new Font(bfArialTurkish, 8, Font.NORMAL); // Sadece bu eklendi

            // Üst Bilgi (Logo vs)
            string logoPath = Server.MapPath("~/Content/Admin/assets/img/binamakbuzlogo.png");
            iTextSharp.text.Image logo = iTextSharp.text.Image.GetInstance(logoPath);
            logo.ScaleAbsolute(100f, 100f);

            PdfPTable headerTable = new PdfPTable(3);
            headerTable.WidthPercentage = 100;
            headerTable.SetWidths(new float[] { 20, 50, 30 });

            PdfPCell logoCell = new PdfPCell(logo);
            logoCell.Border = PdfPCell.NO_BORDER;
            headerTable.AddCell(logoCell);

            PdfPCell buildingInfoCell = new PdfPCell();
            buildingInfoCell.Border = PdfPCell.NO_BORDER;
            buildingInfoCell.AddElement(new Paragraph(binaAdi2.ToUpper(), titleFont));
            buildingInfoCell.AddElement(new Paragraph(binaAdres, subTitleFont));
            headerTable.AddCell(buildingInfoCell);

            PdfPCell receiptInfoCell = new PdfPCell();
            receiptInfoCell.Border = PdfPCell.NO_BORDER;
            receiptInfoCell.AddElement(new Paragraph("Tarih: " + (gider.GiderTarih.HasValue ? gider.GiderTarih.Value.ToString("dd/MM/yyyy") : ""), subTitleFont));
            receiptInfoCell.AddElement(new Paragraph("Makbuz No: " + gider.GiderNo, subTitleFont));
            receiptInfoCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            headerTable.AddCell(receiptInfoCell);

            document.Add(headerTable);

            // Başlık
            Paragraph title = new Paragraph("GİDER MAKBUZU", titleFont);
            title.SpacingBefore = 1f; // Boşluğu düzelttik
            title.Alignment = Element.ALIGN_CENTER;
            document.Add(title);

            // Tablo
            PdfPTable table = new PdfPTable(2);
            table.WidthPercentage = 100;
            table.SpacingBefore = 7f;
            table.SetWidths(new float[] { 70, 30 });

            table.AddCell(new PdfPCell(new Phrase("GİDER AÇIKLAMA", baslik)));
            table.AddCell(new PdfPCell(new Phrase("TUTAR", baslik)));

            table.AddCell(new PdfPCell(new Phrase(gider.GiderAciklama, tableFont)));
            table.AddCell(new PdfPCell(new Phrase(gider.GiderTutar.HasValue ? gider.GiderTutar.Value.ToString("C2") : "0,00 TL", tableFont)));

            PdfPCell totalCell = new PdfPCell(new Phrase("TOPLAM", baslik));
            totalCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            table.AddCell(totalCell);
            table.AddCell(new PdfPCell(new Phrase(gider.GiderTutar.HasValue ? gider.GiderTutar.Value.ToString("C2") : "0,00 TL", tableFont)));

            document.Add(table);

            // Alt Kısım (Senin orijinal 2 sütunlu yapın)
            PdfPTable footerTable = new PdfPTable(2);
            footerTable.WidthPercentage = 100;
            footerTable.SetWidths(new float[] { 3, 1 });
            footerTable.SpacingBefore = 5f;

            // Sol taraf: Aldım yazısı
            PdfPCell reminderCell = new PdfPCell(new Paragraph(
                binaAdi2 + "'dan #" + (gider.GiderTutar.HasValue ? gider.GiderTutar.Value.ToString("N2") : "0,00") + "# TL aldım.",
                new Font(bfArialTurkish, 12, Font.ITALIC, BaseColor.BLACK)
            ));
            reminderCell.Border = PdfPCell.NO_BORDER;
            footerTable.AddCell(reminderCell);



            // Sağ taraf: AD SOYAD ve İMZA (Blok halinde sağa yaslı ve kendi içinde aynı hizada)
            PdfPCell imzaCell = new PdfPCell();
            imzaCell.Border = PdfPCell.NO_BORDER;
            imzaCell.PaddingRight = 50f;

            // İç tablo oluşturuyoruz ki metinler blok olarak aynı hizadan başlasın
            PdfPTable icTablo = new PdfPTable(1);
            icTablo.HorizontalAlignment = Element.ALIGN_RIGHT; // Tabloyu sağa yasla
            icTablo.WidthPercentage = 100;

            // 1. Satır: AD SOYAD
            PdfPCell cAdSoyad = new PdfPCell(new Paragraph("AD SOYAD", new Font(bfArialTurkish, 12, Font.BOLD, BaseColor.BLACK)));
            cAdSoyad.Border = PdfPCell.NO_BORDER;
            cAdSoyad.HorizontalAlignment = Element.ALIGN_RIGHT; // Metni sağa yasla
            cAdSoyad.PaddingBottom = 5f;
            icTablo.AddCell(cAdSoyad);

            // 2. Satır: İMZA
            PdfPCell cImza = new PdfPCell(new Paragraph("İMZA", new Font(bfArialTurkish, 12, Font.BOLD, BaseColor.BLACK)));
            cImza.Border = PdfPCell.NO_BORDER;
            cImza.HorizontalAlignment = Element.ALIGN_RIGHT; // Metni sağa yasla
            icTablo.AddCell(cImza);

            imzaCell.AddElement(icTablo);
            footerTable.AddCell(imzaCell);

            document.Add(footerTable);

            // VUK Notu (İmza alanından sonra boşluklu)
            Paragraph vukNotu = new Paragraph("Bu belge 213 sayılı Vergi Usul Kanunu hükümlerine tabi değildir. Sadece apartman içi kayıtların tutulması amacıyla düzenlenmiştir.", vukFont);
            vukNotu.SpacingBefore = 60f;
            vukNotu.Alignment = Element.ALIGN_CENTER;
            document.Add(vukNotu);

            document.Close();
            byte[] byteInfo = workStream.ToArray();
            workStream.Position = 0;

            Response.AppendHeader("Content-Disposition", "inline; filename=GiderMakbuz.pdf");
            return File(workStream, "application/pdf");
        }

        [HttpPost]
        // DİKKAT: Parametreye 'string GiderTutar' ekledik.
        public ActionResult GiderGuncelle(Gider gider, string GiderTutar, int? SabitGiderID)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            try
            {
                // --- 1. PARA BİRİMİ DÖNÜŞTÜRME (STRING -> DECIMAL) ---
                // Gelen "10.000,50" verisini 10000.50 decimal sayısına çeviriyoruz.
                decimal parsedTutar = 0;
                if (!string.IsNullOrEmpty(GiderTutar))
                {
                    parsedTutar = decimal.Parse(GiderTutar, new CultureInfo("tr-TR"));
                }
                // -----------------------------------------------------

                // Güncellenecek kaydı bul
                var mevcutGider = db.Giders.FirstOrDefault(x => x.GiderID == gider.GiderID && x.BinaID == BinaID);

                if (mevcutGider == null)
                {
                    TempData["Hata"] = "Kayıt bulunamadı!";
                    return RedirectToAction("Giderler", "AnaSayfa");
                }

                // Tarih Kontrolü (Aktif dönem dışındaki kayıtlar düzenlenemesin)
                var aralik = DonemTarihHelper.AktifIslemAraligi(db, BinaID);
                if (!mevcutGider.GiderTarih.HasValue || mevcutGider.GiderTarih.Value < aralik.MinTarih || mevcutGider.GiderTarih.Value > aralik.MaxTarih)
                {
                    TempData["Hata"] = "Aktif dönem dışındaki verileri düzenleyemezsiniz!";
                    return RedirectToAction("Giderler", "AnaSayfa");
                }

                if (gider.GiderTarih.HasValue)
                {
                    if (!DonemTarihHelper.TarihDogrula(db, BinaID, gider.GiderTarih, out DateTime yeniTarih, out string tarihHata))
                    {
                        TempData["Hata"] = tarihHata;
                        return RedirectToAction("Giderler", "AnaSayfa");
                    }
                    mevcutGider.GiderTarih = yeniTarih;
                }

                // Güncelleme İşlemi
                mevcutGider.GiderTuruID = gider.GiderTuruID;
                mevcutGider.GiderAciklama = gider.GiderAciklama;
                int? seciliSabitId = SabitGiderID.HasValue && SabitGiderID.Value > 0 ? SabitGiderID : (gider.SabitGiderID.HasValue && gider.SabitGiderID.Value > 0 ? gider.SabitGiderID : (int?)null);
                mevcutGider.SabitGiderID = seciliSabitId;

                // --- 2. ÇEVİRDİĞİMİZ TUTARI ATIYORUZ ---
                mevcutGider.GiderTutar = parsedTutar;
                // ---------------------------------------

                db.SaveChanges();
                GiderNoDuzenle();

                // Hareket Logu Ekle
                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    // Log mesajında da parsedTutar kullanıyoruz
                    OlayAciklama = $"{mevcutGider.GiderNo} numaralı gider güncellendi. (Yeni Tutar: {parsedTutar.ToString("N2")})",
                    Tarih = DateTime.Now,
                    Tur = "Guncelleme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();

                TempData["Basarili"] = "Gider Başarıyla Güncellendi";
            }
            catch (Exception ex)
            {
                // Hata mesajını görmek için ex.Message ekledim, istersen kaldırabilirsin.
                TempData["Hata"] = "Güncelleme sırasında bir hata oluştu! " + ex.Message;
            }

            return RedirectToAction("Giderler", "AnaSayfa");
        }

        public ActionResult GiderSil(int id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            var gidervarmi = db.Giders.Where(x => x.BinaID == BinaID && x.GiderID == id).FirstOrDefault();

            var aralik = DonemTarihHelper.AktifIslemAraligi(db, BinaID);
            if (gidervarmi == null || !gidervarmi.GiderTarih.HasValue || gidervarmi.GiderTarih.Value < aralik.MinTarih || gidervarmi.GiderTarih.Value > aralik.MaxTarih)
            {
                TempData["Hata"] = "Aktif dönem dışındaki verileri silemezsiniz";
                return RedirectToAction("Giderler", "AnaSayfa");
            }


            if (gidervarmi != null)
            {
                gidervarmi.Durum = "P";
                db.SaveChanges();
                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = gidervarmi.GiderTutar + " Tutarında " + gidervarmi.GiderNo + " numaralı gider silindi.",
                    Tarih = DateTime.Now,
                    Tur = "Silme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();
                GiderNoDuzenle();
                TempData["Basarili"] = "Gider Başarıyla Silindi";

            }
            else
            {
                TempData["Hata"] = "Bir Hata Oluştu!";

            }
            return RedirectToAction("Giderler", "AnaSayfa");
        }

        public ActionResult Tahsilat()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "Tahsilat";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            var aralik = DonemTarihHelper.AktifIslemAraligi(db, BinaID);
            ViewBag.TarihAralik = aralik;
            ViewBag.Tahsilatlar = db.TahsilatViews
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih >= aralik.MinTarih && x.TahsilatTarih <= aralik.MaxTarih)
                .OrderByDescending(x => x.TahsilatNo)
                .ToList();
            ViewBag.SilinenTahsilatlar = db.TahsilatViews.Where(x => x.BinaID == BinaID && x.Durum == "P").OrderByDescending(x => x.TahsilatID).ToList();
            DonemEklendiMi();
            return View();

        }

        [HttpPost]
        public ActionResult TahsilatEkle(Tahsilat tahsilat, string TahsilatTutar)
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            try
            {
                // --- PARA BİRİMİ DÖNÜŞTÜRME (1.000,50 -> Decimal) ---
                decimal parsedTutar = 0;
                if (!string.IsNullOrEmpty(TahsilatTutar))
                {
                    parsedTutar = decimal.Parse(TahsilatTutar, new CultureInfo("tr-TR"));
                }
                tahsilat.TahsilatTutar = parsedTutar;
                // ----------------------------------------------------

                var sontahsilat = db.Tahsilats.Where(x => x.BinaID == BinaID && x.Durum == "A").OrderByDescending(x => x.TahsilatNo).FirstOrDefault();
                int tno = sontahsilat?.TahsilatNo ?? 0;

                int sontahsilatno = tno + 1;
                tahsilat.TahsilatNo = sontahsilatno;

                if (!DonemTarihHelper.TarihDogrula(db, BinaID, tahsilat.TahsilatTarih, out DateTime gecerliTarih, out string tarihHata))
                {
                    TempData["Hata"] = tarihHata;
                    return RedirectToAction("Tahsilat", "AnaSayfa");
                }

                tahsilat.BinaID = BinaID;
                tahsilat.TahsilatTarih = gecerliTarih;
                tahsilat.IslemTarihi = DateTime.Now;
                tahsilat.Durum = "A";

                db.Tahsilats.Add(tahsilat);
                db.SaveChanges();

                TempData["Basarili"] = "Tahsilat Başarıyla Eklendi";

                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    // Log mesajında da parsedTutar kullanıyoruz
                    OlayAciklama = parsedTutar.ToString("N2") + " Tutarında " + tahsilat.TahsilatNo + " numaralı tahsilat eklendi.",
                    Tarih = DateTime.Now,
                    Tur = "Ekleme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();

                TahsilatNoDuzenle(); // Varsa çalışır
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Bir Hata Oluştu! " + ex.Message;
            }

            ViewBag.Tahsilatlar = db.TahsilatViews.Where(x => x.BinaID == BinaID && x.Durum == "A").OrderByDescending(x => x.TahsilatID).ToList();
            ViewBag.SilinenTahsilatlar = db.TahsilatViews.Where(x => x.BinaID == BinaID && x.Durum == "P").OrderByDescending(x => x.TahsilatID).ToList();

            return RedirectToAction("Tahsilat", "AnaSayfa");
        }

        [HttpPost]
        public ActionResult TahsilatGuncelle(Tahsilat tahsilat, string TahsilatTutar)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);

            try
            {
                // --- PARA BİRİMİ DÖNÜŞTÜRME ---
                decimal parsedTutar = 0;
                if (!string.IsNullOrEmpty(TahsilatTutar))
                {
                    parsedTutar = decimal.Parse(TahsilatTutar, new CultureInfo("tr-TR"));
                }
                // ------------------------------

                var mevcutTahsilat = db.Tahsilats.FirstOrDefault(x => x.TahsilatID == tahsilat.TahsilatID && x.BinaID == BinaID);

                if (mevcutTahsilat == null)
                {
                    TempData["Hata"] = "Kayıt bulunamadı!";
                    return RedirectToAction("Tahsilat", "AnaSayfa");
                }

                var aralik = DonemTarihHelper.AktifIslemAraligi(db, BinaID);
                if (!mevcutTahsilat.TahsilatTarih.HasValue || mevcutTahsilat.TahsilatTarih.Value < aralik.MinTarih || mevcutTahsilat.TahsilatTarih.Value > aralik.MaxTarih)
                {
                    TempData["Hata"] = "Aktif dönem dışındaki verileri düzenleyemezsiniz!";
                    return RedirectToAction("Tahsilat", "AnaSayfa");
                }

                if (tahsilat.TahsilatTarih.HasValue)
                {
                    if (!DonemTarihHelper.TarihDogrula(db, BinaID, tahsilat.TahsilatTarih, out DateTime yeniTarih, out string tarihHata))
                    {
                        TempData["Hata"] = tarihHata;
                        return RedirectToAction("Tahsilat", "AnaSayfa");
                    }
                    mevcutTahsilat.TahsilatTarih = yeniTarih;
                }

                // Güncelleme
                mevcutTahsilat.TahsilatAciklama = tahsilat.TahsilatAciklama;
                // Çevrilen tutarı atıyoruz
                mevcutTahsilat.TahsilatTutar = parsedTutar;
                mevcutTahsilat.DemirbasMi = tahsilat.DemirbasMi;

                db.SaveChanges();
                TahsilatNoDuzenle();

                // Loglama
                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = $"{mevcutTahsilat.TahsilatNo} numaralı tahsilat güncellendi. (Yeni Tutar: {parsedTutar.ToString("N2")})",
                    Tarih = DateTime.Now,
                    Tur = "Guncelleme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();

                TempData["Basarili"] = "Tahsilat Başarıyla Güncellendi";
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Güncelleme sırasında bir hata oluştu! " + ex.Message;
            }

            return RedirectToAction("Tahsilat", "AnaSayfa");
        }

        public ActionResult TahsilatMakbuz(int? TahsilatID)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            if (TahsilatID == null)
            {
                return RedirectToAction("Index", "AnaSayfa");
            }

            // Tahsilat ve bina bilgilerini al
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var tahsilat = db.Tahsilats.FirstOrDefault(x => x.TahsilatID == TahsilatID);
            var binaAdi = userCookie.Values["BinaAdi"].ToString();

            var kontrol = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatID == TahsilatID).FirstOrDefault();

            if (kontrol == null)
            {
                return RedirectToAction("Index", "AnaSayfa");
            }

            string kullaniciAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["KullaniciAdi"]);
            string adSoyad = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["AdSoyad"]);
            string binaAdi2 = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdi"]);
            string binaAdres = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdres"]);


            MemoryStream workStream = new MemoryStream();
            // Yalnızca A4 kağıdının üst yarısını kullan
            Document document = new Document(PageSize.A4, 50f, 50f, 20f, 10f); // Sağdan ve soldan boşluklar 50f, üstten 20f, alttan 10f
            PdfWriter.GetInstance(document, workStream).CloseStream = false;
            document.Open();

            // Türkçe font
            string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
            BaseFont bfArialTurkish = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
            Font titleFont = new Font(bfArialTurkish, 18, Font.BOLD);
            Font subTitleFont = new Font(bfArialTurkish, 12, Font.NORMAL);
            Font tableFont = new Font(bfArialTurkish, 10, Font.NORMAL);
            Font baslik = new Font(bfArialTurkish, 12, Font.BOLD);
            // Logo ve bina adı
            string logoPath = Server.MapPath("~/Content/Admin/assets/img/binamakbuzlogo.png");
            iTextSharp.text.Image logo = iTextSharp.text.Image.GetInstance(logoPath);
            logo.ScaleAbsolute(100f, 100f);
            logo.Alignment = iTextSharp.text.Image.ALIGN_LEFT;

            PdfPTable headerTable = new PdfPTable(3);
            headerTable.WidthPercentage = 100;
            headerTable.SetWidths(new float[] { 20, 50, 30 });

            PdfPCell logoCell = new PdfPCell(logo);
            logoCell.Border = PdfPCell.NO_BORDER;
            headerTable.AddCell(logoCell);

            PdfPCell buildingInfoCell = new PdfPCell();
            buildingInfoCell.Border = PdfPCell.NO_BORDER;
            buildingInfoCell.AddElement(new Paragraph(binaAdi2.ToUpper(), titleFont));
            buildingInfoCell.AddElement(new Paragraph("" + binaAdres, subTitleFont));
            headerTable.AddCell(buildingInfoCell);

            PdfPCell receiptInfoCell = new PdfPCell();
            receiptInfoCell.Border = PdfPCell.NO_BORDER;
            receiptInfoCell.AddElement(new Paragraph("Tarih: " + kontrol.TahsilatTarih.Value.ToString("dd/MM/yyyy"), subTitleFont));
            receiptInfoCell.AddElement(new Paragraph("Makbuz No: " + tahsilat.TahsilatNo, subTitleFont));
            receiptInfoCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            headerTable.AddCell(receiptInfoCell);

            document.Add(headerTable);

            // Tahsilat Makbuzu Başlığı
            Paragraph title = new Paragraph("TAHSİLAT MAKBUZU", titleFont);
            title.SpacingBefore = -20f; // Negatif boşluk ile yukarı çekiyoruz
            title.Alignment = Element.ALIGN_CENTER;
            document.Add(title);

            // Tahsilat bilgilerini içeren tablo
            PdfPTable table = new PdfPTable(2);
            table.WidthPercentage = 100;
            table.SpacingBefore = 20f;
            table.SetWidths(new float[] { 70, 30 });

            table.AddCell(new PdfPCell(new Phrase("TAHSİLAT AÇIKLAMA", baslik)));
            table.AddCell(new PdfPCell(new Phrase("TUTAR", baslik)));

            table.AddCell(new PdfPCell(new Phrase(tahsilat.TahsilatAciklama, tableFont)));
            table.AddCell(new PdfPCell(new Phrase(tahsilat.TahsilatTutar.HasValue ? tahsilat.TahsilatTutar.Value.ToString("C2") : "0,00 TL", tableFont)));

            // Toplam Tutar
            PdfPCell totalCell = new PdfPCell(new Phrase("TOPLAM", baslik));
            totalCell.Colspan = 1;
            totalCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            table.AddCell(totalCell);
            table.AddCell(new PdfPCell(new Phrase(tahsilat.TahsilatTutar.HasValue ? tahsilat.TahsilatTutar.Value.ToString("C2") : "0,00 TL", tableFont)));

            document.Add(table);

            // Not ve İmza kısmı için tablo
            PdfPTable footerTable = new PdfPTable(2);
            footerTable.WidthPercentage = 100;
            footerTable.SetWidths(new float[] { 3, 1 }); // %75 - %25 oranı

            // Not Kısmı (%75)
            PdfPCell reminderCell = new PdfPCell(new Paragraph(
               "",
                new Font(bfArialTurkish, 12, Font.ITALIC, BaseColor.BLACK)
            ));
            reminderCell.HorizontalAlignment = Element.ALIGN_LEFT;
            reminderCell.Border = PdfPCell.NO_BORDER;


            // İmza Kısmı (%25)
            PdfPCell imzaCell = new PdfPCell(new Paragraph("KAŞE - İMZA", new Font(bfArialTurkish, 12, Font.BOLD, BaseColor.BLACK)));
            imzaCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            imzaCell.Border = PdfPCell.NO_BORDER;
            imzaCell.PaddingRight = 50f; // Sağdan boşluk


            // Hücreleri tabloya ekle
            footerTable.AddCell(reminderCell);
            footerTable.AddCell(imzaCell);

            // Tabloyu belgeye ekle
            document.Add(footerTable);


            Font vukFont = new Font(bfArialTurkish, 8, Font.NORMAL);

            Paragraph vukNotu = new Paragraph("Bu belge 213 sayılı Vergi Usul Kanunu hükümlerine tabi değildir. Sadece apartman içi kayıtların tutulması amacıyla düzenlenmiştir.", vukFont);

            vukNotu.SpacingBefore = 60f; // İmza ve bilgilerden sonra aşağıya itiyoruz
            vukNotu.Alignment = Element.ALIGN_CENTER;


            document.Add(vukNotu);


            document.Close();

            byte[] byteInfo = workStream.ToArray();
            workStream.Write(byteInfo, 0, byteInfo.Length);
            workStream.Position = 0;

            Response.AppendHeader("Content-Disposition", "inline; filename=TahsilatMakbuz.pdf");
            return File(workStream, "application/pdf");
        }

        public ActionResult TahsilatSil(int id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int KullaniciID = Convert.ToInt32(userCookie.Values["KullaniciID"]);
            var tahsilatvarmi = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatID == id).FirstOrDefault();



            var aralik = DonemTarihHelper.AktifIslemAraligi(db, BinaID);
            if (tahsilatvarmi == null || !tahsilatvarmi.TahsilatTarih.HasValue || tahsilatvarmi.TahsilatTarih.Value < aralik.MinTarih || tahsilatvarmi.TahsilatTarih.Value > aralik.MaxTarih)
            {
                TempData["Hata"] = "Aktif dönem dışındaki verileri silemezsiniz";
                return RedirectToAction("Tahsilat", "AnaSayfa");
            }

            if (tahsilatvarmi != null)
            {
                tahsilatvarmi.Durum = "P";
                db.SaveChanges();
                Hareketler hareketler = new Hareketler()
                {
                    BinaID = BinaID,
                    KullaniciID = KullaniciID,
                    OlayAciklama = tahsilatvarmi.TahsilatTutar + " Tutarında " + tahsilatvarmi.TahsilatNo + " numaralı tahsilat silindi.",
                    Tarih = DateTime.Now,
                    Tur = "Silme",
                };
                db.Hareketlers.Add(hareketler);
                db.SaveChanges();
                TahsilatNoDuzenle();
                TempData["Basarili"] = "Tahsilat Başarıyla Silindi";

            }
            else
            {
                TempData["Hata"] = "Bir Hata Oluştu!";

            }
            return RedirectToAction("Tahsilat", "AnaSayfa");
        }

    }
}
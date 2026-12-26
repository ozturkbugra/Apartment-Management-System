using ApartmanAidatTakip.Helpers;
using ApartmanAidatTakip.Models;
using iTextSharp.text.pdf;
using iTextSharp.text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;

namespace ApartmanAidatTakip.Controllers
{
    public class DaireController : Controller
    {

        AptVTEntities db = new AptVTEntities();
        public ActionResult Index()
        {
            if (Session["DaireID"] == null || Session["DaireID"].ToString() == "0")
            {
                return RedirectToAction("Login", "Daire");
            }
            int DaireID = Convert.ToInt32(Session["DaireID"]);

            var b = db.Dairelers.Where(x => x.DaireID == DaireID).FirstOrDefault();
            if (b == null)
            {
                return RedirectToAction("Login", "Daire");
            }

            var binaid = b.BinaID;
            var binaadi = db.Binalars.Where(x => x.BinaID == binaid).FirstOrDefault();

            ViewBag.BinaAdi = binaadi.BinaAdi;
            ViewBag.DukkanMi = b.DukkanMi;
            Session["BinaAdi"] = binaadi.BinaAdi;
            Session["BinaAdres"] = binaadi.Adres;

            // --- YENİ MANTIK BAŞLANGICI ---
            // MakbuzOnayKaldir özelliğinin veritabanındaki durumunu kontrol ediyoruz
            bool kısıtlamaKaldırıldıMı = binaadi?.MakbuzOnayKaldir ?? false;

            var aktifSakin = db.DaireSakinGecmisis
                .Where(x => x.DaireID == DaireID && x.Durum == "A")
                .OrderByDescending(x => x.BaslangicTarihi)
                .FirstOrDefault();

            var makbuzSorgu = db.Makbuzs.Where(x => x.DaireID == DaireID && x.Durum == "A");
            if (!kısıtlamaKaldırıldıMı)
            {
                makbuzSorgu = makbuzSorgu.Where(x => x.OnayliMi == true);
            }
            if (aktifSakin != null)
            {
                DateTime baslangic = aktifSakin.BaslangicTarihi.Date;
                makbuzSorgu = makbuzSorgu.Where(x => x.MakbuzTarihi >= baslangic);
            }

            var odenenMakbuzlar = makbuzSorgu
                .OrderByDescending(x => x.MakbuzNo)
                .ToList();
            ViewBag.OdenenMakbuzlar = odenenMakbuzlar;

            var makbuzIdler = odenenMakbuzlar.Select(m => m.MakbuzID).ToList();
            var satirlar = makbuzIdler.Count > 0
                ? db.MakbuzSatirViews
                    .Where(s => s.MakbuzSatirDurum == "A" && s.MakbuzID.HasValue && makbuzIdler.Contains(s.MakbuzID.Value))
                    .OrderByDescending(s => s.MakbuzSatirID)
                    .ToList()
                : new List<MakbuzSatirView>();

            Func<MakbuzSatirView, string> donemEtiketi = s =>
            {
                string turEk = s.EkMiAidatMi == "E" ? " (Demirbaş)" : "";
                return ((s.AyAdi ?? "") + " " + (s.YilAdi?.ToString() ?? "")).Trim() + turEk;
            };

            var makbuzDonemleri = satirlar
                .GroupBy(s => s.MakbuzID.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(donemEtiketi).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList()
                );
            ViewBag.MakbuzDonemleri = makbuzDonemleri;

            ViewBag.TumOdenenDonemler = satirlar
                .Select(donemEtiketi)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();
            // --- YENİ MANTIK BİTİŞİ ---

            var odenmeyenAidatlar = db.Aidats.Where(x => x.BinaID == binaid && x.DaireNo == b.DaireNo && x.Durum == "A").ToList();
            var aidatGecikmeTutarlari = new Dictionary<int, decimal>();
            if (!b.DukkanMi && odenmeyenAidatlar.Any(x => x.ZamEklendiMi == "E"))
            {
                var tanimMap = GecikmeZammiHelper.TanimHaritasiGetir(db, binaid ?? 0);
                foreach (var a in odenmeyenAidatlar)
                {
                    GecikmeZammiHelper.Hesapla(a, b.DukkanMi, tanimMap, out _, out decimal gecikme);
                    if (gecikme > 0m)
                    {
                        aidatGecikmeTutarlari[a.AidatID] = gecikme;
                    }
                }
            }

            ViewBag.OdenmeyenAidatlar = odenmeyenAidatlar;
            ViewBag.AidatGecikmeTutarlari = aidatGecikmeTutarlari;
            ViewBag.OdenmeyenEkler = db.Eks.Where(x => x.BinaID == binaid && x.DaireNo == b.DaireNo && x.Durum == "A").ToList();
            ViewBag.Borc = b.Borc;

            var takvim = OdemeTakvimiHelper.Hazirla(
                db,
                binaid ?? 0,
                DaireID,
                b.DaireNo ?? 0,
                odenenMakbuzlar,
                satirlar,
                sadeceAktifSakinDonemleri: aktifSakin != null);
            ViewBag.AidatJson = takvim.AidatJson;
            ViewBag.EkJson = takvim.EkJson;
            ViewBag.OdemeJson = takvim.OdemeJson;
            ViewBag.TakvimOzetGoster = false;
            ViewBag.TakvimBaslik = (b.DukkanMi == true ? "Dükkan " : "Daire ") + b.DaireNo + " - " + b.AdSoyad;
            ViewBag.TakvimDosyaPrefix = "daire-" + b.DaireNo;

            return View();
        }

        public ActionResult Login(string bina = null)
        {
            DateTime simdi = DateTime.Now.Date;
            if (!string.IsNullOrWhiteSpace(bina))
            {
                string temizBina = bina.Trim();
                ViewBag.SeciliBina = db.Binalars.FirstOrDefault(x =>
                    x.BinaKullaniciAdi == temizBina && x.SozlesmeBitisTarihi >= simdi && x.Durum == "A");
            }
            if (TempData["Uyari"] != null)
            {
                ViewBag.Uyari = TempData["Uyari"].ToString();
            }
            return View();
        }

        public ActionResult OtoGiris(string t)
        {
            string ipKey = Request.UserHostAddress ?? "unknown";
            int kalanKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            if (kalanKilit > 0)
            {
                TempData["Uyari"] = LoginRateLimiter.KilitMesaji(kalanKilit);
                return RedirectToAction("Login", "Daire");
            }

            int daireId;
            string sig;
            if (!DaireLinkHelper.TryParseToken(t, out daireId, out sig))
            {
                LoginRateLimiter.HataKaydet(ipKey);
                TempData["Uyari"] = "Giriş bağlantısı geçersiz. Lütfen yöneticinizden yeni bağlantı isteyin veya bilgilerinizi girin.";
                return RedirectToAction("Login", "Daire");
            }

            DateTime simdi = DateTime.Now.Date;
            var kayit = (from d in db.Dairelers
                         join b in db.Binalars on d.BinaID equals b.BinaID
                         where d.DaireID == daireId
                               && b.Durum == "A"
                               && b.SozlesmeBitisTarihi >= simdi
                         select new { Daire = d, Bina = b }).FirstOrDefault();

            if (kayit != null && DaireLinkHelper.TokenDogrula(kayit.Daire.DaireID, kayit.Daire.BinaID, kayit.Daire.GirisKodu, sig))
            {
                LoginRateLimiter.Sifirla(ipKey);
                DaireOturumuBaslat(kayit.Daire);
                return RedirectToAction("Index", "Daire");
            }

            LoginRateLimiter.HataKaydet(ipKey);
            int yeniKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            TempData["Uyari"] = yeniKilit > 0
                ? LoginRateLimiter.KilitMesaji(yeniKilit)
                : "Giriş bağlantısı geçersiz veya PIN kodu değiştirilmiş. Lütfen yöneticinizden yeni bağlantı isteyin.";
            return RedirectToAction("Login", "Daire");
        }

        [HttpPost]
        public ActionResult Login(string Telefon, int? DaireNo, string GirisKodu, int? BinaID)
        {
            string ipKey = Request.UserHostAddress ?? "unknown";
            DateTime simdi = DateTime.Now.Date;

            if (BinaID.HasValue)
            {
                ViewBag.SeciliBina = db.Binalars.FirstOrDefault(x =>
                    x.BinaID == BinaID.Value && x.SozlesmeBitisTarihi >= simdi && x.Durum == "A");
            }

            int kalanKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            if (kalanKilit > 0)
            {
                ViewBag.Uyari = LoginRateLimiter.KilitMesaji(kalanKilit);
                return View();
            }

            string normTel = TelefonHelper.Normalize10Hane(Telefon);
            string temizKod = (GirisKodu ?? "").Trim();
            if (string.IsNullOrEmpty(normTel) || normTel.Length != 10 || !DaireNo.HasValue || string.IsNullOrEmpty(temizKod))
            {
                LoginRateLimiter.HataKaydet(ipKey);
                int yeniKilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
                ViewBag.Uyari = yeniKilit > 0
                    ? LoginRateLimiter.KilitMesaji(yeniKilit)
                    : "Lütfen telefon numarası, daire numarası ve giriş PIN kodunu giriniz.";
                return View();
            }

            string sifirliTel = "0" + normTel;
            var eslesenler = (from d in db.Dairelers
                              join b in db.Binalars on d.BinaID equals b.BinaID
                              where b.Durum == "A"
                                    && b.SozlesmeBitisTarihi >= simdi
                                    && (!BinaID.HasValue || d.BinaID == BinaID.Value)
                                    && d.DaireNo == DaireNo.Value
                                    && d.GirisKodu == temizKod
                                    && (d.Telefon == normTel || d.Telefon == sifirliTel)
                              select new { Daire = d, Bina = b }).ToList();

            if (eslesenler.Count == 1)
            {
                LoginRateLimiter.Sifirla(ipKey);
                DaireOturumuBaslat(eslesenler[0].Daire);
                return RedirectToAction("Index", "Daire");
            }

            if (eslesenler.Count > 1)
            {
                LoginRateLimiter.Sifirla(ipKey);
                Session["DaireSec_Idler"] = eslesenler.Select(x => x.Daire.DaireID).ToList();
                return RedirectToAction("BinaSec", "Daire");
            }

            LoginRateLimiter.HataKaydet(ipKey);
            int kilit = LoginRateLimiter.KalanKilitSaniye(ipKey);
            ViewBag.Uyari = kilit > 0
                ? LoginRateLimiter.KilitMesaji(kilit)
                : "Telefon numarası, daire numarası veya PIN kodu hatalı.";
            return View();
        }

        public ActionResult BinaSec()
        {
            var daireIdler = Session["DaireSec_Idler"] as List<int>;
            if (daireIdler == null || daireIdler.Count == 0)
            {
                return RedirectToAction("Login", "Daire");
            }

            DateTime simdi = DateTime.Now.Date;
            var secenekler = (from d in db.Dairelers
                              join b in db.Binalars on d.BinaID equals b.BinaID
                              where daireIdler.Contains(d.DaireID) && b.Durum == "A" && b.SozlesmeBitisTarihi >= simdi
                              orderby b.BinaAdi
                              select new DaireBinaSecenek
                              {
                                  DaireID = d.DaireID,
                                  DaireNo = d.DaireNo ?? 0,
                                  DukkanMi = d.DukkanMi,
                                  BinaAdi = b.BinaAdi,
                                  Adres = b.Adres
                              }).ToList();

            ViewBag.Secenekler = secenekler;
            return View();
        }

        [HttpPost]
        public ActionResult BinaSec(int daireId)
        {
            var daireIdler = Session["DaireSec_Idler"] as List<int>;
            if (daireIdler == null || !daireIdler.Contains(daireId))
            {
                return RedirectToAction("Login", "Daire");
            }

            var secilenDaire = db.Dairelers.FirstOrDefault(x => x.DaireID == daireId);
            if (secilenDaire == null)
            {
                return RedirectToAction("Login", "Daire");
            }

            Session.Remove("DaireSec_Idler");
            DaireOturumuBaslat(secilenDaire);
            return RedirectToAction("Index", "Daire");
        }

        private void DaireOturumuBaslat(Daireler daire)
        {
            Session["DaireID"] = daire.DaireID;
            Session["AdSoyad"] = daire.AdSoyad;
            Session["DaireNo"] = daire.DaireNo;
            Session["TC"] = daire.TC;
            Session["Telefon"] = daire.Telefon;
            Session["BinaID"] = daire.BinaID;
        }

        public class DaireBinaSecenek
        {
            public int DaireID { get; set; }
            public int DaireNo { get; set; }
            public bool DukkanMi { get; set; }
            public string BinaAdi { get; set; }
            public string Adres { get; set; }
        }

        public class DaireMakbuzViewModel
        {
            public int MakbuzID { get; set; }
            public int MakbuzNo { get; set; }
            public DateTime MakbuzTarihi { get; set; }
            public string BinaAdi { get; set; }
            public string BinaAdres { get; set; }
            public int DaireNo { get; set; }
            public bool DukkanMi { get; set; }
            public string AdSoyad { get; set; }
            public decimal Borc { get; set; }
            public string BorcAciklama { get; set; }
            public string OdenmeyenDonemler { get; set; }
            public List<MakbuzGosterimSatir> Satirlar { get; set; }
        }

        private DaireMakbuzViewModel MakbuzVerisiHazirla(int? MakbuzID)
        {
            if (Session["DaireID"] == null) return null;

            int BinaID = Convert.ToInt32(Session["BinaID"]);
            int DaireID = Convert.ToInt32(Session["DaireID"]);

            var makbuz = db.Makbuzs.FirstOrDefault(x => x.MakbuzID == MakbuzID && x.BinaID == BinaID && x.DaireID == DaireID && x.Durum == "A");
            var varmi = db.MakbuzSatirs.FirstOrDefault(x => x.BinaID == BinaID && x.MakbuzID == MakbuzID);
            if (MakbuzID == null || makbuz == null || varmi == null) return null;

            var aktifSakin = db.DaireSakinGecmisis
                .Where(x => x.DaireID == DaireID && x.Durum == "A")
                .OrderByDescending(x => x.BaslangicTarihi)
                .FirstOrDefault();
            if (aktifSakin != null && makbuz.MakbuzTarihi.HasValue && makbuz.MakbuzTarihi.Value.Date < aktifSakin.BaslangicTarihi.Date)
            {
                return null;
            }

            var daire = db.Dairelers.FirstOrDefault(x => x.DaireID == DaireID && x.BinaID == BinaID);
            if (daire == null) return null;

            var makbuzSatirList = db.MakbuzSatirViews
                .Where(x => x.MakbuzID == MakbuzID && x.MakbuzSatirDurum == "A" && x.DaireNo == daire.DaireNo)
                .ToList();

            var trCulture = new System.Globalization.CultureInfo("tr-TR");
            var odenmeyenParcalari = new List<string>();
            var acikAidatlar = db.Aidats
                .Where(x => x.Durum == "A" && x.DaireNo == daire.DaireNo && x.BinaID == BinaID)
                .OrderBy(x => x.AidatYil).ToList();
            foreach (var a in acikAidatlar)
            {
                odenmeyenParcalari.Add((a.AidatYil?.ToString() ?? "") + " - " + (a.AidatAy ?? "N/A") + " " + (a.AidatTutar ?? 0).ToString("#,##0.##", trCulture) + " TL");
            }
            var acikEkler = db.Eks
                .Where(x => x.Durum == "A" && x.DaireNo == daire.DaireNo && x.BinaID == BinaID)
                .OrderBy(x => x.EkYil).ToList();
            foreach (var e in acikEkler)
            {
                odenmeyenParcalari.Add((e.EkYil?.ToString() ?? "") + " - " + (e.EkAy ?? "N/A") + " " + (e.EkTutar ?? 0).ToString("#,##0.##", trCulture) + " TL (Demirbaş)");
            }

            var borcaciklama = db.Notlars.FirstOrDefault(x => x.BinaID == BinaID);

            return new DaireMakbuzViewModel
            {
                MakbuzID = makbuz.MakbuzID,
                MakbuzNo = makbuz.MakbuzNo ?? 0,
                MakbuzTarihi = makbuz.MakbuzTarihi ?? DateTime.Now,
                BinaAdi = Session["BinaAdi"]?.ToString() ?? "",
                BinaAdres = Session["BinaAdres"]?.ToString() ?? "",
                DaireNo = daire.DaireNo ?? 0,
                DukkanMi = daire.DukkanMi,
                AdSoyad = daire.AdSoyad,
                Borc = daire.Borc ?? 0m,
                BorcAciklama = borcaciklama?.BorcAciklama,
                OdenmeyenDonemler = string.Join(", ", odenmeyenParcalari),
                Satirlar = GecikmeZammiHelper.MakbuzSatirlariniHazirla(db, BinaID, daire.DaireNo ?? 0, daire.DukkanMi, makbuzSatirList)
            };
        }

        public ActionResult MakbuzGor(int? MakbuzID)
        {
            if (Session["DaireID"] == null)
            {
                return RedirectToAction("Login", "Daire");
            }

            var model = MakbuzVerisiHazirla(MakbuzID);
            if (model == null)
            {
                return RedirectToAction("Index", "Daire");
            }

            return View(model);
        }

        public ActionResult Makbuz(int? MakbuzID)
        {
            if (Session["DaireID"] == null)
            {
                return RedirectToAction("Login", "Daire");
            }

            var model = MakbuzVerisiHazirla(MakbuzID);
            if (model == null)
            {
                return RedirectToAction("Index", "Daire");
            }

            string binaAdi = model.BinaAdi;
            string binaAdres = model.BinaAdres;
            var makbuzSatirList = model.Satirlar;

            MemoryStream workStream = new MemoryStream();
            Document document = new Document();
            PdfWriter.GetInstance(document, workStream).CloseStream = false;
            document.Open();

            // Set Turkish font
            string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
            BaseFont bfArialTurkish = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
            Font titleFont = new Font(bfArialTurkish, 18, Font.BOLD);
            Font subTitleFont = new Font(bfArialTurkish, 12, Font.NORMAL);
            Font tableHeaderFont = new Font(bfArialTurkish, 10, Font.BOLD);
            Font tableFont = new Font(bfArialTurkish, 10, Font.NORMAL);

            // Load logo image
            string logoPath = Server.MapPath("~/Content/Admin/assets/img/binamakbuzlogo.png");
            iTextSharp.text.Image logo = iTextSharp.text.Image.GetInstance(logoPath);
            logo.ScaleAbsolute(100f, 100f); // Adjust size as needed
            logo.Alignment = iTextSharp.text.Image.ALIGN_LEFT;
            logo.SpacingBefore = -20f;

            // Create a table to organize the header layout (3 columns: left for logo, middle for building info, right for date/receipt number)
            PdfPTable headerTable = new PdfPTable(3);
            headerTable.WidthPercentage = 100;
            headerTable.SetWidths(new float[] { 20, 50, 30 }); // Adjust the column widths as needed

            // Left Column: Logo
            PdfPCell logoCell = new PdfPCell(logo);
            logoCell.Border = PdfPCell.NO_BORDER;
            logoCell.PaddingTop = -10f; // Yukarıya yaklaştır
            logoCell.VerticalAlignment = Element.ALIGN_TOP; // İçeriği en üste hizala
            headerTable.AddCell(logoCell);

            // Middle Column: Building Information
            PdfPCell buildingInfoCell = new PdfPCell();
            buildingInfoCell.Border = PdfPCell.NO_BORDER;
            buildingInfoCell.PaddingTop = -20f; // Yukarıya yaklaştır
            buildingInfoCell.VerticalAlignment = Element.ALIGN_TOP;
            buildingInfoCell.AddElement(new Paragraph(binaAdi.ToString().ToUpper(), titleFont));
            buildingInfoCell.AddElement(new Paragraph(binaAdres, subTitleFont));
            headerTable.AddCell(buildingInfoCell);

            // Right Column: Date and Receipt Number
            PdfPCell receiptInfoCell = new PdfPCell();
            receiptInfoCell.Border = PdfPCell.NO_BORDER;
            receiptInfoCell.PaddingTop = -20f; // Yukarıya yaklaştır
            receiptInfoCell.VerticalAlignment = Element.ALIGN_TOP;
            receiptInfoCell.AddElement(new Paragraph("Makbuz Tarih: " + model.MakbuzTarihi.ToString("dd/MM/yyyy"), subTitleFont));
            receiptInfoCell.AddElement(new Paragraph("Makbuz No: " + model.MakbuzNo, subTitleFont));
            receiptInfoCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            headerTable.AddCell(receiptInfoCell);


            document.Add(headerTable);

            // Center: Receipt Title
            Paragraph title = new Paragraph("MAKBUZ", titleFont);
            title.Alignment = Element.ALIGN_CENTER;
            title.SpacingBefore = -20f; // Negatif boşluk ile yukarı çekiyoruz
            document.Add(title);

            Font manuelNotFont = new Font(bfArialTurkish, 9, Font.UNDERLINE);
            Paragraph manuelNot = new Paragraph("Bu makbuz daire panelinden daire sakini tarafından manuel alınmıştır.", manuelNotFont);
            manuelNot.Alignment = Element.ALIGN_CENTER;
            manuelNot.SpacingBefore = 3f;
            document.Add(manuelNot);

            // Adding table for the receipt content
            PdfPTable table = new PdfPTable(5); // Add an extra column for row numbers
            table.WidthPercentage = 100;
            table.SpacingBefore = 14f;
            table.SpacingAfter = 20f;

            // Table headers
            table.AddCell(new PdfPCell(new Phrase("NO", tableHeaderFont))); // Row number column
            table.AddCell(new PdfPCell(new Phrase("AY", tableHeaderFont)));
            table.AddCell(new PdfPCell(new Phrase("YIL", tableHeaderFont)));
            table.AddCell(new PdfPCell(new Phrase("TÜRÜ", tableHeaderFont)));
            table.AddCell(new PdfPCell(new Phrase("TUTAR", tableHeaderFont)));

            decimal totalTutar = 0; // Initialize the total amount
            int rowNumber = 1; // Initialize row number

            // Table rows
            foreach (var item in makbuzSatirList)
            {
                table.AddCell(new PdfPCell(new Phrase(rowNumber.ToString(), tableFont))); // Add row number
                table.AddCell(new PdfPCell(new Phrase(item.AyAdi ?? "N/A", tableFont)));
                table.AddCell(new PdfPCell(new Phrase(item.YilAdi ?? "N/A", tableFont)));
                table.AddCell(new PdfPCell(new Phrase(item.Turu ?? "", tableFont)));
                table.AddCell(new PdfPCell(new Phrase(item.Tutar.ToString("C2"), tableFont)));

                totalTutar += item.Tutar; // Sum up the total amount
                rowNumber++; // Increment row number
            }

            // Add total row
            PdfPCell totalCell = new PdfPCell(new Phrase("TOPLAM", tableHeaderFont));
            totalCell.Colspan = 4;
            totalCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            table.AddCell(totalCell);
            table.AddCell(new PdfPCell(new Phrase(totalTutar.ToString("C2"), tableFont)));
            table.SpacingAfter = 0f; // Tablonun altındaki boşluğu kaldır
            document.Add(table);

            var trCulture = new System.Globalization.CultureInfo("tr-TR");
            string odenmeyenDonemler = model.OdenmeyenDonemler;

            // Üst blok: sol tarafta daire bilgileri, sağ köşede KAŞE - İMZA
            PdfPTable debtorTable = new PdfPTable(2);
            debtorTable.WidthPercentage = 100;
            debtorTable.SetWidths(new float[] { 70, 30 });

            // Sol tarafa borçlu bilgileri (Daire No / Ad Soyad / Toplam Borç)
            PdfPCell debtorInfoCellLeft = new PdfPCell();
            debtorInfoCellLeft.Border = PdfPCell.NO_BORDER;
            debtorInfoCellLeft.VerticalAlignment = Element.ALIGN_MIDDLE;
            debtorInfoCellLeft.AddElement(new Paragraph((model.DukkanMi ? "Dükkan No: " : "Daire No: ") + model.DaireNo, subTitleFont));
            debtorInfoCellLeft.AddElement(new Paragraph("Ad Soyad: " + model.AdSoyad, subTitleFont));
            debtorInfoCellLeft.AddElement(new Paragraph("Toplam Borç: " + model.Borc.ToString("#,##0.##", trCulture) + " TL", subTitleFont));

            if (model.Borc > 0)
            {
                debtorInfoCellLeft.AddElement(new Paragraph("NOT: Lütfen borcunuzu zamanında ödeyiniz.",
                                        new Font(bfArialTurkish, 12, Font.ITALIC, BaseColor.BLACK)));

                if (!string.IsNullOrEmpty(model.BorcAciklama))
                {
                    debtorInfoCellLeft.AddElement(new Paragraph(model.BorcAciklama,
                                        new Font(bfArialTurkish, 12, Font.ITALIC, BaseColor.BLACK)));
                }
            }
            else
            {
                debtorInfoCellLeft.AddElement(new Paragraph("NOT: Borcunuzu Zamanında Ödediğiniz İçin Teşekkür Ederiz.",
                                    new Font(bfArialTurkish, 12, Font.ITALIC, BaseColor.BLACK)));
            }

            debtorTable.AddCell(debtorInfoCellLeft);

            // Sağ tarafa KAŞE - İMZA
            PdfPCell kaşeImzaCell = new PdfPCell();
            kaşeImzaCell.Border = PdfPCell.NO_BORDER;
            kaşeImzaCell.HorizontalAlignment = Element.ALIGN_RIGHT;
            kaşeImzaCell.VerticalAlignment = Element.ALIGN_TOP;

            Paragraph kaşeImzaParagraph = new Paragraph("KAŞE - İMZA",
                                new Font(bfArialTurkish, 12, Font.BOLD, BaseColor.BLACK));
            kaşeImzaParagraph.Alignment = Element.ALIGN_RIGHT;
            kaşeImzaCell.AddElement(kaşeImzaParagraph);

            Paragraph imzalanmistirParagraph = new Paragraph("İmzalanmıştır",
                                new Font(bfArialTurkish, 9, Font.ITALIC, BaseColor.DARK_GRAY));
            imzalanmistirParagraph.Alignment = Element.ALIGN_RIGHT;
            imzalanmistirParagraph.SpacingBefore = 0f;
            kaşeImzaCell.AddElement(imzalanmistirParagraph);

            debtorTable.AddCell(kaşeImzaCell);

            document.Add(debtorTable);

            // Ödenmeyen Dönemler: VUK notunun hemen üstünde, tam genişlik, küçük punto
            if (!string.IsNullOrEmpty(odenmeyenDonemler))
            {
                Font odenmeyenFont = new Font(bfArialTurkish, 9, Font.UNDERLINE);
                Paragraph odenmeyenParagraph = new Paragraph("Ödenmeyen Dönemler: " + odenmeyenDonemler, odenmeyenFont);
                odenmeyenParagraph.SpacingBefore = 10f;
                document.Add(odenmeyenParagraph);
            }

            Font vukFont = new Font(bfArialTurkish, 8, Font.NORMAL);
            Paragraph vukNotu = new Paragraph("Bu belge 213 sayılı Vergi Usul Kanunu hükümlerine tabi değildir. Sadece apartman içi kayıtların tutulması amacıyla düzenlenmiştir.", vukFont);
            vukNotu.SpacingBefore = 10f;
            vukNotu.Alignment = Element.ALIGN_CENTER;
            document.Add(vukNotu);

            document.Close();

            byte[] byteInfo = workStream.ToArray();
            workStream.Write(byteInfo, 0, byteInfo.Length);
            workStream.Position = 0;

            string makbuzadi = model.DaireNo.ToString() + " No'lu Dairenin Makbuzu";

            Response.AppendHeader("Content-Disposition", "inline; filename=" + makbuzadi + ".pdf");
            return File(workStream, "application/pdf");
        }

        public ActionResult PinDegistir()
        {
            if (Session["DaireID"] == null)
            {
                return RedirectToAction("Login", "Daire");
            }

            int daireId = Convert.ToInt32(Session["DaireID"]);
            var daire = db.Dairelers.FirstOrDefault(x => x.DaireID == daireId);
            ViewBag.MevcutPin = daire?.GirisKodu;
            ViewBag.BinaAdi = Session["BinaAdi"]?.ToString() ?? "";
            return View();
        }

        [HttpPost]
        public ActionResult PinGuncelle(string yeniPin, string donus = null)
        {
            if (Session["DaireID"] == null)
            {
                return RedirectToAction("Login", "Daire");
            }

            string hedefAction = string.Equals(donus, "sayfa", StringComparison.OrdinalIgnoreCase) ? "PinDegistir" : "Index";
            string temizPin = (yeniPin ?? "").Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(temizPin, @"^\d{4}$"))
            {
                TempData["Hata"] = "PIN kodu 4 haneli rakamlardan oluşmalıdır (Örn: 1234).";
                return RedirectToAction(hedefAction, "Daire");
            }

            int daireId = Convert.ToInt32(Session["DaireID"]);
            var daire = db.Dairelers.FirstOrDefault(x => x.DaireID == daireId);
            if (daire != null)
            {
                daire.GirisKodu = temizPin;
                db.SaveChanges();
                TempData["Basarili"] = "Giriş PIN kodunuz güncellendi: " + temizPin;
            }

            return RedirectToAction(hedefAction, "Daire");
        }

        public ActionResult Logout()
        {
            Session["DaireID"] = null;
            Session["AdSoyad"] = null;
            Session["DaireNo"] = null;
            Session["TC"] = null;
            Session["Telefon"] = null;
            Session["BinaID"] = null;
            Session["BinaAdi"] = null;
            Session["BinaAdres"] = null;
            Session.Abandon();
            return RedirectToAction("Login", "Daire");

        }
    }
}
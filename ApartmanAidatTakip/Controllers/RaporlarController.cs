using ApartmanAidatTakip.Helpers;
using ApartmanAidatTakip.Models;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Office2021.DocumentTasks;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
namespace ApartmanAidatTakip.Controllers
{
    public class RaporlarController : Controller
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

        private List<int> RaporYillariGetir(int BinaID)
        {
            var giderYillari = db.Giders.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTarih != null)
                .Select(x => x.GiderTarih.Value.Year)
                .Distinct()
                .ToList();

            var makbuzYillari = db.Makbuzs.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.MakbuzTarihi != null)
                .Select(x => x.MakbuzTarihi.Value.Year)
                .Distinct()
                .ToList();

            var tahsilatYillari = db.Tahsilats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih != null)
                .Select(x => x.TahsilatTarih.Value.Year)
                .Distinct()
                .ToList();

            var kasaYillari = db.Kasas.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.KasaYil != null)
                .Select(x => x.KasaYil.Value)
                .Distinct()
                .ToList();

            var yillar = giderYillari
                .Concat(makbuzYillari)
                .Concat(tahsilatYillari)
                .Concat(kasaYillari)
                .Distinct()
                .OrderByDescending(x => x)
                .ToList();

            if (!yillar.Contains(DateTime.Now.Year))
            {
                yillar.Insert(0, DateTime.Now.Year);
                yillar = yillar.OrderByDescending(x => x).ToList();
            }

            return yillar;
        }

        public ActionResult GelirGider(DateTime? ilk, DateTime? son)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            Session["Aktif"] = "GelirGider";
            
            Sabit();
            
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            ViewBag.Yillar = RaporYillariGetir(BinaID);
            if (ilk != null && son != null)
            {
                ViewBag.tarihdeger1 = ilk.Value.ToString("yyyy-MM-dd");
                ViewBag.tarihdeger2 = son.Value.ToString("yyyy-MM-dd");
                if (ilk.HasValue)
                {
                    ilk = ilk.Value.Date; // Saat kısmını 00:00:00 yapar
                }

                // tarih2'nin saatini 23:59:59 olarak ayarla
                if (son.HasValue)
                {
                    son = son.Value.Date.AddDays(1).AddTicks(-1); // Saat kısmını 23:59:59 yapar
                }
                ViewBag.MakbuzGelir = db.MakbuzViews.Where(x => x.BinaID == BinaID && x.MakbuzTarihi >= ilk && x.MakbuzTarihi <= son && x.Durum == "A").OrderBy(X => X.MakbuzID).ToList();
                ViewBag.TahsilatGelir = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= ilk && x.TahsilatTarih <= son && x.Durum == "A").OrderBy(X => X.TahsilatID).ToList();
                ViewBag.Gider = db.GiderViews.Where(x => x.BinaID == BinaID && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").OrderBy(X => X.GiderID).ToList();

            }
            else
            {
                ViewBag.tarihdeger1 = DateTime.Now.ToString("yyyy-MM-dd");
                ViewBag.tarihdeger2 = DateTime.Now.ToString("yyyy-MM-dd");
            }
            return View();
        }

        public ActionResult GelirPDF(DateTime? ilk, DateTime? son)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var makbuzGelir = db.MakbuzViews.Where(x => x.BinaID == BinaID && x.MakbuzTarihi >= ilk && x.MakbuzTarihi <= son && x.Durum == "A").OrderBy(x => x.MakbuzID).ToList();
            var tahsilatGelir = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= ilk && x.TahsilatTarih <= son && x.Durum == "A").OrderBy(x => x.TahsilatID).ToList();

            using (MemoryStream ms = new MemoryStream())
            {
                Document document = new Document(PageSize.A4, 25, 25, 0, 30);
                MemoryStream workStream = new MemoryStream();
                PdfWriter.GetInstance(document, workStream).CloseStream = false;

                document.Open();

                // Türkçe karakter desteği için Unicode font ekleme
                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont bf = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font titleFont = new Font(bf, 14, Font.BOLD);
                Font tableFont = new Font(bf, 9);
                Font boldTableFont = new Font(bf, 10, Font.BOLD);

                // Sağ üst köşeye tarih ve saat ekleme
                string currentDateTime = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
                Paragraph dateTimeParagraph = new Paragraph($"ÇIKTI TARİHİ: {currentDateTime}", tableFont)
                {
                    Alignment = Element.ALIGN_RIGHT
                };
                document.Add(dateTimeParagraph);

                // Başlık
                Paragraph title = new Paragraph("Gelir Raporu", titleFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(title);

                // Tarih Aralığı
                Paragraph dateRange = new Paragraph($"Tarih Aralığı: {ilk?.ToString("dd/MM/yyyy")} - {son?.ToString("dd/MM/yyyy")}", tableFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(dateRange);

                document.Add(new Paragraph("\n"));

                // Makbuz Geliri Tablosu
                Paragraph makbuzGelirHeader = new Paragraph("Makbuz Geliri", boldTableFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(makbuzGelirHeader);
                document.Add(new Paragraph("\n"));

                PdfPTable makbuzGelirTable = new PdfPTable(4)
                {
                    WidthPercentage = 100
                };
                makbuzGelirTable.SetWidths(new float[] { 2f, 2f, 2f, 2f }); // Otomatik genişlik ayarlama

                string[] makbuzHeader = { "Makbuz No", "Tarih", "Daire No", "Tutar" };
                foreach (string header in makbuzHeader)
                {
                    PdfPCell cell = new PdfPCell(new Phrase(header, boldTableFont))
                    {
                        HorizontalAlignment = Element.ALIGN_CENTER
                    };
                    makbuzGelirTable.AddCell(cell);
                }

                decimal makbuzToplam = 0;
                foreach (var item in makbuzGelir)
                {
                    makbuzGelirTable.AddCell(new PdfPCell(new Phrase(item.MakbuzNo.ToString(), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER });
                    makbuzGelirTable.AddCell(new PdfPCell(new Phrase(item.MakbuzTarihi.Value.ToString("dd/MM/yyyy"), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER });
                    makbuzGelirTable.AddCell(new PdfPCell(new Phrase(item.DaireNo.ToString() + " ( " + item.AdSoyad.ToString() + " )", tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER });
                    makbuzGelirTable.AddCell(new PdfPCell(new Phrase(item.MabuzTutar.Value.ToString("N2"), tableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT });
                    makbuzToplam += (decimal)item.MabuzTutar;
                }

                PdfPCell toplamCell = new PdfPCell(new Phrase("Toplam", boldTableFont))
                {
                    Colspan = 3,
                    HorizontalAlignment = Element.ALIGN_RIGHT
                };
                makbuzGelirTable.AddCell(toplamCell);
                makbuzGelirTable.AddCell(new PdfPCell(new Phrase(makbuzToplam.ToString("N2"), boldTableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT });

                document.Add(makbuzGelirTable);
                document.Add(new Paragraph("\n"));

                // Tahsilat Geliri Tablosu
                Paragraph tahsilatGelirHeader = new Paragraph("Tahsilat Geliri", boldTableFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(tahsilatGelirHeader);
                document.Add(new Paragraph("\n"));

                PdfPTable tahsilatGelirTable = new PdfPTable(4)
                {
                    WidthPercentage = 100
                };
                tahsilatGelirTable.SetWidths(new float[] { 10f, 10f, 50f, 15f });

                string[] tahsilatHeader = { "Tahsilat No", "Tarih", "Açıklama", "Tutar" };
                foreach (string header in tahsilatHeader)
                {
                    PdfPCell cell = new PdfPCell(new Phrase(header, boldTableFont))
                    {
                        HorizontalAlignment = Element.ALIGN_CENTER
                    };
                    tahsilatGelirTable.AddCell(cell);
                }

                decimal tahsilatToplam = 0;
                foreach (var item in tahsilatGelir)
                {
                    tahsilatGelirTable.AddCell(new PdfPCell(new Phrase(item.TahsilatNo.ToString(), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER });
                    tahsilatGelirTable.AddCell(new PdfPCell(new Phrase(item.TahsilatTarih.Value.ToString("dd/MM/yyyy"), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER });
                    tahsilatGelirTable.AddCell(new PdfPCell(new Phrase(item.TahsilatAciklama, tableFont)) { HorizontalAlignment = Element.ALIGN_LEFT });
                    tahsilatGelirTable.AddCell(new PdfPCell(new Phrase(item.TahsilatTutar.Value.ToString("N2"), tableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT });
                    tahsilatToplam += (decimal)item.TahsilatTutar;
                }

                PdfPCell tahsilatToplamCell = new PdfPCell(new Phrase("Toplam", boldTableFont))
                {
                    Colspan = 3,
                    HorizontalAlignment = Element.ALIGN_RIGHT
                };
                tahsilatGelirTable.AddCell(tahsilatToplamCell);
                tahsilatGelirTable.AddCell(new PdfPCell(new Phrase(tahsilatToplam.ToString("N2"), boldTableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT });

                document.Add(tahsilatGelirTable);


                
                decimal total = tahsilatToplam + makbuzToplam;
                Paragraph toplam = new Paragraph($"TOPLAM GELİR: {total.ToString("N2")}", boldTableFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(toplam);

                var aaa = db.AcilisBakiyes.Where(x => x.BinaID == BinaID).FirstOrDefault();
                var acilisbakiyesi1 = aaa.ToplamTutar;

                var bbb = db.Makbuzs.Where(x => x.MakbuzTarihi <= son && x.Durum == "A" && x.BinaID == BinaID).Sum(x => x.MabuzTutar);
                if(bbb == null)
                {
                    bbb = 0;
                }

                var ccc = db.Tahsilats.Where(x => x.TahsilatTarih <= son && x.Durum == "A" && x.BinaID == BinaID).Sum(x => x.TahsilatTutar);
                if (ccc == null)
                {
                    ccc = 0;
                }

                var gelir1 = bbb + ccc;

                var gider1 = db.Giders.Where(x => x.GiderTarih <= son && x.Durum == "A" && x.BinaID == BinaID).Sum(x => x.GiderTutar);

                if (gider1 == null)
                {
                    gider1 = 0;
                }

                var toplam1 = (acilisbakiyesi1 + gelir1) - gider1;

                Paragraph Kasa = new Paragraph($"KASA: {toplam1.Value.ToString("N2")}", boldTableFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(Kasa);


                document.Close();

                byte[] byteInfo = workStream.ToArray();
                workStream.Write(byteInfo, 0, byteInfo.Length);
                workStream.Position = 0;

                Response.AppendHeader("Content-Disposition", "inline; filename=GelirRaporu.pdf");
                return File(workStream, "application/pdf");
            }
        }


        public ActionResult GiderPDF(DateTime? ilk, DateTime? son)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var giderler = db.GiderViews.Where(x => x.BinaID == BinaID && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").OrderBy(x => x.GiderID).ToList();

            

            using (MemoryStream ms = new MemoryStream())
            {
                Document document = new Document(PageSize.A4, 25, 25, 0, 30);
                MemoryStream workStream = new MemoryStream();
                PdfWriter.GetInstance(document, workStream).CloseStream = false;
                PdfWriter writer = PdfWriter.GetInstance(document, ms);
                document.Open();

                // Türkçe karakter desteği için Unicode font ekliyoruz
                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont bf = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);

                // Font boyutlarını ayarla
                Font titleFont = new Font(bf, 14, Font.BOLD); // Başlık fontunu küçülttüm
                Font tableFont = new Font(bf, 8); // İçerik fontlarını küçülttüm
                Font boldTableFont = new Font(bf, 9, Font.BOLD); // Tablo başlıklarını küçülttüm

                // Sağ üst köşeye tarih ve saat ekleme
                string currentDateTime = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
                Paragraph dateTimeParagraph = new Paragraph($"ÇIKTI TARİHİ: {currentDateTime}", tableFont)
                {
                    Alignment = Element.ALIGN_RIGHT,
                    SpacingBefore = -10f // Tarih kısmını yukarı çekmek için
                };
                document.Add(dateTimeParagraph);

                // Başlık
                Paragraph title = new Paragraph("Gider Raporu", titleFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(title);

                // Tarih aralığı
                Paragraph dateRange = new Paragraph($"Tarih Aralığı: {ilk?.ToString("dd/MM/yyyy")} - {son?.ToString("dd/MM/yyyy")}", tableFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(dateRange);

                document.Add(new Paragraph("\n"));

                // Giderler Tablosu
                PdfPTable giderTable = new PdfPTable(5); // 5 sütun olmalı
                giderTable.WidthPercentage = 100;
                giderTable.SetWidths(new float[] { 7f, 15f, 50f, 10f, 13f }); // "Gider No", "Gider Türü" ve "Tutar" sütunlarını küçülttüm

                // Başlıklar
                string[] giderHeader = { "No", "Türü", "Gider Açıklama", "Tarih", "Tutar" };
                foreach (string header in giderHeader)
                {
                    PdfPCell cell = new PdfPCell(new Phrase(header, boldTableFont))
                    {
                        HorizontalAlignment = Element.ALIGN_CENTER
                    };
                    giderTable.AddCell(cell);
                }

                // Veriler
                decimal giderToplam = 0;
                foreach (var item in giderler)
                {
                    giderTable.AddCell(new PdfPCell(new Phrase(item.GiderNo.ToString(), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER });
                    giderTable.AddCell(new PdfPCell(new Phrase(item.GiderTuruAdi, tableFont)) { HorizontalAlignment = Element.ALIGN_LEFT });
                    giderTable.AddCell(new PdfPCell(new Phrase(item.GiderAciklama, tableFont)) { HorizontalAlignment = Element.ALIGN_LEFT });
                    giderTable.AddCell(new PdfPCell(new Phrase(item.GiderTarih.Value.ToString("dd/MM/yyyy"), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER });
                    giderTable.AddCell(new PdfPCell(new Phrase(item.GiderTutar.Value.ToString("N2"), tableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT });
                    giderToplam += (decimal)item.GiderTutar;
                }

                // Toplam Satırı
                PdfPCell giderToplamCell = new PdfPCell(new Phrase("Toplam", boldTableFont))
                {
                    Colspan = 4, // Toplam satırı 4 sütunu kapsıyor
                    HorizontalAlignment = Element.ALIGN_RIGHT
                };
                giderTable.AddCell(giderToplamCell);
                giderTable.AddCell(new PdfPCell(new Phrase(giderToplam.ToString("N2"), boldTableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT });

                document.Add(giderTable);

                var aaa = db.AcilisBakiyes.Where(x => x.BinaID == BinaID).FirstOrDefault();
                var acilisbakiyesi1 = aaa.ToplamTutar;

                var bbb = db.Makbuzs.Where(x => x.MakbuzTarihi <= son && x.Durum == "A" && x.BinaID == BinaID).Sum(x => x.MabuzTutar);
                if (bbb == null)
                {
                    bbb = 0;
                }

                var ccc = db.Tahsilats.Where(x => x.TahsilatTarih <= son && x.Durum == "A" && x.BinaID == BinaID).Sum(x => x.TahsilatTutar);
                if (ccc == null)
                {
                    ccc = 0;
                }

                var gelir1 = bbb + ccc;

                var gider1 = db.Giders.Where(x => x.GiderTarih <= son && x.Durum == "A" && x.BinaID == BinaID).Sum(x => x.GiderTutar);

                if (gider1 == null)
                {
                    gider1 = 0;
                }

                var toplam1 = (acilisbakiyesi1 + gelir1) - gider1;

                Paragraph Kasa = new Paragraph($"KASA: {toplam1.Value.ToString("N2")}", boldTableFont)
                {
                    Alignment = Element.ALIGN_CENTER
                };
                document.Add(Kasa);


                document.Close();


                byte[] byteInfo = workStream.ToArray();
                workStream.Write(byteInfo, 0, byteInfo.Length);
                workStream.Position = 0;

                Response.AppendHeader("Content-Disposition", "inline; filename=GiderRaporu.pdf");
                return File(workStream, "application/pdf");
            }
        }

        public ActionResult DetayliGelirGider(int? ay, int? yil, bool yillik = false)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "DetayliGelirGider";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            var yillar = RaporYillariGetir(BinaID);
            ViewBag.Yillar = yillar;
            ViewBag.Yillik = yillik;

            int seciliYil = yil ?? (yillar.Contains(DateTime.Now.Year) ? DateTime.Now.Year : yillar.FirstOrDefault());
            int seciliAy = ay ?? DateTime.Now.Month;

            ViewBag.Yil = seciliYil;
            ViewBag.Ay = seciliAy;

            if (yil == null && !yillik)
            {
                yil = seciliYil;
                ay = seciliAy;
            }

            if (yil != null && (ay != null || yillik))
            {
                ViewBag.Ay = ay;
                ViewBag.Yil = yil;

                // --- 1. BAŞLIK AYARI ---
                string raporBasligi = "";
                if (yillik)
                    raporBasligi = yil + " Yılı Genel (Kümülatif) Gelir Gider Raporu";
                else
                {
                    string ayadi = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetMonthName(ay.Value);
                    raporBasligi = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(ayadi) + " - " + yil + " Dönemi Gelir Gider Raporu";
                }
                ViewBag.Yazi = raporBasligi;

                // --- 2. GİDERLER (HIZLANDIRILDI - TEK SORGU) ---
                // Veritabanına 10 kere gitmek yerine 1 kere gidip listeyi RAM'e alıyoruz.
                var giderQuery = db.Giders.AsNoTracking().Where(x => x.BinaID == BinaID && x.GiderTarih.Value.Year == yil && x.Durum == "A");

                if (!yillik)
                    giderQuery = giderQuery.Where(x => x.GiderTarih.Value.Month == ay);

                // Sadece lazım olan kolonları çekiyoruz (Select kullanımı performansı artırır)
                var giderListesi = giderQuery.Select(x => new { x.GiderTuruID, x.GiderTutar }).ToList();

                // Hesaplamalar RAM üzerinde yapılıyor (Çok hızlı)
                ViewBag.elektrik = giderListesi.Where(x => x.GiderTuruID == 1).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.su = giderListesi.Where(x => x.GiderTuruID == 2).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.bakimonarim = giderListesi.Where(x => x.GiderTuruID == 3).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.maas = giderListesi.Where(x => x.GiderTuruID == 4).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.ssk = giderListesi.Where(x => x.GiderTuruID == 5).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.demirbas = giderListesi.Where(x => x.GiderTuruID == 6).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.yonetim = giderListesi.Where(x => x.GiderTuruID == 7).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.temizlik = giderListesi.Where(x => x.GiderTuruID == 8).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.diger = giderListesi.Where(x => x.GiderTuruID == 9).Sum(x => x.GiderTutar) ?? 0;
                ViewBag.yakitisinma = giderListesi.Where(x => x.GiderTuruID == 10).Sum(x => x.GiderTutar) ?? 0;

                decimal toplamgider = giderListesi.Sum(x => x.GiderTutar) ?? 0;
                decimal demirbasgider = giderListesi.Where(x => x.GiderTuruID == 6).Sum(x => x.GiderTutar) ?? 0;


                // --- 3. GELİRLER (HIZLANDIRILDI - JOIN KULLANIMI) ---
                var makbuzQuery = db.Makbuzs.AsNoTracking().Where(x => x.BinaID == BinaID && x.MakbuzTarihi.Value.Year == yil && x.Durum == "A");
                var tahsilatQuery = db.Tahsilats.AsNoTracking().Where(x => x.BinaID == BinaID && x.TahsilatTarih.Value.Year == yil && x.Durum == "A");

                if (!yillik)
                {
                    makbuzQuery = makbuzQuery.Where(x => x.MakbuzTarihi.Value.Month == ay);
                    tahsilatQuery = tahsilatQuery.Where(x => x.TahsilatTarih.Value.Month == ay);
                }

                // Tahsilatları çek
                var tahsilatListesi = tahsilatQuery.Select(x => new { x.DemirbasMi, x.TahsilatTutar }).ToList();
                decimal tahsilatlardemirbas = tahsilatListesi.Where(x => x.DemirbasMi == true).Sum(x => x.TahsilatTutar) ?? 0;
                decimal tahsilatlaraidat = tahsilatListesi.Where(x => x.DemirbasMi == false).Sum(x => x.TahsilatTutar) ?? 0;

                // Makbuzları Hızlı Çek (N+1 Çözümü)
                decimal aidatmakbuztoplam = 0;
                decimal ekmakbuztoplam = 0;

                // İlgili makbuzların ID'lerini al
                var makbuzIdListesi = makbuzQuery.Select(x => x.MakbuzID).ToList();

                if (makbuzIdListesi.Any())
                {
                    // TEK SORGU ile tüm detayları al
                    var detaylar = db.MakbuzSatirs.AsNoTracking()
                                     .Where(x => makbuzIdListesi.Contains(x.MakbuzID ?? 0) && x.Durum == "A")
                                     .Select(x => new { x.EkMiAidatMi, x.Tutar })
                                     .ToList();

                    aidatmakbuztoplam = detaylar.Where(x => x.EkMiAidatMi == "A").Sum(x => x.Tutar) ?? 0;
                    ekmakbuztoplam = detaylar.Where(x => x.EkMiAidatMi == "E").Sum(x => x.Tutar) ?? 0;
                }

                decimal donemGelirAidat = aidatmakbuztoplam + tahsilatlaraidat;
                decimal donemGelirEk = ekmakbuztoplam + tahsilatlardemirbas;
                decimal donemToplamGelir = donemGelirAidat + donemGelirEk;


                // --- 4. DEVİR / AÇILIŞ MANTIĞI (SENİN İSTEDİĞİN YAPI) ---

                // Önce AcilisBakiye'yi hazırda tut (Yedek Plan)
                var acilis = db.AcilisBakiyes.FirstOrDefault(x => x.BinaID == BinaID);

                // Kasa Tablosuna Bak (Asıl Plan)
                // Eğer yıllık ise: Ocak ayının kasası o yılın başıdır.
                // Eğer aylık ise: O ayın kasası o ayın başıdır.
                int sorguAy = yillik ? 1 : ay.Value;
                var devirKasa = db.Kasas.FirstOrDefault(x => x.BinaID == BinaID && x.AyKodu == sorguAy && x.KasaYil == yil);

                decimal devirToplam = 0;
                decimal devirEk = 0;
                decimal devirAidat = 0;

                if (devirKasa != null)
                {
                    // SENARYO A: Kasa bulundu. O kayıttaki değer "Devir"dir.
                    devirToplam = devirKasa.KasaToplam ?? 0;
                    devirEk = devirKasa.KasaEk ?? 0;
                    devirAidat = devirKasa.KasaAidat ?? 0;
                }
                else
                {
                    // SENARYO B: Kasa kaydı YOK. AcilisBakiye'ye git.
                    if (acilis != null)
                    {
                        devirToplam = acilis.ToplamTutar ?? 0;
                        devirEk = acilis.EkTutar ?? 0;
                        devirAidat = acilis.AidatTutar ?? 0;
                    }
                }

                // --- 5. SONUÇLARI HESAPLA ---
                // Yeni Kasa = Devir + Gelir - Gider

                var yenikasa = (devirToplam + donemToplamGelir) - toplamgider;
                var yenikasaek = (devirEk + donemGelirEk) - demirbasgider;
                var yenikasaaidat = yenikasa - yenikasaek;

                // --- VIEWBAG ATAMALARI ---
                ViewBag.yenikasa = yenikasa;
                ViewBag.yenikasaek = yenikasaek;
                ViewBag.yenikasaaidat = yenikasaaidat;

                ViewBag.aidat = donemGelirAidat;
                ViewBag.ek = donemGelirEk;
                ViewBag.gelirtoplam = donemToplamGelir;

                ViewBag.eskikasa = devirToplam; // Devir Bakiyesi
                ViewBag.eskikasaek = devirEk;
                ViewBag.eskikasaaidat = devirAidat;

                ViewBag.toplamgider = toplamgider;
            }
            else
            {
                return View();
            }

            return View();
        }

        public ActionResult DetayliGelirGiderPDF(int? ay, int? yil, bool yillik = false)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdi"]);
            string binaAdres = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdres"]);

            ViewBag.Ay = ay;
            ViewBag.Yil = yil;

            // --- BAŞLIK ---
            string raporBasligi = "";
            if (yillik)
                raporBasligi = yil + " Yılı Genel (Kümülatif) Gelir Gider Raporu";
            else
            {
                string ayadi = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetMonthName(ay.Value);
                raporBasligi = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(ayadi) + " - " + yil + " Dönemi Gelir Gider Raporu";
            }
            ViewBag.Yazi = raporBasligi;

            // --- GİDERLER (HIZLI) ---
            var giderQuery = db.Giders.AsNoTracking().Where(x => x.BinaID == BinaID && x.GiderTarih.Value.Year == yil && x.Durum == "A");
            if (!yillik) giderQuery = giderQuery.Where(x => x.GiderTarih.Value.Month == ay);

            var giderListesi = giderQuery.Select(x => new { x.GiderTuruID, x.GiderTutar }).ToList();

            ViewBag.elektrik = giderListesi.Where(x => x.GiderTuruID == 1).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.su = giderListesi.Where(x => x.GiderTuruID == 2).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.bakimonarim = giderListesi.Where(x => x.GiderTuruID == 3).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.maas = giderListesi.Where(x => x.GiderTuruID == 4).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.ssk = giderListesi.Where(x => x.GiderTuruID == 5).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.demirbas = giderListesi.Where(x => x.GiderTuruID == 6).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.yonetim = giderListesi.Where(x => x.GiderTuruID == 7).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.temizlik = giderListesi.Where(x => x.GiderTuruID == 8).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.diger = giderListesi.Where(x => x.GiderTuruID == 9).Sum(x => x.GiderTutar) ?? 0;
            ViewBag.yakitisinma = giderListesi.Where(x => x.GiderTuruID == 10).Sum(x => x.GiderTutar) ?? 0;

            decimal toplamgider = giderListesi.Sum(x => x.GiderTutar) ?? 0;
            decimal demirbasgider = giderListesi.Where(x => x.GiderTuruID == 6).Sum(x => x.GiderTutar) ?? 0;

            // --- GELİRLER (HIZLI) ---
            var makbuzQuery = db.Makbuzs.AsNoTracking().Where(x => x.BinaID == BinaID && x.MakbuzTarihi.Value.Year == yil && x.Durum == "A");
            var tahsilatQuery = db.Tahsilats.AsNoTracking().Where(x => x.BinaID == BinaID && x.TahsilatTarih.Value.Year == yil && x.Durum == "A");

            if (!yillik)
            {
                makbuzQuery = makbuzQuery.Where(x => x.MakbuzTarihi.Value.Month == ay);
                tahsilatQuery = tahsilatQuery.Where(x => x.TahsilatTarih.Value.Month == ay);
            }

            var tahsilatListesi = tahsilatQuery.Select(x => new { x.DemirbasMi, x.TahsilatTutar }).ToList();
            decimal tahsilatlardemirbas = tahsilatListesi.Where(x => x.DemirbasMi == true).Sum(x => x.TahsilatTutar) ?? 0;
            decimal tahsilatlaraidat = tahsilatListesi.Where(x => x.DemirbasMi == false).Sum(x => x.TahsilatTutar) ?? 0;

            decimal aidatmakbuztoplam = 0;
            decimal ekmakbuztoplam = 0;

            var makbuzIdListesi = makbuzQuery.Select(x => x.MakbuzID).ToList();
            if (makbuzIdListesi.Any())
            {
                var detaylar = db.MakbuzSatirs.AsNoTracking()
                                 .Where(x => makbuzIdListesi.Contains(x.MakbuzID ?? 0) && x.Durum == "A")
                                 .Select(x => new { x.EkMiAidatMi, x.Tutar })
                                 .ToList();

                aidatmakbuztoplam = detaylar.Where(x => x.EkMiAidatMi == "A").Sum(x => x.Tutar) ?? 0;
                ekmakbuztoplam = detaylar.Where(x => x.EkMiAidatMi == "E").Sum(x => x.Tutar) ?? 0;
            }

            decimal donemGelirAidat = aidatmakbuztoplam + tahsilatlaraidat;
            decimal donemGelirEk = ekmakbuztoplam + tahsilatlardemirbas;
            decimal donemToplamGelir = donemGelirAidat + donemGelirEk;

            // --- DEVİR HESABI (DOĞRU MANTIK) ---
            var acilis = db.AcilisBakiyes.FirstOrDefault(x => x.BinaID == BinaID);

            int sorguAy = yillik ? 1 : ay.Value;
            var devirKasa = db.Kasas.FirstOrDefault(x => x.BinaID == BinaID && x.AyKodu == sorguAy && x.KasaYil == yil);

            decimal devirToplam = 0;
            decimal devirEk = 0;
            decimal devirAidat = 0;

            if (devirKasa != null)
            {
                devirToplam = devirKasa.KasaToplam ?? 0;
                devirEk = devirKasa.KasaEk ?? 0;
                devirAidat = devirKasa.KasaAidat ?? 0;
            }
            else
            {
                if (acilis != null)
                {
                    devirToplam = acilis.ToplamTutar ?? 0;
                    devirEk = acilis.EkTutar ?? 0;
                    devirAidat = acilis.AidatTutar ?? 0;
                }
            }

            var yenikasa = (devirToplam + donemToplamGelir) - toplamgider;
            var yenikasaek = (devirEk + donemGelirEk) - demirbasgider;
            var yenikasaaidat = yenikasa - yenikasaek;

            ViewBag.toplamgider = toplamgider;
            ViewBag.aidat = donemGelirAidat;
            ViewBag.ek = donemGelirEk;
            ViewBag.gelirtoplam = donemToplamGelir;

            ViewBag.eskikasa = devirToplam;
            ViewBag.eskikasaek = devirEk;
            ViewBag.eskikasaaidat = devirAidat;

            ViewBag.yenikasa = yenikasa;
            ViewBag.yenikasaek = yenikasaek;
            ViewBag.yenikasaaidat = yenikasaaidat;

            // --- PDF OLUŞTURMA (Standart) ---
            Document document = new Document();
            MemoryStream workStream = new MemoryStream();
            PdfWriter.GetInstance(document, workStream).CloseStream = false;

            using (MemoryStream stream = new MemoryStream())
            {
                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont baseFont = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font arialFont = new Font(baseFont, 14);
                BaseFont baseFont2 = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font arialFontBold = new Font(baseFont2, 16, Font.BOLD);
                Font titleFont = new Font(baseFont, 18, Font.BOLD);
                Font subTitleFont = new Font(baseFont, 12, Font.NORMAL);

                PdfWriter.GetInstance(document, stream);
                document.Open();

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
                buildingInfoCell.AddElement(new Paragraph("" + binaAdi.ToString().ToUpper(), titleFont));
                buildingInfoCell.AddElement(new Paragraph("" + binaAdres, subTitleFont));
                headerTable.AddCell(buildingInfoCell);

                PdfPCell receiptInfoCell = new PdfPCell();
                receiptInfoCell.Border = PdfPCell.NO_BORDER;
                receiptInfoCell.AddElement(new Paragraph("Tarih: " + DateTime.Now.ToString("dd/MM/yyyy"), subTitleFont));
                receiptInfoCell.HorizontalAlignment = Element.ALIGN_RIGHT;
                headerTable.AddCell(receiptInfoCell);

                document.Add(headerTable);

                Paragraph titleParagraph = new Paragraph(ViewBag.Yazi, arialFontBold);
                titleParagraph.Alignment = Element.ALIGN_CENTER;
                document.Add(titleParagraph);
                document.Add(new Paragraph(" "));

                document.Add(new Paragraph($"Elektrik: {ViewBag.elektrik.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Su: {ViewBag.su.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Yakıt - Isınma Gideri: {ViewBag.yakitisinma.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Yönetim Gideri: {ViewBag.yonetim.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Temizlik Gideri: {ViewBag.temizlik.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Bakım Onarım Gideri: {ViewBag.bakimonarim.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Demirbaş Gideri: {ViewBag.demirbas.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Görevli Maaş Gideri: {ViewBag.maas.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Görevli SSK Gideri: {ViewBag.ssk.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Diğer Gider: {ViewBag.diger.ToString("N2")} TL", arialFont));

                Paragraph toplamGiderParagraph = new Paragraph($"Toplam Gider: {ViewBag.toplamgider.ToString("N2")} TL", arialFontBold);
                toplamGiderParagraph.Alignment = Element.ALIGN_LEFT;
                document.Add(toplamGiderParagraph);
                document.Add(new Paragraph(" "));

                document.Add(new Paragraph($"Aidat Geliri: {ViewBag.aidat.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Demirbaş Gelir: {ViewBag.ek.ToString("N2")} TL", arialFont));

                Paragraph toplamGelirParagraph = new Paragraph($"Toplam Gelir: {ViewBag.gelirtoplam.ToString("N2")} TL", arialFontBold);
                toplamGelirParagraph.Alignment = Element.ALIGN_LEFT;
                document.Add(toplamGelirParagraph);
                document.Add(new Paragraph(" "));

                string devirBasligi = yillik ? "Geçen Yıldan Devir" : "Geçen Aydan Devir";
                Paragraph kasaDevirParagraph = new Paragraph($"{devirBasligi}: {ViewBag.eskikasa.ToString("N2")} TL", arialFontBold);
                kasaDevirParagraph.Alignment = Element.ALIGN_LEFT;
                document.Add(kasaDevirParagraph);

                Paragraph eskikasaAyrintiParagraph = new Paragraph($"(Aidat: {ViewBag.eskikasaaidat.ToString("N2")} TL | Demirbaş: {ViewBag.eskikasaek.ToString("N2")} TL)", arialFont);
                eskikasaAyrintiParagraph.Alignment = Element.ALIGN_LEFT;
                document.Add(eskikasaAyrintiParagraph);
                document.Add(new Paragraph(" "));

                Paragraph toplamKasaParagraph = new Paragraph($"Toplam Kasa: {ViewBag.yenikasa.ToString("N2")} TL", arialFontBold);
                toplamKasaParagraph.Alignment = Element.ALIGN_CENTER;
                document.Add(toplamKasaParagraph);

                Paragraph yenikasaAyrintiParagraph = new Paragraph($"(Aidat: {ViewBag.yenikasaaidat.ToString("N2")} TL | Demirbaş: {ViewBag.yenikasaek.ToString("N2")} TL)", arialFont);
                yenikasaAyrintiParagraph.Alignment = Element.ALIGN_CENTER;
                document.Add(yenikasaAyrintiParagraph);

                document.Close();

                byte[] byteInfo = workStream.ToArray();
                workStream.Write(byteInfo, 0, byteInfo.Length);
                workStream.Position = 0;

                Response.AppendHeader("Content-Disposition", "inline; filename=DetayliGelirGiderRaporu.pdf");
                return File(workStream, "application/pdf");
            }
        }

        public ActionResult DenetciRaporu(DateTime? ilk, DateTime? son)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "DenetciRaporu";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            ViewBag.Yillar = RaporYillariGetir(BinaID);
            if (ilk != null && son != null)
            {
                ViewBag.tarihdeger1 = ilk.Value.ToString("yyyy-MM-dd");
                ViewBag.tarihdeger2 = son.Value.ToString("yyyy-MM-dd");
                if (ilk.HasValue)
                {
                    ilk = ilk.Value.Date; // Saat kısmını 00:00:00 yapar
                }

                // tarih2'nin saatini 23:59:59 olarak ayarla
                if (son.HasValue)
                {
                    son = son.Value.Date.AddDays(1).AddTicks(-1); // Saat kısmını 23:59:59 yapar
                }

                int devirtarih = Convert.ToInt32(ilk.Value.Month);
                int devirtarihyil = ilk.Value.Year;

                var kasa = db.Kasas.Where(x => x.BinaID == BinaID && x.AyKodu == devirtarih && x.KasaYil == devirtarihyil).FirstOrDefault();

                if (kasa != null)
                {
                    ViewBag.KasaToplam = kasa.KasaToplam;
                    ViewBag.KasaAidat = kasa.KasaAidat;
                    ViewBag.KasaEk = kasa.KasaEk;
                }
                else
                {
                    ViewBag.KasaToplam = 0;
                    ViewBag.KasaAidat = 0;
                    ViewBag.KasaEk =0;
                }


                ViewBag.Yazi = ilk + " - " + son + " tarihleri arası gelir gider";
                var elektrik = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 1 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var su = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 2 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var bakimonarim = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 3 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var maas = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 4 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var ssk = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 5 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var demirbas = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 6 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var yonetim = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 7 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var temizlik = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 8 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var diger = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 9 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var yakitisinma = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 10 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var toplamgider = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;

                var makbuzlar = db.Makbuzs.Where(x => x.BinaID == BinaID && x.MakbuzTarihi >= ilk && x.MakbuzTarihi <= son && x.Durum == "A").ToList();
                var tahsilatlarek = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= ilk && x.TahsilatTarih <= son && x.Durum == "A" && x.DemirbasMi == true).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;
                var tahsilatlaraidat = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= ilk && x.TahsilatTarih <= son && x.Durum == "A" && x.DemirbasMi == false).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;

                decimal aidattoplam = 0;
                decimal ektoplam = 0;
                foreach (var item in makbuzlar)
                {
                    var aidatmakbuz = db.MakbuzSatirs.Where(x => x.MakbuzID == item.MakbuzID && x.EkMiAidatMi == "A" && x.Durum == "A").Sum(x => (decimal?)x.Tutar) ?? 0;

                    aidattoplam += aidatmakbuz;

                }
                foreach (var item in makbuzlar)
                {
                    var ekmakbuz = db.MakbuzSatirs.Where(x => x.MakbuzID == item.MakbuzID && x.EkMiAidatMi == "E" && x.Durum == "A").Sum(x => (decimal?)x.Tutar) ?? 0;
                    ektoplam += ekmakbuz;
                }

                var toplamgelir = aidattoplam + ektoplam + tahsilatlarek + tahsilatlaraidat;
                
                ViewBag.aidat = aidattoplam + tahsilatlaraidat;
                ViewBag.ek = ektoplam + tahsilatlarek;
                ViewBag.toplamgelir = toplamgelir;
                ViewBag.elektrik = elektrik;
                ViewBag.su = su;
                ViewBag.bakimonarim = bakimonarim;
                ViewBag.maas = maas;
                ViewBag.ssk = ssk;
                ViewBag.demirbas = demirbas;
                ViewBag.yonetim = yonetim;
                ViewBag.temizlik = temizlik;
                ViewBag.diger = diger;
                ViewBag.yakitisinma = yakitisinma;
                ViewBag.toplamgider = toplamgider;

                ViewBag.toplamkasa = toplamgelir + ViewBag.KasaToplam - ViewBag.toplamgider;
                ViewBag.toplamkasaek = ViewBag.ek + ViewBag.KasaEk - ViewBag.demirbas;
                ViewBag.toplamkasaaidat = ViewBag.toplamkasa - ViewBag.toplamkasaek;
            }
            else
            {
                ViewBag.tarihdeger1 = DateTime.Now.ToString("yyyy-MM-dd");
                ViewBag.tarihdeger2 = DateTime.Now.ToString("yyyy-MM-dd");
            }
            return View();
        }

        public ActionResult DenetciRaporuPDF(DateTime? ilk, DateTime? son)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            string kullaniciAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["KullaniciAdi"]);
            string adSoyad = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["AdSoyad"]);
            string binaAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdi"]);
            string binaAdres = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdres"]);


            ViewBag.Baslik = binaAdi + " Denetim Kurulu Raporu";

            ViewBag.Paragraf = binaAdi + " yönetiminin " + ilk.Value.ToShortDateString() + " - " + son.Value.ToShortDateString() + " tarihleri arasındaki döneme ait çalışmaları ve faaliyetleri denetlenmiş, Gelir ve Gider dökümanı aşağıdaki gibidir.";
            ViewBag.Baslik2 = "Mali Yönden Yapılan İnceleme";
            ViewBag.Paragraf2 = "1-Belirlenen Döneme ait gelir ve giderler aşağıdaki gibi tespit edilmiştir.";
            ViewBag.Paragraf3 = "2-Gelir ve Gider arasındaki farkın aşağıdaki gibi olduğu tespit edilmiştir.";

            if (ilk != null && son != null)
            {
                ViewBag.tarihdeger1 = ilk.Value.ToString("yyyy-MM-dd");
                ViewBag.tarihdeger2 = son.Value.ToString("yyyy-MM-dd");
                if (ilk.HasValue)
                {
                    ilk = ilk.Value.Date; // Saat kısmını 00:00:00 yapar
                }

                // tarih2'nin saatini 23:59:59 olarak ayarla
                if (son.HasValue)
                {
                    son = son.Value.Date.AddDays(1).AddTicks(-1); // Saat kısmını 23:59:59 yapar
                }

                int devirtarih = Convert.ToInt32(ilk.Value.Month);
                int devirtarihyil = ilk.Value.Year;


                var kasa = db.Kasas.Where(x => x.BinaID == BinaID && x.AyKodu == devirtarih && x.KasaYil == devirtarihyil).FirstOrDefault();

                if (kasa != null)
                {
                    ViewBag.KasaToplam = kasa.KasaToplam;
                    ViewBag.KasaAidat = kasa.KasaAidat;
                    ViewBag.KasaEk = kasa.KasaEk;
                }
                else
                {
                    ViewBag.KasaToplam = 0;
                    ViewBag.KasaAidat = 0;
                    ViewBag.KasaEk = 0;
                }

                


                var elektrik = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 1 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var su = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 2 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var bakimonarim = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 3 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var maas = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 4 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var ssk = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 5 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var demirbas = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 6 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var yonetim = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 7 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var temizlik = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 8 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var diger = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 9 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var yakitisinma = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTuruID == 10 && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;
                var toplamgider = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTarih >= ilk && x.GiderTarih <= son && x.Durum == "A").Sum(x => (decimal?)x.GiderTutar) ?? 0;

                var makbuzlar = db.Makbuzs.Where(x => x.BinaID == BinaID && x.MakbuzTarihi >= ilk && x.MakbuzTarihi <= son && x.Durum == "A").ToList();
                var tahsilatlarek = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= ilk && x.TahsilatTarih <= son && x.Durum == "A" && x.DemirbasMi == true).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;
                var tahsilatlaraidat = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= ilk && x.TahsilatTarih <= son && x.Durum == "A" && x.DemirbasMi == false).Sum(x => (decimal?)x.TahsilatTutar) ?? 0;

                decimal aidattoplam = 0;
                decimal ektoplam = 0;
                foreach (var item in makbuzlar)
                {
                    var aidatmakbuz = db.MakbuzSatirs.Where(x => x.MakbuzID == item.MakbuzID && x.EkMiAidatMi == "A" && x.Durum == "A").Sum(x => (decimal?)x.Tutar) ?? 0;

                    aidattoplam += aidatmakbuz;

                }
                foreach (var item in makbuzlar)
                {
                    var ekmakbuz = db.MakbuzSatirs.Where(x => x.MakbuzID == item.MakbuzID && x.EkMiAidatMi == "E" && x.Durum == "A").Sum(x => (decimal?)x.Tutar) ?? 0;
                    ektoplam += ekmakbuz;
                }

                var toplamgelir = aidattoplam + ektoplam + tahsilatlarek + tahsilatlaraidat;

                ViewBag.aidat = aidattoplam + tahsilatlaraidat;
                ViewBag.ek = ektoplam + tahsilatlarek;
                ViewBag.toplamgelir = toplamgelir;
                ViewBag.elektrik = elektrik;
                ViewBag.su = su;
                ViewBag.bakimonarim = bakimonarim;
                ViewBag.maas = maas;
                ViewBag.ssk = ssk;
                ViewBag.demirbas = demirbas;
                ViewBag.yonetim = yonetim;
                ViewBag.temizlik = temizlik;
                ViewBag.diger = diger;
                ViewBag.yakitisinma = yakitisinma;
                ViewBag.toplamgider = toplamgider;

                ViewBag.toplamkasa = toplamgelir + ViewBag.KasaToplam - ViewBag.toplamgider;
                ViewBag.toplamkasaek = ViewBag.ek + ViewBag.KasaEk - ViewBag.demirbas;
                ViewBag.toplamkasaaidat = ViewBag.toplamkasa - ViewBag.toplamkasaek;







                ViewBag.Mevcut = toplamgelir - toplamgider;

            }


            // PDF belgesi oluşturma
            Document document = new Document();
            MemoryStream workStream = new MemoryStream();
            PdfWriter.GetInstance(document, workStream).CloseStream = false;

            using (MemoryStream stream = new MemoryStream())
            {


                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont baseFont = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);

                Font arialFont = new Font(baseFont, 14); // Font boyutu 14


                string arialFontPath2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont baseFont2 = BaseFont.CreateFont(arialFontPath2, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);

                Font arialFontBold = new Font(baseFont2, 16, Font.BOLD); // Kalın ve 16 punto

                BaseFont bfArialTurkish = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font titleFont = new Font(bfArialTurkish, 18, Font.BOLD);
                Font subTitleFont = new Font(bfArialTurkish, 12, Font.NORMAL);
                Font tableHeaderFont = new Font(bfArialTurkish, 10, Font.BOLD);
                Font tableFont = new Font(bfArialTurkish, 10, Font.NORMAL);

                PdfWriter.GetInstance(document, stream);
                document.Open();



             
                // Başlık
                Paragraph titleParagraph = new Paragraph(ViewBag.Baslik, arialFontBold);
                titleParagraph.Alignment = Element.ALIGN_CENTER; // Ortala
                document.Add(titleParagraph);
                document.Add(new Paragraph(" ")); // Boşluk


                document.Add(new Paragraph(ViewBag.Paragraf, arialFont));
                document.Add(new Paragraph(" ")); // Boşluk
                document.Add(new Paragraph(" ")); // Boşluk

                Paragraph titleParagraph2 = new Paragraph(ViewBag.Baslik2, arialFontBold);
                titleParagraph2.Alignment = Element.ALIGN_CENTER; // Ortala
                document.Add(titleParagraph2);
                document.Add(new Paragraph(" ")); // Boşluk

                document.Add(new Paragraph(ViewBag.Paragraf2, arialFont));
                document.Add(new Paragraph(" ")); // Boşluk
                document.Add(new Paragraph("GİDERLER", arialFontBold));

                document.Add(new Paragraph($"Elektrik: {ViewBag.elektrik.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Su: {ViewBag.su.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Yakıt - Isınma Gideri: {ViewBag.yakitisinma.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Yönetim Gideri: {ViewBag.yonetim.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Temizlik Gideri: {ViewBag.temizlik.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Bakım Onarım Gideri: {ViewBag.bakimonarim.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Demirbaş Gideri: {ViewBag.demirbas.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Görevli Maaş Gideri: {ViewBag.maas.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Görevli SSK Gideri: {ViewBag.ssk.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Diğer Gider: {ViewBag.diger.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"TOPLAM: {ViewBag.toplamgider.ToString("N2")} TL", arialFont));

                // Gelirler
                document.Add(new Paragraph(" ")); // Boşluk
                document.Add(new Paragraph("GELİRLER", arialFontBold));
                document.Add(new Paragraph($"Aidat Geliri: {ViewBag.aidat.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"Ek Gelir: {ViewBag.ek.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph(" ")); // Boşluk
                document.Add(new Paragraph(ViewBag.Paragraf3, arialFont));
                document.Add(new Paragraph(" ")); // Boşluk
                document.Add(new Paragraph($"GELİR: {ViewBag.toplamgelir.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph($"GİDER: {ViewBag.toplamgider.ToString("N2")} TL", arialFont));
                document.Add(new Paragraph(" ")); // Boşluk
                Paragraph paragraph = new Paragraph();
                paragraph.Add(new Chunk($"MEVCUT: {ViewBag.Mevcut.ToString("N2")} TL (BİR ÖNCEKİ AYDAN {ViewBag.KasaToplam.ToString("N2")} TL KALAN PARA İLE ", arialFont));

                // Kalın yazılacak bölüm
                paragraph.Add(new Chunk($"{ViewBag.toplamkasa.ToString("N2")} TL", arialFontBold));

                // Paragrafın kalan kısmı
                paragraph.Add(new Chunk(" )", arialFont));

                // PDF'ye paragrafı ekleme
                document.Add(paragraph);


                document.Close();

                byte[] byteInfo = workStream.ToArray();
                workStream.Write(byteInfo, 0, byteInfo.Length);
                workStream.Position = 0;

                Response.AppendHeader("Content-Disposition", "inline; filename=DenetciRaporu.pdf");
                return File(workStream, "application/pdf");
            }

        }

        private List<GiderView> GetTureGoreGiderlerList(int binaID, DateTime ilk, DateTime son, int giderTuruID)
        {
            DateTime baslangic = ilk.Date;
            DateTime bitis = son.Date.AddDays(1).AddTicks(-1);
            return db.GiderViews
                .Where(x => x.GiderTuruID == giderTuruID && x.BinaID == binaID && x.GiderTarih >= baslangic && x.GiderTarih <= bitis && x.Durum == "A")
                .OrderByDescending(x => x.GiderID)
                .ToList();
        }

        public ActionResult TureGoreGiderler(DateTime? ilk, DateTime? son, int? GiderTuruID)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "TureGoreGiderler";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            ViewBag.Yillar = RaporYillariGetir(BinaID);
            ViewBag.GiderTuru = db.GiderTurus.OrderBy(x => x.GiderTuruAdi).ToList();
            if (ilk != null && son != null && GiderTuruID != null)
            {
                ViewBag.tarihdeger1 = ilk.Value.ToString("yyyy-MM-dd");
                ViewBag.tarihdeger2 = son.Value.ToString("yyyy-MM-dd");
                ViewBag.giderturudeger = GiderTuruID;

                var giderler = GetTureGoreGiderlerList(BinaID, ilk.Value, son.Value, GiderTuruID.Value);
                ViewBag.Gider = giderler;
                ViewBag.Toplam = giderler.Sum(x => (decimal?)x.GiderTutar) ?? 0;
            }
            else
            {
                ViewBag.tarihdeger1 = DateTime.Now.ToString("yyyy-MM-dd");
                ViewBag.tarihdeger2 = DateTime.Now.ToString("yyyy-MM-dd");
            }
            return View();
        }

        public ActionResult TureGoreGiderlerPDF(DateTime? ilk, DateTime? son, int? GiderTuruID)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null) return RedirectToAction("Login", "AnaSayfa");
            if (ilk == null || son == null || GiderTuruID == null) return RedirectToAction("TureGoreGiderler");

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(userCookie.Values["BinaAdi"]) ?? "";

            var giderler = GetTureGoreGiderlerList(BinaID, ilk.Value, son.Value, GiderTuruID.Value);
            decimal toplam = giderler.Sum(x => x.GiderTutar) ?? 0;
            string giderTuruAdi = db.GiderTurus
                .Where(x => x.GiderTuruID == GiderTuruID.Value)
                .Select(x => x.GiderTuruAdi)
                .FirstOrDefault() ?? "Seçili Kategori";

            using (MemoryStream ms = new MemoryStream())
            {
                Document document = new Document(PageSize.A4, 25, 25, 25, 25);
                PdfWriter.GetInstance(document, ms);
                document.Open();

                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont bf = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font titleFont = new Font(bf, 14, Font.BOLD);
                Font subTitleFont = new Font(bf, 12, Font.BOLD);
                Font tableFont = new Font(bf, 9);
                Font boldTableFont = new Font(bf, 10, Font.BOLD);

                Paragraph dateTimeParagraph = new Paragraph($"ÇIKTI TARİHİ: {DateTime.Now:dd/MM/yyyy HH:mm:ss}", tableFont)
                {
                    Alignment = Element.ALIGN_RIGHT
                };
                document.Add(dateTimeParagraph);

                document.Add(new Paragraph(binaAdi, titleFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph($"{giderTuruAdi.ToUpper()} GİDER RAPORU", subTitleFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph($"{ilk.Value:dd.MM.yyyy} - {son.Value:dd.MM.yyyy}", tableFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph("\n"));

                PdfPTable table = new PdfPTable(5) { WidthPercentage = 100, HeaderRows = 1 };
                table.SetWidths(new float[] { 13f, 12f, 20f, 37f, 18f });

                string[] headers = { "Tarih", "Fiş No", "Kategori", "Açıklama", "Tutar" };
                int[] alignments = { Element.ALIGN_CENTER, Element.ALIGN_CENTER, Element.ALIGN_LEFT, Element.ALIGN_LEFT, Element.ALIGN_RIGHT };
                for (int idx = 0; idx < headers.Length; idx++)
                {
                    table.AddCell(new PdfPCell(new Phrase(headers[idx], boldTableFont))
                    {
                        BackgroundColor = BaseColor.LIGHT_GRAY,
                        HorizontalAlignment = alignments[idx],
                        Padding = 5
                    });
                }

                foreach (var g in giderler)
                {
                    table.AddCell(new PdfPCell(new Phrase(g.GiderTarih.HasValue ? g.GiderTarih.Value.ToString("dd.MM.yyyy") : "", tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase($"#{g.GiderNo}", tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase(g.GiderTuruAdi ?? "", tableFont)) { HorizontalAlignment = Element.ALIGN_LEFT, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase(g.GiderAciklama ?? "", tableFont)) { HorizontalAlignment = Element.ALIGN_LEFT, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase($"{(g.GiderTutar ?? 0):N2} TL", tableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT, Padding = 4 });
                }

                table.AddCell(new PdfPCell(new Phrase("TOPLAM", boldTableFont))
                {
                    Colspan = 4,
                    HorizontalAlignment = Element.ALIGN_RIGHT,
                    BackgroundColor = new BaseColor(245, 245, 245),
                    Padding = 5
                });
                table.AddCell(new PdfPCell(new Phrase($"{toplam:N2} TL", boldTableFont))
                {
                    HorizontalAlignment = Element.ALIGN_RIGHT,
                    BackgroundColor = new BaseColor(245, 245, 245),
                    Padding = 5
                });

                document.Add(table);
                document.Close();

                byte[] byteInfo = ms.ToArray();
                Response.AppendHeader("Content-Disposition", $"inline; filename=TureGoreGiderler_{ilk.Value:yyyyMMdd}_{son.Value:yyyyMMdd}.pdf");
                return File(byteInfo, "application/pdf");
            }
        }

        public ActionResult TureGoreGiderlerExcel(DateTime? ilk, DateTime? son, int? GiderTuruID)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null) return RedirectToAction("Login", "AnaSayfa");
            if (ilk == null || son == null || GiderTuruID == null) return RedirectToAction("TureGoreGiderler");

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(userCookie.Values["BinaAdi"]) ?? "";

            var giderler = GetTureGoreGiderlerList(BinaID, ilk.Value, son.Value, GiderTuruID.Value);
            decimal toplam = giderler.Sum(x => x.GiderTutar) ?? 0;
            string giderTuruAdi = db.GiderTurus
                .Where(x => x.GiderTuruID == GiderTuruID.Value)
                .Select(x => x.GiderTuruAdi)
                .FirstOrDefault() ?? "Seçili Kategori";

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Türe Göre Giderler");

                worksheet.Cell(1, 1).Value = $"{binaAdi.ToUpper()} - {giderTuruAdi.ToUpper()} GİDER RAPORU ({ilk.Value:dd.MM.yyyy} - {son.Value:dd.MM.yyyy})";
                worksheet.Range(1, 1, 1, 5).Merge().Style.Font.Bold = true;
                worksheet.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                worksheet.Cell(3, 1).Value = "TARİH";
                worksheet.Cell(3, 2).Value = "FİŞ NO";
                worksheet.Cell(3, 3).Value = "KATEGORİ";
                worksheet.Cell(3, 4).Value = "AÇIKLAMA";
                worksheet.Cell(3, 5).Value = "TUTAR";

                worksheet.Range(3, 1, 3, 5).Style.Font.Bold = true;
                worksheet.Range(3, 1, 3, 5).Style.Fill.BackgroundColor = XLColor.LightGray;

                int row = 4;
                foreach (var g in giderler)
                {
                    worksheet.Cell(row, 1).Value = g.GiderTarih.HasValue ? g.GiderTarih.Value.ToString("dd.MM.yyyy") : "";
                    worksheet.Cell(row, 2).Value = g.GiderNo;
                    worksheet.Cell(row, 3).Value = g.GiderTuruAdi ?? "";
                    worksheet.Cell(row, 4).Value = g.GiderAciklama ?? "";
                    worksheet.Cell(row, 5).Value = g.GiderTutar ?? 0m;
                    worksheet.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00 \"₺\"";
                    row++;
                }

                worksheet.Cell(row, 4).Value = "TOPLAM HARCAMA:";
                worksheet.Cell(row, 4).Style.Font.Bold = true;
                worksheet.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                worksheet.Cell(row, 5).Value = toplam;
                worksheet.Cell(row, 5).Style.Font.Bold = true;
                worksheet.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00 \"₺\"";

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(
                        stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        $"TureGoreGiderler_{ilk.Value:yyyyMMdd}_{son.Value:yyyyMMdd}.xlsx"
                    );
                }
            }
        }

        public ActionResult DevirBakiyeleri()
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {

                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "DevirBakiyeleri";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            ViewBag.Bakiyeler = BinaCacheHelper.GetOrCompute(db, BinaID, "DevirBakiyeleri_" + BinaID, () =>
                db.Kasas.AsNoTracking().Where(x => x.BinaID == BinaID).OrderByDescending(x => x.KasaID).ToList());
            return View();
        }
        public ActionResult TureGoreGelirGiderTarihBazli(DateTime? ilk, DateTime? son, string raporturu)
        {
            // 1. GÜVENLİK VE OTURUM KONTROLÜ
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            Session["Aktif"] = "TureGoreGelirGider";
            Sabit();

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            ViewBag.Yillar = RaporYillariGetir(BinaID);

            // View tarafında tarih inputlarının boş kalmaması için değerleri gönderiyoruz
            ViewBag.tarihdeger1 = ilk?.ToString("yyyy-MM-dd") ?? DateTime.Now.ToString("yyyy-MM-dd");
            ViewBag.tarihdeger2 = son?.ToString("yyyy-MM-dd") ?? DateTime.Now.ToString("yyyy-MM-dd");
            ViewBag.raporturu = raporturu;

            if (ilk != null && son != null && !string.IsNullOrEmpty(raporturu))
            {
                DateTime baslangic = ilk.Value.Date;
                DateTime bitis = son.Value.Date.AddDays(1).AddTicks(-1);

                // --- 2. FİLTRELEME VE LİSTELEME SORGULARI ---
                var giderQuery = db.GiderViews.Where(x => x.BinaID == BinaID && x.GiderTarih >= baslangic && x.GiderTarih <= bitis && x.Durum == "A");
                var tahsilatQuery = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= baslangic && x.TahsilatTarih <= bitis && x.Durum == "A");

                string satirTuru = (raporturu == "Demirbas") ? "E" : "A";

                if (raporturu == "Demirbas")
                {
                    giderQuery = giderQuery.Where(x => x.GiderTuruID == 6);
                    tahsilatQuery = tahsilatQuery.Where(x => x.DemirbasMi == true);
                }
                else // Aidat
                {
                    giderQuery = giderQuery.Where(x => x.GiderTuruID != 6);
                    tahsilatQuery = tahsilatQuery.Where(x => x.DemirbasMi == false);
                }

                ViewBag.Gider = giderQuery.OrderBy(x => x.GiderID).ToList();
                ViewBag.TahsilatGelir = tahsilatQuery.OrderBy(x => x.TahsilatID).ToList();

                // Makbuzlar: Sadece ilgili türe ait satırları (Aidat/Demirbaş) çekiyoruz ki tutarlar karışmasın
                var makbuzSatirQuery = db.MakbuzSatirViews.Where(x => x.BinaID == BinaID &&
                                                                 x.MabuzDurum == "A" &&
                                                                 x.EkMiAidatMi == satirTuru &&
                                                                 x.MakbuzTarihi >= baslangic &&
                                                                 x.MakbuzTarihi <= bitis);

                ViewBag.MakbuzGelir = makbuzSatirQuery.OrderBy(x => x.MakbuzID).ToList();

                // --- 3. KASA BAŞLANGIÇ BAKİYESİ (DEVİR) ---
                decimal baslangicBakiyesi = 0;
                var baslangicAyKasa = db.Kasas.FirstOrDefault(x => x.BinaID == BinaID && x.KasaYil == ilk.Value.Year && x.AyKodu == ilk.Value.Month);

                if (baslangicAyKasa != null)
                {
                    if (raporturu == "Demirbas") baslangicBakiyesi = baslangicAyKasa.KasaEk ?? 0;
                    else baslangicBakiyesi = baslangicAyKasa.KasaAidat ?? 0;
                }
                else
                {
                    var acilis = db.AcilisBakiyes.FirstOrDefault(x => x.BinaID == BinaID);
                    if (acilis != null)
                    {
                        if (raporturu == "Demirbas") baslangicBakiyesi = acilis.EkTutar ?? 0;
                        else baslangicBakiyesi = acilis.AidatTutar ?? 0;
                    }
                }

                // --- 4. ARALIK TOPLAMLARI (GÜVENLİ HESAPLAMA) ---
                // Liste üzerinden Sum alırken kayıt yoksa hata vermez ama IQueryable (SQL) tarafında (decimal?) cast şarttır.

                decimal aralikTahsilat = ((List<Tahsilat>)ViewBag.TahsilatGelir).Sum(x => x.TahsilatTutar ?? 0);
                decimal aralikGider = ((List<GiderView>)ViewBag.Gider).Sum(x => x.GiderTutar ?? 0);

                // Hata aldığın kritik yer burasıydı, bu şekilde düzelttim:
                decimal aralikMakbuz = makbuzSatirQuery.Sum(x => (decimal?)x.Tutar) ?? 0;

                // --- 5. SONUÇ HESAPLAMA ---
                decimal kasaMevcudu = (baslangicBakiyesi + aralikTahsilat + aralikMakbuz) - aralikGider;

                ViewBag.KasaBaslik = (raporturu == "Demirbas" ? "DEMİRBAŞ" : "AİDAT") + " KASA MEVCUDU";
                ViewBag.KasaTutar = kasaMevcudu;

                ViewBag.AralikGiderToplam = aralikGider;
                ViewBag.AralikMakbuzToplam = aralikMakbuz;
                ViewBag.AralikTahsilatToplam = aralikTahsilat;
            }

            return View();
        }
        public ActionResult TureGoreGelirPDF(DateTime? ilk, DateTime? son, string raporturu)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null) return RedirectToAction("Login", "AnaSayfa");

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdi"]);

            DateTime baslangic = ilk.Value.Date;
            DateTime bitis = son.Value.Date.AddDays(1).AddTicks(-1);

            // --- LİSTELEME SORGULARI ---
            var tahsilatQuery = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= baslangic && x.TahsilatTarih <= bitis && x.Durum == "A");
            string satirTuru = (raporturu == "Demirbas") ? "E" : "A";

            if (raporturu == "Demirbas") tahsilatQuery = tahsilatQuery.Where(x => x.DemirbasMi == true);
            else tahsilatQuery = tahsilatQuery.Where(x => x.DemirbasMi == false);

            var uygunMakbuzIDleri = db.MakbuzSatirs.Where(x => x.BinaID == BinaID && x.Durum == "A" && x.EkMiAidatMi == satirTuru).Select(x => x.MakbuzID).Distinct().ToList();
            var makbuzGelir = db.MakbuzViews.Where(x => x.BinaID == BinaID && x.MakbuzTarihi >= baslangic && x.MakbuzTarihi <= bitis && x.Durum == "A" && uygunMakbuzIDleri.Contains(x.MakbuzID)).OrderBy(x => x.MakbuzID).ToList();
            var tahsilatListesi = tahsilatQuery.OrderBy(x => x.TahsilatID).ToList();

            // --- KASA HESAPLAMA (DOĞRU MANTIK) ---
            decimal baslangicBakiyesi = 0;

            // 1. "ilk" tarihin ayındaki Kasa kaydına bak
            var baslangicAyKasa = db.Kasas.FirstOrDefault(x => x.BinaID == BinaID && x.KasaYil == ilk.Value.Year && x.AyKodu == ilk.Value.Month);

            if (baslangicAyKasa != null)
            {
                if (raporturu == "Demirbas") baslangicBakiyesi = baslangicAyKasa.KasaEk ?? 0;
                else baslangicBakiyesi = baslangicAyKasa.KasaAidat ?? 0;
            }
            else
            {
                // 2. Yoksa AcilisBakiye'ye git
                var acilis = db.AcilisBakiyes.FirstOrDefault(x => x.BinaID == BinaID);
                if (acilis != null)
                {
                    if (raporturu == "Demirbas") baslangicBakiyesi = acilis.EkTutar ?? 0;
                    else baslangicBakiyesi = acilis.AidatTutar ?? 0;
                }
            }

            // Seçilen aralıktaki toplamları hesapla (ViewBag'deki listelerden değil, yeniden sorgudan)
            decimal aralikTahsilat = tahsilatListesi.Sum(x => x.TahsilatTutar ?? 0);
            decimal aralikMakbuz = makbuzGelir.Sum(x => x.MabuzTutar ?? 0);

            // Gideri de hesaplamamız lazım ki kasayı bulabilelim (Listelemesek bile)
            var giderQuery = db.Giders.Where(x => x.BinaID == BinaID && x.GiderTarih >= baslangic && x.GiderTarih <= bitis && x.Durum == "A");
            if (raporturu == "Demirbas") giderQuery = giderQuery.Where(x => x.GiderTuruID == 6);
            else giderQuery = giderQuery.Where(x => x.GiderTuruID != 6);
            decimal aralikGider = giderQuery.Sum(x => (decimal?)x.GiderTutar) ?? 0;

            decimal kasaMevcudu = (baslangicBakiyesi + aralikTahsilat + aralikMakbuz) - aralikGider;

            // --- PDF OLUŞTURMA ---
            using (MemoryStream ms = new MemoryStream())
            {
                Document document = new Document(PageSize.A4, 25, 25, 25, 25);
                MemoryStream workStream = new MemoryStream();
                PdfWriter.GetInstance(document, workStream).CloseStream = false;
                document.Open();

                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont bf = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font titleFont = new Font(bf, 14, Font.BOLD);
                Font tableFont = new Font(bf, 9);
                Font boldTableFont = new Font(bf, 10, Font.BOLD);
                Font kasaFont = new Font(bf, 12, Font.BOLD);

                string baslikTur = (raporturu == "Demirbas") ? "DEMİRBAŞ GELİR" : "AİDAT GELİR";
                Paragraph title = new Paragraph($"{binaAdi} - {baslikTur} RAPORU", titleFont) { Alignment = Element.ALIGN_CENTER };
                document.Add(title);
                document.Add(new Paragraph($"Tarih Aralığı: {ilk?.ToString("dd/MM/yyyy")} - {son?.ToString("dd/MM/yyyy")}", tableFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph("\n"));

                // MAKBUZ TABLOSU
                if (makbuzGelir.Count > 0)
                {
                    document.Add(new Paragraph("Makbuz Gelirleri", boldTableFont));
                    PdfPTable table = new PdfPTable(4) { WidthPercentage = 100 };
                    table.SetWidths(new float[] { 2f, 3f, 2f, 2f });
                    table.AddCell(new PdfPCell(new Phrase("Makbuz No", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Tarih", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Daire", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Tutar", boldTableFont)));
                    foreach (var item in makbuzGelir)
                    {
                        table.AddCell(new PdfPCell(new Phrase(item.MakbuzNo.ToString(), tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.MakbuzTarihi.Value.ToString("dd/MM/yyyy"), tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.DaireNo.ToString(), tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.MabuzTutar.Value.ToString("N2"), tableFont)));
                    }
                    document.Add(table);
                    document.Add(new Paragraph($"Makbuz Toplam: {aralikMakbuz:N2} TL", boldTableFont) { Alignment = Element.ALIGN_RIGHT });
                    document.Add(new Paragraph("\n"));
                }

                // TAHSİLAT TABLOSU
                if (tahsilatListesi.Count > 0)
                {
                    document.Add(new Paragraph("Tahsilat Gelirleri", boldTableFont));
                    PdfPTable table = new PdfPTable(4) { WidthPercentage = 100 };
                    table.AddCell(new PdfPCell(new Phrase("No", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Tarih", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Açıklama", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Tutar", boldTableFont)));
                    foreach (var item in tahsilatListesi)
                    {
                        table.AddCell(new PdfPCell(new Phrase(item.TahsilatNo.ToString(), tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.TahsilatTarih.Value.ToString("dd/MM/yyyy"), tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.TahsilatAciklama, tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.TahsilatTutar.Value.ToString("N2"), tableFont)));
                    }
                    document.Add(table);
                    document.Add(new Paragraph($"Tahsilat Toplam: {aralikTahsilat:N2} TL", boldTableFont) { Alignment = Element.ALIGN_RIGHT });
                    document.Add(new Paragraph("\n"));
                }

                // KASA BİLGİSİ
                PdfPTable kasaTable = new PdfPTable(1) { WidthPercentage = 100 };
                string kasaBaslik = (raporturu == "Demirbas" ? "DEMİRBAŞ" : "AİDAT") + " KASA MEVCUDU";
                PdfPCell cellKasa = new PdfPCell(new Phrase($"{kasaBaslik}: {kasaMevcudu:N2} TL", kasaFont));
                cellKasa.HorizontalAlignment = Element.ALIGN_CENTER;
                cellKasa.BackgroundColor = iTextSharp.text.BaseColor.LIGHT_GRAY;
                cellKasa.Padding = 10;
                kasaTable.AddCell(cellKasa);
                document.Add(kasaTable);

                document.Close();
                byte[] byteInfo = workStream.ToArray();
                workStream.Write(byteInfo, 0, byteInfo.Length);
                workStream.Position = 0;

                Response.AppendHeader("Content-Disposition", "inline; filename=GelirRaporu.pdf");
                return File(workStream, "application/pdf");
            }
        }

        public ActionResult TureGoreGiderPDF(DateTime? ilk, DateTime? son, string raporturu)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null) return RedirectToAction("Login", "AnaSayfa");

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdi"]);

            DateTime baslangic = ilk.Value.Date;
            DateTime bitis = son.Value.Date.AddDays(1).AddTicks(-1);

            // --- GİDER SORGUSU ---
            var giderQuery = db.GiderViews.Where(x => x.BinaID == BinaID && x.GiderTarih >= baslangic && x.GiderTarih <= bitis && x.Durum == "A");
            string satirTuru = (raporturu == "Demirbas") ? "E" : "A";

            if (raporturu == "Demirbas") giderQuery = giderQuery.Where(x => x.GiderTuruID == 6);
            else giderQuery = giderQuery.Where(x => x.GiderTuruID != 6);

            var giderListesi = giderQuery.OrderBy(x => x.GiderID).ToList();

            // --- KASA HESAPLAMA (DOĞRU MANTIK) ---
            decimal baslangicBakiyesi = 0;
            var baslangicAyKasa = db.Kasas.FirstOrDefault(x => x.BinaID == BinaID && x.KasaYil == ilk.Value.Year && x.AyKodu == ilk.Value.Month);

            if (baslangicAyKasa != null)
            {
                if (raporturu == "Demirbas") baslangicBakiyesi = baslangicAyKasa.KasaEk ?? 0;
                else baslangicBakiyesi = baslangicAyKasa.KasaAidat ?? 0;
            }
            else
            {
                var acilis = db.AcilisBakiyes.FirstOrDefault(x => x.BinaID == BinaID);
                if (acilis != null)
                {
                    if (raporturu == "Demirbas") baslangicBakiyesi = acilis.EkTutar ?? 0;
                    else baslangicBakiyesi = acilis.AidatTutar ?? 0;
                }
            }

            // Aralıktaki Giderler
            decimal aralikGider = giderListesi.Sum(x => x.GiderTutar ?? 0);

            // Aralıktaki Gelirleri de hesaplamalıyız (Listelemesek bile)
            var tahsilatQuery = db.Tahsilats.Where(x => x.BinaID == BinaID && x.TahsilatTarih >= baslangic && x.TahsilatTarih <= bitis && x.Durum == "A");
            if (raporturu == "Demirbas") tahsilatQuery = tahsilatQuery.Where(x => x.DemirbasMi == true);
            else tahsilatQuery = tahsilatQuery.Where(x => x.DemirbasMi == false);
            decimal aralikTahsilat = tahsilatQuery.Sum(x => (decimal?)x.TahsilatTutar) ?? 0;

            decimal aralikMakbuz = (from m in db.Makbuzs
                                    join ms in db.MakbuzSatirs on m.MakbuzID equals ms.MakbuzID
                                    where m.BinaID == BinaID && m.Durum == "A"
                                          && m.MakbuzTarihi >= baslangic && m.MakbuzTarihi <= bitis
                                          && ms.Durum == "A" && ms.EkMiAidatMi == satirTuru
                                    select ms.Tutar).Sum() ?? 0;

            decimal kasaMevcudu = (baslangicBakiyesi + aralikTahsilat + aralikMakbuz) - aralikGider;

            // --- PDF OLUŞTURMA (Standart) ---
            using (MemoryStream ms = new MemoryStream())
            {
                Document document = new Document(PageSize.A4, 25, 25, 25, 25);
                MemoryStream workStream = new MemoryStream();
                PdfWriter.GetInstance(document, workStream).CloseStream = false;
                document.Open();

                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont bf = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font titleFont = new Font(bf, 14, Font.BOLD);
                Font tableFont = new Font(bf, 9);
                Font boldTableFont = new Font(bf, 10, Font.BOLD);
                Font kasaFont = new Font(bf, 12, Font.BOLD);

                string baslikTur = (raporturu == "Demirbas") ? "DEMİRBAŞ GİDER" : "AİDAT GİDER";
                Paragraph title = new Paragraph($"{binaAdi} - {baslikTur} RAPORU", titleFont) { Alignment = Element.ALIGN_CENTER };
                document.Add(title);
                document.Add(new Paragraph($"Tarih Aralığı: {ilk?.ToString("dd/MM/yyyy")} - {son?.ToString("dd/MM/yyyy")}", tableFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph("\n"));

                // GİDER TABLOSU
                if (giderListesi.Count > 0)
                {
                    document.Add(new Paragraph("Giderler", boldTableFont));
                    PdfPTable table = new PdfPTable(4) { WidthPercentage = 100 };
                    table.AddCell(new PdfPCell(new Phrase("No", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Tür", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Tarih", boldTableFont)));
                    table.AddCell(new PdfPCell(new Phrase("Tutar", boldTableFont)));
                    foreach (var item in giderListesi)
                    {
                        table.AddCell(new PdfPCell(new Phrase(item.GiderNo.ToString(), tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.GiderTuruAdi, tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.GiderTarih.Value.ToString("dd/MM/yyyy"), tableFont)));
                        table.AddCell(new PdfPCell(new Phrase(item.GiderTutar.Value.ToString("N2"), tableFont)));
                    }
                    document.Add(table);
                    document.Add(new Paragraph($"Gider Toplam: {aralikGider:N2} TL", boldTableFont) { Alignment = Element.ALIGN_RIGHT });
                    document.Add(new Paragraph("\n"));
                }

                // KASA BİLGİSİ
                PdfPTable kasaTable = new PdfPTable(1) { WidthPercentage = 100 };
                string kasaBaslik = (raporturu == "Demirbas" ? "DEMİRBAŞ" : "AİDAT") + " KASA MEVCUDU";
                PdfPCell cellKasa = new PdfPCell(new Phrase($"{kasaBaslik}: {kasaMevcudu:N2} TL", kasaFont));
                cellKasa.HorizontalAlignment = Element.ALIGN_CENTER;
                cellKasa.BackgroundColor = iTextSharp.text.BaseColor.LIGHT_GRAY;
                cellKasa.Padding = 10;
                kasaTable.AddCell(cellKasa);
                document.Add(kasaTable);

                document.Close();
                byte[] byteInfo = workStream.ToArray();
                workStream.Write(byteInfo, 0, byteInfo.Length);
                workStream.Position = 0;

                Response.AppendHeader("Content-Disposition", "inline; filename=GiderRaporu.pdf");
                return File(workStream, "application/pdf");
            }
        }


        private class YillikGiderCacheDto
        {
            public List<int> Yillar { get; set; }
            public int SeciliYil { get; set; }
            public List<GiderView> Giderler { get; set; }
            public List<GiderTuru> GiderTurleri { get; set; }
            public decimal ToplamGider { get; set; }
        }

        public ActionResult YillikTureGoreGiderler(int? Yil)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "YillikTureGoreGiderler";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            string key = string.Format("YillikGider_{0}_{1}", BinaID, Yil ?? 0);
            var c = BinaCacheHelper.GetOrCompute(db, BinaID, key, () =>
            {
                var yillar = RaporYillariGetir(BinaID);
                int seciliYil = Yil ?? (yillar.Contains(DateTime.Now.Year) ? DateTime.Now.Year : yillar.FirstOrDefault());

                var giderler = db.GiderViews.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.GiderTarih.Value.Year == seciliYil && x.Durum == "A")
                    .OrderBy(x => x.GiderTuruID)
                    .ThenBy(x => x.GiderTarih)
                    .ToList();

                var giderTurleri = db.GiderTurus.AsNoTracking().OrderBy(x => x.GiderTuruAdi).ToList();

                return new YillikGiderCacheDto
                {
                    Yillar = yillar,
                    SeciliYil = seciliYil,
                    Giderler = giderler,
                    GiderTurleri = giderTurleri,
                    ToplamGider = giderler.Sum(x => x.GiderTutar) ?? 0
                };
            });

            ViewBag.Yillar = c.Yillar;
            ViewBag.Yil = c.SeciliYil;
            ViewBag.Giderler = c.Giderler;
            ViewBag.GiderTurleri = c.GiderTurleri;
            ViewBag.ToplamGider = c.ToplamGider;

            return View();
        }

        public ActionResult YillikTureGoreGiderlerPDF(int? Yil)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null) return RedirectToAction("Login", "AnaSayfa");

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdi"]);
            
            if (Yil == null) Yil = DateTime.Now.Year;

            var giderler = db.GiderViews
                .Where(x => x.BinaID == BinaID && x.GiderTarih.Value.Year == Yil && x.Durum == "A")
                .OrderBy(x => x.GiderTuruID)
                .ThenBy(x => x.GiderTarih)
                .ToList();
                
            var giderTurleri = db.GiderTurus.OrderBy(x => x.GiderTuruAdi).ToList();
            
            using (MemoryStream ms = new MemoryStream())
            {
                Document document = new Document(PageSize.A4, 25, 25, 25, 25);
                PdfWriter writer = PdfWriter.GetInstance(document, ms);
                document.Open();

                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont bf = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font titleFont = new Font(bf, 14, Font.BOLD);
                Font subTitleFont = new Font(bf, 12, Font.BOLD);
                Font tableFont = new Font(bf, 9);
                Font boldTableFont = new Font(bf, 10, Font.BOLD);

                string currentDateTime = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
                Paragraph dateTimeParagraph = new Paragraph($"ÇIKTI TARİHİ: {currentDateTime}", tableFont)
                {
                    Alignment = Element.ALIGN_RIGHT
                };
                document.Add(dateTimeParagraph);

                document.Add(new Paragraph(binaAdi, titleFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph($"{Yil} YILI GİDERLERİ", subTitleFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph("\n"));

                decimal genelToplam = 0;

                int i = 1;
                foreach (var tur in giderTurleri)
                {
                    var turGiderleri = giderler.Where(x => x.GiderTuruID == tur.GiderTuruID).ToList();
                    decimal turToplam = turGiderleri.Sum(x => x.GiderTutar) ?? 0;
                    
                    if (turGiderleri.Any())
                    {
                        PdfPTable table = new PdfPTable(4);
                        table.WidthPercentage = 100;
                        table.SetWidths(new float[] { 8f, 55f, 15f, 22f });
                        table.HeaderRows = 2; // Keeps title and headers repeating on new pages

                        // Group Title Row (No Border)
                        PdfPCell titleCell = new PdfPCell(new Phrase($"{i}. {tur.GiderTuruAdi.ToUpper()}", boldTableFont));
                        titleCell.Colspan = 4;
                        titleCell.Border = iTextSharp.text.Rectangle.NO_BORDER;
                        titleCell.PaddingTop = 15f;
                        titleCell.PaddingBottom = 8f;
                        table.AddCell(titleCell);

                        // Column Headers
                        PdfPCell h1 = new PdfPCell(new Phrase("S.No", boldTableFont)) { BackgroundColor = iTextSharp.text.BaseColor.LIGHT_GRAY, HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 };
                        PdfPCell h2 = new PdfPCell(new Phrase("Açıklama", boldTableFont)) { BackgroundColor = iTextSharp.text.BaseColor.LIGHT_GRAY, HorizontalAlignment = Element.ALIGN_LEFT, Padding = 5 };
                        PdfPCell h3 = new PdfPCell(new Phrase("Tarih", boldTableFont)) { BackgroundColor = iTextSharp.text.BaseColor.LIGHT_GRAY, HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 };
                        PdfPCell h4 = new PdfPCell(new Phrase("Tutar", boldTableFont)) { BackgroundColor = iTextSharp.text.BaseColor.LIGHT_GRAY, HorizontalAlignment = Element.ALIGN_RIGHT, Padding = 5 };
                        table.AddCell(h1); table.AddCell(h2); table.AddCell(h3); table.AddCell(h4);

                        int sNo = 1;
                        foreach (var g in turGiderleri)
                        {
                            PdfPCell c1 = new PdfPCell(new Phrase(sNo.ToString(), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 };
                            PdfPCell c2 = new PdfPCell(new Phrase(g.GiderAciklama, tableFont)) { HorizontalAlignment = Element.ALIGN_LEFT, Padding = 4 };
                            PdfPCell c3 = new PdfPCell(new Phrase(g.GiderTarih.Value.ToString("dd.MM.yyyy"), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 };
                            PdfPCell c4 = new PdfPCell(new Phrase($"{g.GiderTutar.Value.ToString("N2")} TL", tableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT, Padding = 4 };
                            table.AddCell(c1); table.AddCell(c2); table.AddCell(c3); table.AddCell(c4);
                            sNo++;
                        }

                        PdfPCell totLbl = new PdfPCell(new Phrase("Ara Toplam", boldTableFont)) { Colspan = 3, HorizontalAlignment = Element.ALIGN_RIGHT, BackgroundColor = new iTextSharp.text.BaseColor(245, 245, 245), Padding = 5 };
                        PdfPCell totVal = new PdfPCell(new Phrase($"{turToplam.ToString("N2")} TL", boldTableFont)) { HorizontalAlignment = Element.ALIGN_RIGHT, BackgroundColor = new iTextSharp.text.BaseColor(245, 245, 245), Padding = 5 };
                        table.AddCell(totLbl);
                        table.AddCell(totVal);

                        document.Add(table);
                        i++;
                        genelToplam += turToplam;
                    }
                }
                
                document.Add(new Paragraph("\n"));
                Paragraph dipnot = new Paragraph($"{Yil} YILI TOPLAM GİDERLER {genelToplam.ToString("N2")} TL", titleFont) { Alignment = Element.ALIGN_CENTER };
                document.Add(dipnot);

                document.Close();
                
                byte[] byteInfo = ms.ToArray();
                Response.AppendHeader("Content-Disposition", $"inline; filename=YillikTureGoreGiderler_{Yil}.pdf");
                return File(byteInfo, "application/pdf");
            }
        }

        // ============================================================
        //  EN SADIK AİDAT ÖDEYENLER (Yıl Bazlı Sıralama & Puanlama)
        // ============================================================

        // Yalnızca düz ay adlarını kabul eder ("Mayıs - 2", "Mayıs - 3" gibi ek aidat partilerini hariç tutar).
        private int DuzAyKoduBul(string ayAdi)
        {
            if (string.IsNullOrWhiteSpace(ayAdi)) return 0;
            switch (ayAdi.Trim().ToLower(new System.Globalization.CultureInfo("tr-TR")))
            {
                case "ocak": return 1;
                case "şubat": return 2;
                case "mart": return 3;
                case "nisan": return 4;
                case "mayıs": return 5;
                case "haziran": return 6;
                case "temmuz": return 7;
                case "ağustos": return 8;
                case "eylül": return 9;
                case "ekim": return 10;
                case "kasım": return 11;
                case "aralık": return 12;
                default: return 0;
            }
        }

        private List<SadikOdeyenListe> SadikOdeyenleriHesapla(int BinaID, int seciliYil)
        {
            var daireler = db.Dairelers.AsNoTracking()
                .Where(x => x.BinaID == BinaID)
                .OrderBy(x => x.DaireNo)
                .ToList();

            var yilAidatlari = db.Aidats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.AidatYil == seciliYil && (x.Durum == "A" || x.Durum == "P"))
                .ToList()
                .Where(x => DuzAyKoduBul(x.AidatAy) > 0)
                .ToList();

            var yillikPesinDaireIDler = new HashSet<int>(
                db.PesinOdemelers.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Yil == seciliYil)
                    .Select(x => x.DaireID)
                    .ToList()
            );

            // Seçili yıla ait aidat makbuz satırları ve makbuz tarihleri (tek sorguda)
            var makbuzSatirlari = db.MakbuzSatirs.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.EkMiAidatMi == "A" && x.YilAdi == seciliYil && x.DaireID != null && x.MakbuzID != null)
                .ToList();

            var makbuzIDler = makbuzSatirlari.Select(x => x.MakbuzID.Value).Distinct().ToList();
            var makbuzTarihMap = db.Makbuzs.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.MakbuzTarihi != null && makbuzIDler.Contains(x.MakbuzID))
                .ToDictionary(x => x.MakbuzID, x => x.MakbuzTarihi.Value);

            var aidatByDaireNo = yilAidatlari
                .Where(x => x.DaireNo != null)
                .GroupBy(x => x.DaireNo.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            // (DaireID, AyKodu) -> en erken makbuz tarihi
            var odemeTarihMap = new Dictionary<Tuple<int, int>, DateTime>();
            foreach (var ms in makbuzSatirlari)
            {
                DateTime mTarih;
                if (!makbuzTarihMap.TryGetValue(ms.MakbuzID.Value, out mTarih)) continue;
                int ayKodu = DuzAyKoduBul(ms.AyAdi);
                if (ayKodu == 0) continue;

                var key = Tuple.Create(ms.DaireID.Value, ayKodu);
                DateTime mevcut;
                if (!odemeTarihMap.TryGetValue(key, out mevcut) || mTarih < mevcut)
                {
                    odemeTarihMap[key] = mTarih;
                }
            }

            var sonuc = new List<SadikOdeyenListe>();

            foreach (var d in daireler)
            {
                int daireNo = d.DaireNo ?? 0;
                bool yillikPesin = yillikPesinDaireIDler.Contains(d.DaireID);
                List<Aidat> dAidatlar;
                aidatByDaireNo.TryGetValue(daireNo, out dAidatlar);
                if (dAidatlar == null) dAidatlar = new List<Aidat>();

                int toplam = dAidatlar.Count;
                int odenen = dAidatlar.Count(x => x.Durum == "P");
                int odenmeyen = dAidatlar.Count(x => x.Durum == "A");
                decimal odenenTutar = dAidatlar.Where(x => x.Durum == "P").Sum(x => x.AidatTutar ?? 0);

                if (yillikPesin)
                {
                    sonuc.Add(new SadikOdeyenListe
                    {
                        DaireID = d.DaireID,
                        DaireNo = daireNo,
                        AdSoyad = d.AdSoyad,
                        DaireDurum = d.DaireDurum,
                        ToplamAidatSayisi = toplam,
                        OdenenSayisi = odenen,
                        ZamanindaSayisi = odenen,
                        GecikmeliSayisi = 0,
                        OdenmeyenSayisi = 0,
                        ToplamOdenenTutar = odenenTutar,
                        YillikPesinMi = true,
                        OrtalamaOdemeGunu = -30,
                        Puan = 100.0,
                        Seviye = "Yıllık Peşin",
                        HizOzeti = "Yıllık peşin ödedi"
                    });
                    continue;
                }

                if (toplam == 0)
                {
                    sonuc.Add(new SadikOdeyenListe
                    {
                        DaireID = d.DaireID,
                        DaireNo = daireNo,
                        AdSoyad = d.AdSoyad,
                        DaireDurum = d.DaireDurum,
                        ToplamAidatSayisi = 0,
                        OdenenSayisi = 0,
                        OdenmeyenSayisi = 0,
                        ToplamOdenenTutar = 0,
                        YillikPesinMi = false,
                        OrtalamaOdemeGunu = null,
                        Puan = 0,
                        Seviye = "Kayıt Yok",
                        HizOzeti = "Aidat kaydı yok"
                    });
                    continue;
                }

                // Her ay gün bazlı zamanındalık üzerinden puanlanır:
                // - Ay başlamadan / ayın 1'inde: 1.00
                // - Kendi ayı içinde (2'si..son günü): 0.99 .. 0.85
                // - Ay bittikten sonra gün bazlı yumuşak düşüş (1-5 gün: 0.82..0.74, 6-15 gün: 0.72..0.55, 16-30 gün: 0.53..0.35, 31-60 gün: 0.34..0.15, 60+ gün: 0.05)
                // - Hiç açık borcu kalmayanlara +3 borçsuzluk bonusu (en fazla 100)
                double ayPuanToplam = 0;
                int zamanindaSayisi = 0;
                int gecikmeliSayisi = 0;
                var zamanindaFarkGunler = new List<double>();
                var gecikmeliTarihSayaci = new Dictionary<DateTime, int>();

                foreach (var a in dAidatlar.Where(x => x.Durum == "P"))
                {
                    int ayKodu = DuzAyKoduBul(a.AidatAy);
                    DateTime mTarih;
                    if (ayKodu > 0 && odemeTarihMap.TryGetValue(Tuple.Create(d.DaireID, ayKodu), out mTarih))
                    {
                        DateTime donemBasi = new DateTime(seciliYil, ayKodu, 1);
                        DateTime donemSonu = new DateTime(seciliYil, ayKodu, DateTime.DaysInMonth(seciliYil, ayKodu));
                        double farkGun = (mTarih.Date - donemBasi).TotalDays;
                        double gecikmeGun = (mTarih.Date - donemSonu).TotalDays;

                        double aySkoru;
                        if (farkGun <= 0)
                        {
                            zamanindaSayisi++;
                            zamanindaFarkGunler.Add(farkGun);
                            aySkoru = 1.0; // Ay başlamadan / ayın 1'inde
                        }
                        else if (gecikmeGun <= 0)
                        {
                            zamanindaSayisi++;
                            zamanindaFarkGunler.Add(farkGun);
                            aySkoru = 1.0 - 0.15 * Math.Min(1.0, farkGun / 30.0); // Ay içinde (0.99 .. 0.85)
                        }
                        else if (gecikmeGun <= 5)
                        {
                            // 1-5 gün gecikme (ör. ayın 1'i-5'i arası telafi): hafif düşüş (0.82 .. 0.74)
                            zamanindaSayisi++;
                            zamanindaFarkGunler.Add(farkGun);
                            aySkoru = 0.82 - (gecikmeGun - 1.0) * 0.02;
                        }
                        else
                        {
                            gecikmeliSayisi++;
                            int adet;
                            gecikmeliTarihSayaci.TryGetValue(mTarih.Date, out adet);
                            gecikmeliTarihSayaci[mTarih.Date] = adet + 1;

                            if (gecikmeGun <= 15)
                                aySkoru = 0.72 - ((gecikmeGun - 6.0) / 9.0) * 0.17; // 6-15 gün (0.72 .. 0.55)
                            else if (gecikmeGun <= 30)
                                aySkoru = 0.53 - ((gecikmeGun - 16.0) / 14.0) * 0.18; // 16-30 gün (0.53 .. 0.35)
                            else if (gecikmeGun <= 60)
                                aySkoru = 0.34 - ((gecikmeGun - 31.0) / 29.0) * 0.19; // 31-60 gün (0.34 .. 0.15)
                            else
                                aySkoru = 0.05; // 60+ gün gecikmeli (birikmiş/toplu)
                        }

                        ayPuanToplam += aySkoru;
                    }
                    else
                    {
                        // Makbuz tarihi eşleşmeyen eski/manuel ödenmiş kayıtlar için nötr puan
                        zamanindaSayisi++;
                        ayPuanToplam += 0.80;
                    }
                }

                bool topluGecikmeliVar = gecikmeliTarihSayaci.Values.Any(c => c >= 2);
                double hamPuan = 100.0 * (ayPuanToplam / toplam);
                if (odenmeyen == 0 && odenen > 0)
                {
                    hamPuan += 3.0; // Yıl içi tüm borcunu kapatanlara borçsuzluk bonusu
                }
                double toplamPuan = Math.Round(Math.Min(100.0, Math.Max(0.0, hamPuan)), 1);

                double? ortGun = zamanindaFarkGunler.Any() ? Math.Round(zamanindaFarkGunler.Average(), 1) : (double?)null;
                string hizOzeti;
                if (odenen == 0)
                {
                    hizOzeti = "Ödeme yok";
                }
                else if (gecikmeliSayisi > 0)
                {
                    hizOzeti = topluGecikmeliVar
                        ? $"Toplu · {gecikmeliSayisi} ay gecikmeli"
                        : $"{gecikmeliSayisi} ay gecikmeli";
                }
                else if (!ortGun.HasValue)
                {
                    hizOzeti = "Tarih bilgisi yok";
                }
                else if (ortGun.Value < 0)
                {
                    hizOzeti = $"{Math.Abs(Math.Round(ortGun.Value))} gün erken";
                }
                else
                {
                    int ayinGunu = (int)Math.Round(ortGun.Value) + 1;
                    hizOzeti = $"Ort. ayın {ayinGunu}. günü";
                }

                string seviye;
                if (toplamPuan >= 90 && gecikmeliSayisi == 0 && odenmeyen == 0) seviye = "Altın Sadakat";
                else if (toplamPuan >= 75 && gecikmeliSayisi <= 1 && odenmeyen == 0) seviye = "Gümüş Sadakat";
                else if ((toplamPuan >= 60 && odenmeyen == 0 && !topluGecikmeliVar) || (toplamPuan >= 65 && gecikmeliSayisi <= 2 && !topluGecikmeliVar)) seviye = "Düzenli";
                else if (topluGecikmeliVar) seviye = "Toplu (Gecikmeli)";
                else seviye = "Gecikmeli";

                sonuc.Add(new SadikOdeyenListe
                {
                    DaireID = d.DaireID,
                    DaireNo = daireNo,
                    AdSoyad = d.AdSoyad,
                    DaireDurum = d.DaireDurum,
                    ToplamAidatSayisi = toplam,
                    OdenenSayisi = odenen,
                    ZamanindaSayisi = zamanindaSayisi,
                    GecikmeliSayisi = gecikmeliSayisi,
                    OdenmeyenSayisi = odenmeyen,
                    ToplamOdenenTutar = odenenTutar,
                    YillikPesinMi = false,
                    OrtalamaOdemeGunu = gecikmeliSayisi > 0 ? (double?)(100 + gecikmeliSayisi) : ortGun,
                    Puan = toplamPuan,
                    Seviye = seviye,
                    HizOzeti = hizOzeti
                });
            }

            // Sıralama: Kaydı olanlar önce, sonra puan (azalan), açık ay (artan), gecikmeli ay (artan), ortalama gün (artan), daire no (artan)
            var sirali = sonuc
                .OrderByDescending(x => x.YillikPesinMi || x.ToplamAidatSayisi > 0)
                .ThenByDescending(x => x.Puan)
                .ThenBy(x => x.OdenmeyenSayisi)
                .ThenBy(x => x.GecikmeliSayisi)
                .ThenBy(x => x.OrtalamaOdemeGunu ?? double.MaxValue)
                .ThenBy(x => x.DaireNo)
                .ToList();

            for (int i = 0; i < sirali.Count; i++)
            {
                sirali[i].Sira = i + 1;
            }

            return sirali;
        }

        private class EnSadikCacheDto
        {
            public List<int> Yillar { get; set; }
            public int SeciliYil { get; set; }
            public List<SadikOdeyenListe> Liste { get; set; }
            public int ToplamDaire { get; set; }
            public int TamOdeyenSayisi { get; set; }
            public double OrtalamaPuan { get; set; }
            public double EnYuksekPuan { get; set; }
        }

        public ActionResult EnSadikOdeyenler(int? Yil)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }
            Session["Aktif"] = "EnSadikOdeyenler";
            Sabit();
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            string key = string.Format("EnSadik_{0}_{1}", BinaID, Yil ?? 0);
            var c = BinaCacheHelper.GetOrCompute(db, BinaID, key, () =>
            {
                var yillar = RaporYillariGetir(BinaID);
                int seciliYil = Yil ?? (yillar.Contains(DateTime.Now.Year) ? DateTime.Now.Year : yillar.FirstOrDefault());

                var liste = SadikOdeyenleriHesapla(BinaID, seciliYil);
                var katilanlar = liste.Where(x => x.YillikPesinMi || x.ToplamAidatSayisi > 0).ToList();

                return new EnSadikCacheDto
                {
                    Yillar = yillar,
                    SeciliYil = seciliYil,
                    Liste = liste,
                    ToplamDaire = katilanlar.Count,
                    TamOdeyenSayisi = katilanlar.Count(x => x.OdenmeyenSayisi == 0),
                    OrtalamaPuan = katilanlar.Any() ? Math.Round(katilanlar.Average(x => x.Puan), 1) : 0,
                    EnYuksekPuan = katilanlar.Any() ? katilanlar.Max(x => x.Puan) : 0
                };
            });

            ViewBag.Yillar = c.Yillar;
            ViewBag.Yil = c.SeciliYil;
            ViewBag.Liste = c.Liste;
            ViewBag.ToplamDaire = c.ToplamDaire;
            ViewBag.TamOdeyenSayisi = c.TamOdeyenSayisi;
            ViewBag.OrtalamaPuan = c.OrtalamaPuan;
            ViewBag.EnYuksekPuan = c.EnYuksekPuan;

            return View();
        }

        public ActionResult EnSadikOdeyenlerPDF(int? Yil)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null) return RedirectToAction("Login", "AnaSayfa");

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(Request.Cookies["KullaniciBilgileri"]["BinaAdi"]);

            int seciliYil = Yil ?? DateTime.Now.Year;
            var liste = SadikOdeyenleriHesapla(BinaID, seciliYil);

            using (MemoryStream ms = new MemoryStream())
            {
                Document document = new Document(PageSize.A4, 25, 25, 25, 25);
                PdfWriter.GetInstance(document, ms);
                document.Open();

                string arialFontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                BaseFont bf = BaseFont.CreateFont(arialFontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font titleFont = new Font(bf, 14, Font.BOLD);
                Font subTitleFont = new Font(bf, 11, Font.BOLD);
                Font tableFont = new Font(bf, 9);
                Font boldTableFont = new Font(bf, 9, Font.BOLD);

                document.Add(new Paragraph($"ÇIKTI TARİHİ: {DateTime.Now:dd/MM/yyyy HH:mm}", tableFont) { Alignment = Element.ALIGN_RIGHT });
                document.Add(new Paragraph(binaAdi, titleFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph($"{seciliYil} YILI EN SADIK AİDAT ÖDEYENLER SIRALAMASI", subTitleFont) { Alignment = Element.ALIGN_CENTER });
                document.Add(new Paragraph("\n"));

                PdfPTable table = new PdfPTable(6);
                table.WidthPercentage = 100;
                table.SetWidths(new float[] { 8f, 10f, 28f, 16f, 22f, 16f });
                table.HeaderRows = 1;

                string[] headers = { "Sıra", "Daire", "Ad Soyad", "Ödenen Ay", "Ödeme Hızı", "Puan / Durum" };
                int[] aligns = { Element.ALIGN_CENTER, Element.ALIGN_CENTER, Element.ALIGN_LEFT, Element.ALIGN_CENTER, Element.ALIGN_CENTER, Element.ALIGN_CENTER };
                for (int h = 0; h < headers.Length; h++)
                {
                    table.AddCell(new PdfPCell(new Phrase(headers[h], boldTableFont))
                    {
                        BackgroundColor = BaseColor.LIGHT_GRAY,
                        HorizontalAlignment = aligns[h],
                        Padding = 5
                    });
                }

                foreach (var item in liste)
                {
                    string ayText = item.YillikPesinMi ? "Tüm Yıl" : $"{item.OdenenSayisi} / {item.ToplamAidatSayisi}";
                    string puanText = item.ToplamAidatSayisi == 0 && !item.YillikPesinMi
                        ? "-"
                        : $"{item.Puan:0.0} ({item.Seviye})";

                    table.AddCell(new PdfPCell(new Phrase(item.Sira.ToString(), boldTableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase(item.DaireNo.ToString(), tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase(item.AdSoyad ?? "", tableFont)) { HorizontalAlignment = Element.ALIGN_LEFT, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase(ayText, tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase(item.HizOzeti, tableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
                    table.AddCell(new PdfPCell(new Phrase(puanText, boldTableFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
                }

                document.Add(table);
                document.Close();

                byte[] byteInfo = ms.ToArray();
                Response.AppendHeader("Content-Disposition", $"inline; filename=EnSadikOdeyenler_{seciliYil}.pdf");
                return File(byteInfo, "application/pdf");
            }
        }

        public ActionResult EnSadikOdeyenlerExcel(int? Yil)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null) return RedirectToAction("Login", "AnaSayfa");

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            string binaAdi = HttpUtility.UrlDecode(userCookie.Values["BinaAdi"]) ?? "";

            int seciliYil = Yil ?? DateTime.Now.Year;
            var liste = SadikOdeyenleriHesapla(BinaID, seciliYil);

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("En Sadık Ödeyenler");

                worksheet.Cell(1, 1).Value = $"{binaAdi.ToUpper()} - {seciliYil} YILI EN SADIK AİDAT ÖDEYENLER SIRALAMASI";
                worksheet.Range(1, 1, 1, 7).Merge().Style.Font.Bold = true;
                worksheet.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                worksheet.Cell(3, 1).Value = "SIRA";
                worksheet.Cell(3, 2).Value = "DAİRE NO";
                worksheet.Cell(3, 3).Value = "AD SOYAD";
                worksheet.Cell(3, 4).Value = "ÖDENEN / TOPLAM AY";
                worksheet.Cell(3, 5).Value = "ÖDEME HIZI";
                worksheet.Cell(3, 6).Value = "PUAN";
                worksheet.Cell(3, 7).Value = "SEVİYE";

                worksheet.Range(3, 1, 3, 7).Style.Font.Bold = true;
                worksheet.Range(3, 1, 3, 7).Style.Fill.BackgroundColor = XLColor.LightGray;

                int row = 4;
                foreach (var item in liste)
                {
                    string ayText = item.YillikPesinMi ? "Tüm Yıl Peşin" : (item.ToplamAidatSayisi == 0 ? "-" : $"{item.OdenenSayisi} / {item.ToplamAidatSayisi}");

                    worksheet.Cell(row, 1).Value = item.Sira;
                    worksheet.Cell(row, 2).Value = item.DaireNo;
                    worksheet.Cell(row, 3).Value = item.AdSoyad ?? "";
                    worksheet.Cell(row, 4).Value = ayText;
                    worksheet.Cell(row, 5).Value = item.HizOzeti ?? "";
                    worksheet.Cell(row, 6).Value = item.ToplamAidatSayisi == 0 && !item.YillikPesinMi ? 0 : item.Puan;
                    worksheet.Cell(row, 6).Style.NumberFormat.Format = "0.0";
                    worksheet.Cell(row, 7).Value = item.Seviye ?? "";
                    row++;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(
                        stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        $"EnSadikOdeyenler_{seciliYil}.xlsx"
                    );
                }
            }
        }

        private static string AnalizMetinNormalize(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            return s.Trim().ToLowerInvariant()
                .Replace("ı", "i").Replace("İ", "i")
                .Replace("ş", "s").Replace("Ş", "s")
                .Replace("ğ", "g").Replace("Ğ", "g")
                .Replace("ü", "u").Replace("Ü", "u")
                .Replace("ö", "o").Replace("Ö", "o")
                .Replace("ç", "c").Replace("Ç", "c");
        }

        private static readonly HashSet<string> AnalizAyKelimeleri = new HashSet<string>
        {
            "ocak", "subat", "mart", "nisan", "mayis", "haziran",
            "temmuz", "agustos", "eylul", "ekim", "kasim", "aralik",
            "ay", "ayi", "aylik", "faturasi", "fatura", "odemesi", "odeme", "bedeli", "gideri"
        };

        private static List<string> AnalizAnlamliKelimeler(string norm)
        {
            if (string.IsNullOrWhiteSpace(norm)) return new List<string>();
            var parcalar = norm.Split(new[] { ' ', '-', '_', '/', '.', ',', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
            var sonuc = new List<string>();
            foreach (var p in parcalar)
            {
                if (p.Length < 3) continue;
                if (AnalizAyKelimeleri.Contains(p)) continue;
                bool sadeceRakam = true;
                for (int i = 0; i < p.Length; i++)
                {
                    if (!char.IsDigit(p[i])) { sadeceRakam = false; break; }
                }
                if (!sadeceRakam) sonuc.Add(p);
            }
            return sonuc.Distinct().ToList();
        }

        private static int? BenzerSabitGiderBul(Gider g, List<SabitGider> tumSabitler)
        {
            string gNorm = AnalizMetinNormalize(g.GiderAciklama);
            if (string.IsNullOrEmpty(gNorm)) return null;

            // 1. Birebir normalize eşleşme
            foreach (var s in tumSabitler)
            {
                string sNorm = AnalizMetinNormalize(s.GiderAciklama);
                if (!string.IsNullOrEmpty(sNorm) && sNorm == gNorm)
                    return s.SabitGiderID;
            }

            // 2. İçerme (contains) eşleşmesi (ör. "Asansör Bakım" vs "Asansör Bakımı Ocak 2026")
            foreach (var s in tumSabitler)
            {
                string sNorm = AnalizMetinNormalize(s.GiderAciklama);
                if (sNorm.Length >= 4 && gNorm.Length >= 4 && (gNorm.Contains(sNorm) || sNorm.Contains(gNorm)))
                    return s.SabitGiderID;
            }

            // 3. Anlamlı kelime örtüşmesi
            var gKelimeler = AnalizAnlamliKelimeler(gNorm);
            if (!gKelimeler.Any()) return null;

            int? enIyiId = null;
            double enIyiSkor = 0;

            foreach (var s in tumSabitler)
            {
                var sKelimeler = AnalizAnlamliKelimeler(AnalizMetinNormalize(s.GiderAciklama));
                if (!sKelimeler.Any()) continue;

                int ortak = gKelimeler.Count(gk => sKelimeler.Any(sk => sk == gk || (sk.Length >= 4 && gk.Length >= 4 && (sk.Contains(gk) || gk.Contains(sk)))));
                if (ortak == 0) continue;

                double oran = (double)ortak / Math.Max(gKelimeler.Count, sKelimeler.Count);
                bool ayniTur = g.GiderTuruID.HasValue && s.GiderTuruID.HasValue && g.GiderTuruID.Value == s.GiderTuruID.Value;
                double esik = ayniTur ? 0.50 : 0.70;

                if (oran >= esik && oran > enIyiSkor)
                {
                    enIyiSkor = oran;
                    enIyiId = s.SabitGiderID;
                }
            }

            return enIyiId;
        }

        private static bool AnalizDemirbasMi(int? giderTuruId, string turAdi)
        {
            if (giderTuruId == 6) return true;
            if (string.IsNullOrWhiteSpace(turAdi)) return false;
            return AnalizMetinNormalize(turAdi).Contains("demirba");
        }

        private decimal TarihliKasaHesapla(int BinaID, DateTime? hedefTarih, out decimal aidatKasa, out decimal demirbasKasa, out string kaynakBilgi)
        {
            DateTime? bitis = hedefTarih.HasValue ? hedefTarih.Value.Date : (DateTime?)null;

            var kasaSorgu = db.Kasas.AsNoTracking().Where(x => x.BinaID == BinaID);
            if (bitis.HasValue)
            {
                int y = bitis.Value.Year;
                int m = bitis.Value.Month;
                kasaSorgu = kasaSorgu.Where(x => (x.KasaYil < y) || (x.KasaYil == y && x.AyKodu <= m));
            }

            var bazKasa = kasaSorgu
                .OrderByDescending(x => x.KasaYil)
                .ThenByDescending(x => x.AyKodu)
                .FirstOrDefault();

            decimal baslangicToplam;
            decimal baslangicEk;
            DateTime? baslangicTarih = null;

            if (bazKasa != null)
            {
                baslangicToplam = bazKasa.KasaToplam ?? 0m;
                baslangicEk = bazKasa.KasaEk ?? 0m;
                int ky = bazKasa.KasaYil ?? DateTime.Now.Year;
                int ka = Math.Max(1, Math.Min(12, bazKasa.AyKodu ?? 1));
                baslangicTarih = new DateTime(ky, ka, 1);
                kaynakBilgi = $"{bazKasa.KasaAy} {ky} devir bakiyesi baz alındı";
            }
            else
            {
                var acilis = db.AcilisBakiyes.AsNoTracking().FirstOrDefault(x => x.BinaID == BinaID);
                baslangicToplam = acilis?.ToplamTutar ?? 0m;
                baslangicEk = acilis?.EkTutar ?? 0m;
                kaynakBilgi = "Açılış bakiyesi baz alındı (önceki dönem kasası yok)";
            }

            var makbuzQuery = from ms in db.MakbuzSatirs.AsNoTracking()
                              join m in db.Makbuzs.AsNoTracking() on ms.MakbuzID equals m.MakbuzID
                              where m.BinaID == BinaID && m.Durum == "A" && ms.Durum == "A" && m.MakbuzTarihi != null
                              select new { m.MakbuzTarihi, ms.Tutar, ms.EkMiAidatMi };

            if (baslangicTarih.HasValue)
                makbuzQuery = makbuzQuery.Where(x => x.MakbuzTarihi.Value >= baslangicTarih.Value);
            if (bitis.HasValue)
                makbuzQuery = makbuzQuery.Where(x => x.MakbuzTarihi.Value <= bitis.Value);

            var makbuzList = makbuzQuery.Select(x => new { x.Tutar, x.EkMiAidatMi }).ToList();
            decimal makbuzToplam = makbuzList.Sum(x => x.Tutar ?? 0m);
            decimal makbuzEk = makbuzList.Where(x => x.EkMiAidatMi == "E").Sum(x => x.Tutar ?? 0m);

            var tahsilatQuery = db.Tahsilats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.TahsilatTarih != null);
            if (baslangicTarih.HasValue)
                tahsilatQuery = tahsilatQuery.Where(x => x.TahsilatTarih.Value >= baslangicTarih.Value);
            if (bitis.HasValue)
                tahsilatQuery = tahsilatQuery.Where(x => x.TahsilatTarih.Value <= bitis.Value);

            var tahsilatList = tahsilatQuery.Select(x => new { x.TahsilatTutar, x.DemirbasMi }).ToList();
            decimal tahsilatToplam = tahsilatList.Sum(x => x.TahsilatTutar ?? 0m);
            decimal tahsilatEk = tahsilatList.Where(x => x.DemirbasMi == true).Sum(x => x.TahsilatTutar ?? 0m);

            var giderQuery = db.Giders.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.GiderTarih != null);
            if (baslangicTarih.HasValue)
                giderQuery = giderQuery.Where(x => x.GiderTarih.Value >= baslangicTarih.Value);
            if (bitis.HasValue)
                giderQuery = giderQuery.Where(x => x.GiderTarih.Value <= bitis.Value);

            var giderList = giderQuery.Select(x => new { x.GiderTutar, x.GiderTuruID }).ToList();
            decimal giderToplam = giderList.Sum(x => x.GiderTutar ?? 0m);
            decimal giderEk = giderList.Where(x => x.GiderTuruID == 6).Sum(x => x.GiderTutar ?? 0m);

            decimal toplamKasa = baslangicToplam + makbuzToplam + tahsilatToplam - giderToplam;
            demirbasKasa = baslangicEk + makbuzEk + tahsilatEk - giderEk;
            aidatKasa = toplamKasa - demirbasKasa;
            return toplamKasa;
        }

        [HttpGet]
        public JsonResult TarihBazliKasaGetir(DateTime? tarih)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return Json(new { ok = false, mesaj = "Oturum süresi doldu." }, JsonRequestBehavior.AllowGet);
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            DateTime hedef = (tarih ?? DateTime.Now).Date;
            decimal aidatKasa, demirbasKasa;
            string kaynak;
            decimal toplamKasa = TarihliKasaHesapla(BinaID, hedef, out aidatKasa, out demirbasKasa, out kaynak);

            return Json(new
            {
                ok = true,
                tarih = hedef.ToString("dd.MM.yyyy"),
                toplamKasa = Math.Round(toplamKasa, 2),
                aidatKasa = Math.Round(aidatKasa, 2),
                demirbasKasa = Math.Round(demirbasKasa, 2),
                kaynak = kaynak
            }, JsonRequestBehavior.AllowGet);
        }

        public ActionResult FinansalRiskAnalizi(int? yil)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            Session["Aktif"] = "FinansalRiskAnalizi";
            Sabit();

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            int buYil = DateTime.Now.Year;
            int seciliYil = (yil.HasValue && yil.Value > 2000) ? yil.Value : buYil;

            var cachedVm = BinaCacheHelper.GetOrCompute(db, BinaID, string.Format("FinansalRisk_{0}_{1}", BinaID, seciliYil), () =>
            {
                var yillar = RaporYillariGetir(BinaID);
                if (!yillar.Contains(buYil)) yillar.Insert(0, buYil);
                if (!yillar.Contains(seciliYil)) yillar.Add(seciliYil);
                yillar = yillar.Distinct().OrderByDescending(x => x).ToList();

                string[] ayAdlari = { "", "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };

                var vm = new FinansalRiskAnalizViewModel
                {
                    SeciliYil = seciliYil,
                    Yillar = yillar
                };

            // 1. Gider Türleri ve Sabit Gider Şablonları
            var giderTurleri = db.GiderTurus.AsNoTracking()
                .ToDictionary(x => x.GiderTuruID, x => x.GiderTuruAdi ?? "Diğer");

            var tumSabitler = db.SabitGiders.AsNoTracking()
                .Where(x => x.BinaID == BinaID)
                .ToList();

            var aktifSabitler = tumSabitler.Where(x => x.Durum == "A").OrderBy(x => x.SonOdemeGunu ?? 99).ToList();

            // Sabit gider ID seti
            var sabitIdSet = new HashSet<int>(tumSabitler.Select(x => x.SabitGiderID));

            // 2. Seçili Yılın Gelirleri (MakbuzSatir + Tahsilat)
            var yilMakbuzSatirlari = (from ms in db.MakbuzSatirs.AsNoTracking()
                                      join m in db.Makbuzs.AsNoTracking() on ms.MakbuzID equals m.MakbuzID
                                      where m.BinaID == BinaID && m.Durum == "A" && ms.Durum == "A"
                                            && m.MakbuzTarihi != null && m.MakbuzTarihi.Value.Year == seciliYil
                                      select new
                                      {
                                          Ay = m.MakbuzTarihi.Value.Month,
                                          Tutar = ms.Tutar ?? 0m,
                                          Tur = ms.EkMiAidatMi
                                      }).ToList();

            var yilTahsilatlar = db.Tahsilats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A"
                            && x.TahsilatTarih != null && x.TahsilatTarih.Value.Year == seciliYil)
                .Select(x => new
                {
                    Ay = x.TahsilatTarih.Value.Month,
                    Tutar = x.TahsilatTutar ?? 0m,
                    DemirbasMi = x.DemirbasMi == true
                }).ToList();

            // 3. Seçili Yılın Giderleri
            var yilGiderler = db.Giders.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A"
                            && x.GiderTarih != null && x.GiderTarih.Value.Year == seciliYil)
                .OrderByDescending(x => x.GiderTarih)
                .ToList();

            // 4. Seçili Yılın Kasa Devirleri
            var yilKasalar = db.Kasas.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.KasaYil == seciliYil && x.AyKodu != null)
                .ToDictionary(x => x.AyKodu.Value, x => x.KasaToplam ?? 0m);

            // Aylık 1..12 serisi oluştur
            var giderTurToplam = new Dictionary<string, GiderTurDagilimItem>();
            var sabitYillikOdenen = new Dictionary<int, decimal>();
            var buAyOdenenSabitIdler = new HashSet<int>();
            int buAy = DateTime.Now.Month;

            for (int m = 1; m <= 12; m++)
            {
                decimal mAidat = yilMakbuzSatirlari.Where(x => x.Ay == m && x.Tur == "A").Sum(x => x.Tutar)
                               + yilTahsilatlar.Where(x => x.Ay == m && !x.DemirbasMi).Sum(x => x.Tutar);
                decimal mDemirbas = yilMakbuzSatirlari.Where(x => x.Ay == m && x.Tur == "E").Sum(x => x.Tutar)
                                  + yilTahsilatlar.Where(x => x.Ay == m && x.DemirbasMi).Sum(x => x.Tutar);

                vm.AylikVeriler.Add(new AylikFinansAnalizSatir
                {
                    Ay = m,
                    AyAdi = ayAdlari[m],
                    AidatGelir = mAidat,
                    DemirbasGelir = mDemirbas,
                    KasaBakiye = yilKasalar.ContainsKey(m) ? yilKasalar[m] : (decimal?)null
                });
            }

            int oncekiYil = seciliYil - 1;
            bool erkenDonemOncekiYilKullan = (seciliYil == buYil && buAy <= 4);

            // Tekrarlayan sabit gider tespiti için yıl başındaysak önceki yılı da dahil et
            var oncekiYilGiderler = erkenDonemOncekiYilKullan
                ? db.Giders.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "A"
                                && x.GiderTarih != null && x.GiderTarih.Value.Year == oncekiYil)
                    .ToList()
                : new List<Gider>();

            var tekrarHavuzGiderler = yilGiderler.Concat(oncekiYilGiderler).ToList();
            int havuzAySayisi = tekrarHavuzGiderler
                .Select(x => x.GiderTarih.Value.Year * 100 + x.GiderTarih.Value.Month)
                .Distinct()
                .Count();
            int tekrarEsikAy = (havuzAySayisi <= 3) ? 2 : 3;

            // İlk geçiş: her giderin SabitGider şablonuna bağlanıp bağlanmadığını çöz
            var giderSabitEslesme = new Dictionary<int, int?>();
            foreach (var g in tekrarHavuzGiderler)
            {
                int? eslesenSabitId = null;
                if (g.SabitGiderID.HasValue && sabitIdSet.Contains(g.SabitGiderID.Value))
                {
                    eslesenSabitId = g.SabitGiderID.Value;
                }
                else
                {
                    eslesenSabitId = BenzerSabitGiderBul(g, tumSabitler);
                }
                giderSabitEslesme[g.GiderID] = eslesenSabitId;
            }

            // İkinci geçiş: SabitGider şablonuna bağlanmamış ama farklı aylarda aynı (GiderTuruID + Tutar) ile tekrar eden giderleri tespit et
            var tekrarlayanAnahtarlar = tekrarHavuzGiderler
                .Where(g => !giderSabitEslesme[g.GiderID].HasValue && (g.GiderTutar ?? 0m) > 0m)
                .Where(g =>
                {
                    int tId = g.GiderTuruID ?? 0;
                    string tAd = giderTurleri.ContainsKey(tId) ? giderTurleri[tId] : "Diğer";
                    return !AnalizDemirbasMi(g.GiderTuruID, tAd);
                })
                .GroupBy(g => new { TurID = g.GiderTuruID ?? 0, Tutar = g.GiderTutar.Value })
                .Where(grp => grp.Select(x => x.GiderTarih.Value.Year * 100 + x.GiderTarih.Value.Month).Distinct().Count() >= tekrarEsikAy)
                .ToDictionary(
                    grp => grp.Key,
                    grp => new
                    {
                        OrnekAciklama = grp.Select(x => x.GiderAciklama).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a)) ?? "Tekrarlayan Gider",
                        Toplam = grp.Where(x => x.GiderTarih.Value.Year == seciliYil).Sum(x => x.GiderTutar ?? 0m),
                        BuAyOdendi = seciliYil == buYil && grp.Any(x => x.GiderTarih.Value.Year == seciliYil && x.GiderTarih.Value.Month == buAy)
                    });

            foreach (var g in yilGiderler)
            {
                int ay = g.GiderTarih.Value.Month;
                decimal tutar = g.GiderTutar ?? 0m;
                int turId = g.GiderTuruID ?? 0;
                string turAdi = giderTurleri.ContainsKey(turId) ? giderTurleri[turId] : "Diğer";
                bool demirbas = AnalizDemirbasMi(g.GiderTuruID, turAdi);

                int? eslesenSabitId = giderSabitEslesme[g.GiderID];
                var tekrarAnahtar = new { TurID = turId, Tutar = tutar };
                bool tekrarlayanMi = !eslesenSabitId.HasValue && !demirbas && tutar > 0m && tekrarlayanAnahtarlar.ContainsKey(tekrarAnahtar);

                var aySatir = vm.AylikVeriler[ay - 1];
                if (eslesenSabitId.HasValue)
                {
                    aySatir.SabitGider += tutar;
                    if (!sabitYillikOdenen.ContainsKey(eslesenSabitId.Value))
                        sabitYillikOdenen[eslesenSabitId.Value] = 0m;
                    sabitYillikOdenen[eslesenSabitId.Value] += tutar;

                    if (seciliYil == buYil && ay == buAy)
                        buAyOdenenSabitIdler.Add(eslesenSabitId.Value);
                }
                else if (tekrarlayanMi)
                {
                    aySatir.SabitGider += tutar;
                }
                else
                {
                    aySatir.EkstraGider += tutar;
                    vm.EkstraGiderler.Add(new EkstraGiderItem
                    {
                        GiderID = g.GiderID,
                        Tarih = g.GiderTarih,
                        Ay = ay,
                        AyAdi = ayAdlari[ay],
                        TurAdi = turAdi,
                        Aciklama = g.GiderAciklama,
                        Tutar = tutar,
                        DemirbasMi = demirbas
                    });
                }

                if (!giderTurToplam.ContainsKey(turAdi))
                {
                    giderTurToplam[turAdi] = new GiderTurDagilimItem
                    {
                        TurAdi = turAdi,
                        Tutar = 0m,
                        DemirbasMi = demirbas
                    };
                }
                giderTurToplam[turAdi].Tutar += tutar;
            }

            vm.GiderTurDagilimi = giderTurToplam.Values.OrderByDescending(x => x.Tutar).ToList();

            foreach (var s in aktifSabitler)
            {
                string turAdi = (s.GiderTuruID.HasValue && giderTurleri.ContainsKey(s.GiderTuruID.Value))
                    ? giderTurleri[s.GiderTuruID.Value]
                    : "Diğer";
                vm.SabitGiderler.Add(new SabitGiderAnalizItem
                {
                    SabitGiderID = s.SabitGiderID,
                    Aciklama = s.GiderAciklama,
                    TurAdi = turAdi,
                    Tutar = s.GiderTutar ?? 0m,
                    SonOdemeGunu = s.SonOdemeGunu,
                    BuAyOdendiMi = buAyOdenenSabitIdler.Contains(s.SabitGiderID),
                    YillikOdenenToplam = sabitYillikOdenen.ContainsKey(s.SabitGiderID) ? sabitYillikOdenen[s.SabitGiderID] : 0m,
                    OtomatikTespitMi = false
                });
            }

            foreach (var kvp in tekrarlayanAnahtarlar)
            {
                string turAdi = giderTurleri.ContainsKey(kvp.Key.TurID) ? giderTurleri[kvp.Key.TurID] : "Diğer";
                vm.SabitGiderler.Add(new SabitGiderAnalizItem
                {
                    SabitGiderID = 0,
                    Aciklama = kvp.Value.OrnekAciklama,
                    TurAdi = turAdi,
                    Tutar = kvp.Key.Tutar,
                    SonOdemeGunu = null,
                    BuAyOdendiMi = kvp.Value.BuAyOdendi,
                    YillikOdenenToplam = kvp.Value.Toplam,
                    OtomatikTespitMi = true
                });
            }

            vm.YillikAidatGelir = vm.AylikVeriler.Sum(x => x.AidatGelir);
            vm.YillikDemirbasGelir = vm.AylikVeriler.Sum(x => x.DemirbasGelir);
            vm.YillikToplamGelir = vm.YillikAidatGelir + vm.YillikDemirbasGelir;

            vm.YillikSabitGider = vm.AylikVeriler.Sum(x => x.SabitGider);
            vm.YillikEkstraGider = vm.AylikVeriler.Sum(x => x.EkstraGider);
            vm.YillikToplamGider = vm.YillikSabitGider + vm.YillikEkstraGider;

            decimal aidatKasa, demirbasKasa;
            string kasaKaynak;
            vm.GuncelKasa = TarihliKasaHesapla(BinaID, null, out aidatKasa, out demirbasKasa, out kasaKaynak);
            vm.GuncelAidatKasasi = aidatKasa;
            vm.GuncelDemirbasKasasi = demirbasKasa;

            // 5. Daireler, Borç Yaşlandırma ve En Riskli Daireler
            var bina = db.Binalars.AsNoTracking().FirstOrDefault(x => x.BinaID == BinaID);
            bool yoneticiOdeyecek = bina?.YoneticiAidatEkleme == true;

            var daireler = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID).ToList();
            vm.AktifDaireSayisi = daireler.Count;
            vm.OdemeYapacakDaireSayisi = daireler.Count(x => yoneticiOdeyecek || x.YonetimdeMi != "E");
            vm.ToplamAcikAlacak = daireler.Sum(x => x.Borc ?? 0m);

            var acikAidatlar = db.Aidats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.DaireNo != null)
                .Select(x => new { DaireNo = x.DaireNo.Value })
                .ToList();

            var daireAcikAySayisi = acikAidatlar
                .GroupBy(x => x.DaireNo)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var d in daireler)
            {
                int dNo = d.DaireNo ?? 0;
                int acikAy = daireAcikAySayisi.ContainsKey(dNo) ? daireAcikAySayisi[dNo] : 0;
                decimal borc = d.Borc ?? 0m;

                if (borc <= 0 && acikAy == 0)
                    vm.BorcsuzDaireSayisi++;
                else if (acikAy <= 1)
                    vm.BirAyBorcluSayisi++;
                else if (acikAy <= 3)
                    vm.IkiUcAyBorcluSayisi++;
                else
                    vm.DortVeUstuBorcluSayisi++;
            }

            var sonMakbuzTarihleri = db.Makbuzs.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.DaireID != null && x.MakbuzTarihi != null)
                .GroupBy(x => x.DaireID.Value)
                .Select(g => new { DaireID = g.Key, SonTarih = g.Max(m => m.MakbuzTarihi) })
                .ToDictionary(x => x.DaireID, x => x.SonTarih);

            vm.RiskliDaireler = daireler
                .Where(d => (d.Borc ?? 0m) > 0)
                .OrderByDescending(d => d.Borc ?? 0m)
                .Take(10)
                .Select(d => new RiskliDaireItem
                {
                    DaireID = d.DaireID,
                    DaireNo = d.DaireNo ?? 0,
                    AdSoyad = d.AdSoyad ?? "-",
                    Borc = d.Borc ?? 0m,
                    GecikenAySayisi = daireAcikAySayisi.ContainsKey(d.DaireNo ?? 0) ? daireAcikAySayisi[d.DaireNo ?? 0] : 0,
                    SonOdemeTarihi = sonMakbuzTarihleri.ContainsKey(d.DaireID) ? sonMakbuzTarihleri[d.DaireID] : null
                }).ToList();

            // 6. "Gelir gideri karşılayacak mı?" Sürdürülebilirlik ve Risk Skoru
            bool oncekiYilVerisiKullanildi = false;
            int sinirAy = (seciliYil == buYil) ? buAy : 12;
            var sonTanim = db.AidatTanims.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.AidatYil == seciliYil && x.AidatAy <= sinirAy && x.Tutar > 0)
                .OrderByDescending(x => x.AidatAy)
                .FirstOrDefault();

            decimal birimAidat = 0m;
            if (sonTanim != null)
            {
                birimAidat = sonTanim.Tutar;
            }
            else
            {
                var sonAidatlar = db.Aidats.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.AidatYil == seciliYil && (x.Durum == "A" || x.Durum == "P") && (x.AidatTutar ?? 0m) > 0)
                    .Select(x => x.AidatTutar.Value)
                    .ToList();
                if (sonAidatlar.Any())
                {
                    birimAidat = sonAidatlar.GroupBy(t => t).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key;
                }
                else
                {
                    // Yıl başında henüz yeni yıl aidatı açılmadıysa önceki yılın son tanım/mod tutarını kullan
                    var oncekiTanim = db.AidatTanims.AsNoTracking()
                        .Where(x => x.BinaID == BinaID && x.AidatYil == oncekiYil && x.Tutar > 0)
                        .OrderByDescending(x => x.AidatAy)
                        .FirstOrDefault();
                    if (oncekiTanim != null)
                    {
                        birimAidat = oncekiTanim.Tutar;
                        oncekiYilVerisiKullanildi = true;
                    }
                    else
                    {
                        var oncekiAidatlar = db.Aidats.AsNoTracking()
                            .Where(x => x.BinaID == BinaID && x.AidatYil == oncekiYil && (x.Durum == "A" || x.Durum == "P") && (x.AidatTutar ?? 0m) > 0)
                            .Select(x => x.AidatTutar.Value)
                            .ToList();
                        if (oncekiAidatlar.Any())
                        {
                            birimAidat = oncekiAidatlar.GroupBy(t => t).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key;
                            oncekiYilVerisiKullanildi = true;
                        }
                    }
                }
            }

            vm.BirimAylikAidat = birimAidat;
            vm.BeklenenAylikAidatGeliri = vm.OdemeYapacakDaireSayisi * birimAidat;

            // Tahsilat oranı: seçili yılda en az 3 farklı ay yoksa önceki yılın tahsilat disiplinini de harmanla
            var yilAidatlar = db.Aidats.AsNoTracking()
                .Where(x => x.BinaID == BinaID && x.AidatYil == seciliYil && (x.Durum == "A" || x.Durum == "P"))
                .Select(x => new { x.AidatAy, x.Durum, Tutar = x.AidatTutar ?? 0m })
                .ToList();

            int seciliYilAidatAySayisi = yilAidatlar.Select(x => x.AidatAy).Distinct().Count();
            decimal toplamTahakkuk = yilAidatlar.Sum(x => x.Tutar);
            decimal odenenTahakkuk = yilAidatlar.Where(x => x.Durum == "P").Sum(x => x.Tutar);

            if (seciliYilAidatAySayisi < 3)
            {
                var oncekiYilAidatlar = db.Aidats.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.AidatYil == oncekiYil && (x.Durum == "A" || x.Durum == "P"))
                    .Select(x => new { x.Durum, Tutar = x.AidatTutar ?? 0m })
                    .ToList();
                if (oncekiYilAidatlar.Any())
                {
                    toplamTahakkuk += oncekiYilAidatlar.Sum(x => x.Tutar);
                    odenenTahakkuk += oncekiYilAidatlar.Where(x => x.Durum == "P").Sum(x => x.Tutar);
                    oncekiYilVerisiKullanildi = true;
                }
            }

            if (toplamTahakkuk > 0)
                vm.TahsilatOraniYuzde = Math.Round((odenenTahakkuk / toplamTahakkuk) * 100m, 1);
            else
                vm.TahsilatOraniYuzde = 100m;

            vm.TahminiGerceklesenAylikGelir = Math.Round(vm.BeklenenAylikAidatGeliri * (vm.TahsilatOraniYuzde / 100m), 2);
            vm.AylikSabitGiderToplami = vm.SabitGiderler.Sum(x => x.Tutar);

            // Aylık ortalama ekstra gider: yıl başındaysak son 12 ay (önceki yılın kalan ayları + bu yıl) üzerinden hesapla
            int gecenAySayisi = (seciliYil == buYil) ? Math.Max(1, buAy) : 12;
            if (erkenDonemOncekiYilKullan && oncekiYilGiderler.Any())
            {
                DateTime onikiAySinir = new DateTime(buYil, buAy, 1).AddMonths(-11);
                var son12AyEkstra = oncekiYilGiderler.Concat(yilGiderler)
                    .Where(g => g.GiderTarih.Value >= onikiAySinir)
                    .Where(g =>
                    {
                        int turId = g.GiderTuruID ?? 0;
                        string turAdi = giderTurleri.ContainsKey(turId) ? giderTurleri[turId] : "Diğer";
                        decimal tutar = g.GiderTutar ?? 0m;
                        bool demirbas = AnalizDemirbasMi(g.GiderTuruID, turAdi);
                        bool sabit = giderSabitEslesme.ContainsKey(g.GiderID) && giderSabitEslesme[g.GiderID].HasValue;
                        bool tekrar = !sabit && !demirbas && tutar > 0m && tekrarlayanAnahtarlar.ContainsKey(new { TurID = turId, Tutar = tutar });
                        return !sabit && !tekrar;
                    })
                    .ToList();

                int aktifAySayisi = oncekiYilGiderler.Concat(yilGiderler)
                    .Where(g => g.GiderTarih.Value >= onikiAySinir)
                    .Select(g => g.GiderTarih.Value.Year * 100 + g.GiderTarih.Value.Month)
                    .Distinct()
                    .Count();

                vm.AylikOrtEkstraGider = Math.Round(son12AyEkstra.Sum(g => g.GiderTutar ?? 0m) / Math.Max(1, aktifAySayisi), 2);
                oncekiYilVerisiKullanildi = true;
            }
            else
            {
                vm.AylikOrtEkstraGider = Math.Round(vm.YillikEkstraGider / gecenAySayisi, 2);
            }

            vm.ProjeksiyonKaynakNotu = oncekiYilVerisiKullanildi
                ? $"{seciliYil} verisi henüz az olduğu için {oncekiYil} geçmişiyle (son 12 ay) desteklendi"
                : $"{seciliYil} gerçekleşen verileri baz alındı";

            vm.SabitGiderKarsilamaYuzde = vm.AylikSabitGiderToplami > 0
                ? Math.Round((vm.TahminiGerceklesenAylikGelir / vm.AylikSabitGiderToplami) * 100m, 1)
                : (vm.TahminiGerceklesenAylikGelir > 0 ? 100m : 0m);

            vm.TumGiderKarsilamaYuzde = vm.AylikTahminiToplamGider > 0
                ? Math.Round((vm.TahminiGerceklesenAylikGelir / vm.AylikTahminiToplamGider) * 100m, 1)
                : (vm.TahminiGerceklesenAylikGelir > 0 ? 100m : 0m);

            vm.KasaSabitGiderAy = (vm.GuncelKasa > 0 && vm.AylikSabitGiderToplami > 0)
                ? Math.Round(vm.GuncelKasa / vm.AylikSabitGiderToplami, 1)
                : 0m;

            vm.KasaAcikDayanimAy = (vm.GuncelKasa > 0 && vm.AylikNetOngoru < 0)
                ? Math.Round(vm.GuncelKasa / Math.Abs(vm.AylikNetOngoru), 1)
                : 0m;

            // Sağlık Skoru (0-100)
            decimal tahsilatPuan = Math.Min(100m, vm.TahsilatOraniYuzde) * 0.40m;
            decimal karsilamaOran = vm.AylikTahminiToplamGider > 0
                ? Math.Min(120m, (vm.TahminiGerceklesenAylikGelir / vm.AylikTahminiToplamGider) * 100m)
                : 100m;
            decimal karsilamaPuan = Math.Min(100m, karsilamaOran) * 0.35m;
            decimal kasaPuan = Math.Min(100m, (vm.KasaSabitGiderAy / 3m) * 100m) * 0.25m;

            vm.SaglikSkoru = (int)Math.Round(tahsilatPuan + karsilamaPuan + kasaPuan);
            if (vm.SaglikSkoru >= 75)
            {
                vm.RiskSeviyesi = "Düşük Risk (Sağlıklı)";
                vm.RiskRenk = "success";
                vm.RiskOzetMesaji = "Mevcut aidat tahsilatı ve kasa dengesi aylık giderleri rahatlıkla karşılıyor.";
            }
            else if (vm.SaglikSkoru >= 50)
            {
                vm.RiskSeviyesi = "Orta Risk (Dikkat)";
                vm.RiskRenk = "warning";
                vm.RiskOzetMesaji = "Gelir-gider dengesi hassas. Geciken aidat tahsilatları hızlandırılmalı veya ekstra harcamalar kontrol edilmeli.";
            }
            else
            {
                vm.RiskSeviyesi = "Yüksek Risk (Kritik)";
                vm.RiskRenk = "danger";
                vm.RiskOzetMesaji = "Mevcut gerçekleşen gelir aylık gider yükünü karşılamakta zorlanıyor. Kasa erimesi veya aidat yetersizliği riski var.";
            }

                return vm;
            });

            return View(cachedVm);
        }
    }
}
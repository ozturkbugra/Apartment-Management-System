using ApartmanAidatTakip.Helpers;
using ApartmanAidatTakip.Models;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace ApartmanAidatTakip.Controllers
{
    public class TopluMakbuzController : Controller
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
                Session["DonemSorgu"] = "0";
            }
            else
            {
                ViewBag.DonemSorgu = true;
                Session["DonemSorgu"] = "1";
            }
        }


        public void MakbuzNoDuzenle()
        {
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            DonemTarihHelper.MakbuzNoDuzenle(db, BinaID);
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

        public ActionResult Index(int? daireno)
        {
            Sabit();
            DonemEklendiMi();

            Session["Aktif"] = "TopluMakbuz";

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);
            var aralik = DonemTarihHelper.AktifIslemAraligi(db, BinaID);
            ViewBag.TarihAralik = aralik;
            ViewBag.BorcluDaireler = db.Dairelers.AsNoTracking().Where(x => x.BinaID == BinaID).OrderBy(x => x.DaireNo).ToList();

            if (daireno != null)
            {
                ViewBag.DaireNo = daireno;

                var dairevarmi = db.Dairelers.Where(x => x.DaireNo == daireno && x.BinaID == BinaID).FirstOrDefault();

                if(dairevarmi == null)
                {
                    TempData["Hata"] = "Geçersiz Daire Numarası";
                    return RedirectToAction("Index", "TopluMakbuz");
                }

                ViewBag.EkBorclar = db.Eks.Where(x => x.DaireNo == daireno && x.BinaID == BinaID && x.Durum == "A").ToList();
                ViewBag.AidatBorclar = db.Aidats.Where(x => x.DaireNo == daireno && x.BinaID == BinaID && x.Durum == "A").ToList();
                ViewBag.Borc = db.Dairelers.Where(x => x.DaireNo == daireno && x.BinaID == BinaID).Select(x => x.Borc).FirstOrDefault();
                var dairebilgi = db.Dairelers.Where(x => x.DaireNo == daireno && x.BinaID == BinaID).FirstOrDefault();
                ViewBag.b = dairebilgi;
                ViewBag.Makbuzlar = db.Makbuzs.Where(x => x.DaireID == dairebilgi.DaireID && x.BinaID == BinaID && x.Durum == "A").OrderByDescending(x => x.MakbuzNo).ToList();
            }
            else
            {
                ViewBag.AktifMakbuzlar = db.MakbuzViews.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "A" && x.MakbuzTarihi >= aralik.MinTarih && x.MakbuzTarihi <= aralik.MaxTarih)
                    .OrderByDescending(x => x.MakbuzNo)
                    .ToList();
                ViewBag.SilinenMakbuzlar = db.MakbuzViews.AsNoTracking()
                    .Where(x => x.BinaID == BinaID && x.Durum == "P")
                    .OrderByDescending(x => x.MakbuzID)
                    .ToList();
            }

            return View();
        }
        [HttpPost]
        public ActionResult Olustur(int[] SecilenAidatlar, int[] SecilenEkler, int daireID, string odenecekTutar = null, DateTime? MakbuzTarihi = null)
        {
            // ... (Giriş kontrolleri aynı kalsın) ...
            if (Request.Cookies["KullaniciBilgileri"] == null) return RedirectToAction("Login", "AnaSayfa");
            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            if ((SecilenAidatlar == null || !SecilenAidatlar.Any()) && (SecilenEkler == null || !SecilenEkler.Any()))
            {
                TempData["Mesaj"] = "Lütfen en az bir borç seçiniz.";
                return RedirectToAction("Index");
            }

            var dairesorgu = db.Dairelers.FirstOrDefault(x => x.DaireID == daireID);
            if (dairesorgu == null) return RedirectToAction("Index");

            if (!DonemTarihHelper.TarihDogrula(db, BinaID, MakbuzTarihi, out DateTime gecerliTarih, out string tarihHata))
            {
                TempData["Hata"] = tarihHata;
                return RedirectToAction("Index", new { daireno = dairesorgu.DaireNo });
            }

            using (var tran = db.Database.BeginTransaction())
            {
                try
                {
                    // --- GÜVENLİK KONTROLÜ (ÇİFT TIKLAMA ENGELİ) ---
                    // Seçilen aidatlar veritabanında HALA "A" (Aktif/Ödenmemiş) durumunda mı?
                    // Eğer ilk tıklama işlemi yaptıysa bunlar "P" olmuştur, o yüzden listeyi filtreli çekiyoruz.

                    List<Aidat> aidatListesi = new List<Aidat>();
                    List<Ek> ekListesi = new List<Ek>();

                    if (SecilenAidatlar != null && SecilenAidatlar.Any())
                    {
                        // BURASI ÖNEMLİ: && x.Durum == "A" ekledik.
                        aidatListesi = db.Aidats.Where(x => SecilenAidatlar.Contains(x.AidatID) && x.Durum == "A").ToList();

                        // Eğer seçilen sayı ile veritabanından gelen "ödenmemiş" sayı tutmuyorsa, biri ödenmiş demektir.
                        if (aidatListesi.Count != SecilenAidatlar.Length)
                        {
                            tran.Rollback();
                            TempData["Hata"] = "Seçilen aidatların bazıları zaten ödenmiş veya işlemde. Lütfen sayfayı yenileyiniz.";
                            return RedirectToAction("Index", "TopluMakbuz", new { DaireNo = dairesorgu.DaireNo });
                        }
                    }

                    if (SecilenEkler != null && SecilenEkler.Any())
                    {
                        // BURASI ÖNEMLİ: && x.Durum == "A" ekledik.
                        ekListesi = db.Eks.Where(x => SecilenEkler.Contains(x.EkID) && x.Durum == "A").ToList();

                        if (ekListesi.Count != SecilenEkler.Length)
                        {
                            tran.Rollback();
                            TempData["Hata"] = "Seçilen ek ödemelerin bazıları zaten ödenmiş. Lütfen sayfayı yenileyiniz.";
                            return RedirectToAction("Index", "TopluMakbuz", new { DaireNo = dairesorgu.DaireNo });
                        }
                    }

                    // Eğer iki liste de boşsa (yani bir şekilde hepsi ödenmişse) işlemi durdur.
                    if (!aidatListesi.Any() && !ekListesi.Any())
                    {
                        tran.Rollback();
                        return RedirectToAction("Index", "TopluMakbuz", new { DaireNo = dairesorgu.DaireNo });
                    }

                    // --- 1. TUTARLARI HESAPLA ---
                    decimal toplamAidatTutar = aidatListesi.Sum(x => (decimal?)x.AidatTutar) ?? 0;
                    decimal toplamEkTutar = ekListesi.Sum(x => (decimal?)x.EkTutar) ?? 0;
                    decimal genelToplam = toplamAidatTutar + toplamEkTutar;

                    // --- KISMİ ÖDEME MODU TESPİTİ ---
                    // odenecekTutar girildiyse ve seçilen toplamdan AZ ise kısmi moddayız.
                    // Boş / 0 / >= genelToplam → tam tahsilat (mevcut davranış).
                    decimal odenen;
                    bool kismiMod = TutarParse(odenecekTutar, out odenen) && odenen > 0 && odenen < genelToplam;

                    // --- 2. MAKBUZ NO BELİRLEME ---
                    var sonmakbuz = db.Makbuzs.OrderByDescending(x => x.MakbuzID).FirstOrDefault(x => x.BinaID == BinaID && x.Durum == "A");
                    int yenino = (sonmakbuz != null) ? (sonmakbuz.MakbuzNo ?? 0) + 1 : 1;

                    List<MakbuzSatir> eklenecekSatirlar = new List<MakbuzSatir>();
                    decimal makbuzTutari;

                    if (!kismiMod)
                    {
                        // ===================== TAM TAHSİLAT (mevcut davranış) =====================
                        makbuzTutari = genelToplam;
                        dairesorgu.Borc -= genelToplam;

                        Makbuz yeni = new Makbuz
                        {
                            MakbuzNo = yenino,
                            BinaID = BinaID,
                            DaireID = daireID,
                            MabuzTutar = makbuzTutari,
                            MakbuzTarihi = gecerliTarih,
                            IslemTarihi = DateTime.Now,
                            Durum = "A",
                            OnayliMi = false
                        };
                        db.Makbuzs.Add(yeni);
                        db.SaveChanges();

                        foreach (var a in aidatListesi)
                        {
                            a.Durum = "P";
                            eklenecekSatirlar.Add(new MakbuzSatir
                            {
                                MakbuzID = yeni.MakbuzID,
                                AyAdi = a.AidatAy,
                                YilAdi = a.AidatYil,
                                Tutar = a.AidatTutar,
                                DaireID = daireID,
                                BinaID = BinaID,
                                Durum = "A",
                                EkMiAidatMi = "A"
                            });
                        }

                        foreach (var e in ekListesi)
                        {
                            e.Durum = "P";
                            eklenecekSatirlar.Add(new MakbuzSatir
                            {
                                MakbuzID = yeni.MakbuzID,
                                AyAdi = e.EkAy,
                                YilAdi = e.EkYil,
                                Tutar = e.EkTutar,
                                DaireID = daireID,
                                BinaID = BinaID,
                                Durum = "A",
                                EkMiAidatMi = "E"
                            });
                        }

                        if (eklenecekSatirlar.Any())
                        {
                            db.MakbuzSatirs.AddRange(eklenecekSatirlar);
                            db.SaveChanges();
                        }

                        tran.Commit();
                        MakbuzNoDuzenle();
                        TempData["Basarili"] = "Makbuz başarıyla oluşturuldu.";
                    }
                    else
                    {
                        // ===================== KISMİ TAHSİLAT =====================
                        // Seçilen tüm borç kalemlerini EN ESKİ dönemden en yeniye sıralarız.
                        // Ödenen tutar eski dönemleri tam kapatır; en son ulaşılan dönem tam
                        // kapanmazsa o döneme "Ay - Kısmi Ödeme" satırı yazılır, ilgili aidat/ek
                        // Durum="A" kalır ama tutarı ödenen kadar düşürülür (kalan borç açık kalır).
                        var kalemler = new List<OdemeKalemi>();
                        foreach (var a in aidatListesi)
                            kalemler.Add(new OdemeKalemi { Tip = "A", Aidat = a, Yil = a.AidatYil ?? 0, AyAdi = a.AidatAy, AyKodu = AyKoduBul(a.AidatAy), Tutar = a.AidatTutar ?? 0 });
                        foreach (var e in ekListesi)
                            kalemler.Add(new OdemeKalemi { Tip = "E", Ek = e, Yil = e.EkYil ?? 0, AyAdi = e.EkAy, AyKodu = AyKoduBul(e.EkAy), Tutar = e.EkTutar ?? 0 });

                        var sirali = kalemler.OrderBy(k => k.Yil).ThenBy(k => k.AyKodu).ToList();

                        makbuzTutari = odenen; // gerçekte tahsil edilen
                        dairesorgu.Borc -= odenen;

                        Makbuz yeni = new Makbuz
                        {
                            MakbuzNo = yenino,
                            BinaID = BinaID,
                            DaireID = daireID,
                            MabuzTutar = makbuzTutari,
                            MakbuzTarihi = gecerliTarih,
                            IslemTarihi = DateTime.Now,
                            Durum = "A",
                            OnayliMi = false
                        };
                        db.Makbuzs.Add(yeni);
                        db.SaveChanges();

                        decimal kalan = odenen;
                        foreach (var k in sirali)
                        {
                            if (kalan <= 0) break; // ödenen tutar bittiyse kalan dönemlere dokunma

                            if (kalan >= k.Tutar)
                            {
                                // Dönem tamamen ödendi
                                if (k.Tip == "A") k.Aidat.Durum = "P"; else k.Ek.Durum = "P";
                                eklenecekSatirlar.Add(new MakbuzSatir
                                {
                                    MakbuzID = yeni.MakbuzID,
                                    AyAdi = k.AyAdi,
                                    YilAdi = k.Yil,
                                    Tutar = k.Tutar,
                                    DaireID = daireID,
                                    BinaID = BinaID,
                                    Durum = "A",
                                    EkMiAidatMi = k.Tip
                                });
                                kalan -= k.Tutar;
                            }
                            else
                            {
                                // Kısmi ödeme: bu dönem açık kalır, tutarı düşürülür; makbuza "Kısmi Ödeme" yazılır
                                decimal kismiTutar = kalan;
                                if (k.Tip == "A") k.Aidat.AidatTutar = k.Tutar - kismiTutar;
                                else k.Ek.EkTutar = k.Tutar - kismiTutar;

                                eklenecekSatirlar.Add(new MakbuzSatir
                                {
                                    MakbuzID = yeni.MakbuzID,
                                    AyAdi = k.AyAdi + " - Kısmi Ödeme",
                                    YilAdi = k.Yil,
                                    Tutar = kismiTutar,
                                    DaireID = daireID,
                                    BinaID = BinaID,
                                    Durum = "A",
                                    EkMiAidatMi = k.Tip
                                });
                                kalan = 0;
                            }
                        }

                        if (eklenecekSatirlar.Any())
                        {
                            db.MakbuzSatirs.AddRange(eklenecekSatirlar);
                            db.SaveChanges();
                        }

                        tran.Commit();
                        MakbuzNoDuzenle();
                        TempData["Basarili"] = "Kısmi tahsilat makbuzu oluşturuldu. (" + odenen.ToString("N2", new System.Globalization.CultureInfo("tr-TR")) + " TL)";
                    }
                }
                catch (Exception ex)
                {
                    tran.Rollback();
                    TempData["Hata"] = "Hata oluştu: " + ex.Message;
                }
            }

            return RedirectToAction("Index", "TopluMakbuz", new { DaireNo = dairesorgu.DaireNo });
        }

        public ActionResult MakbuzSil(int id)
        {
            if (Request.Cookies["KullaniciBilgileri"] == null)
            {
                return RedirectToAction("Login", "AnaSayfa");
            }

            HttpCookie userCookie = Request.Cookies["KullaniciBilgileri"];
            int BinaID = Convert.ToInt32(userCookie.Values["BinaID"]);

            // Güvenlik ve Ayar kontrolü için Binalar tablosundaki kaydı da çekiyoruz
            var binaAyar = db.Binalars.FirstOrDefault(x => x.BinaID == BinaID);
            var makbuz = db.Makbuzs.Where(x => x.MakbuzID == id && x.BinaID == BinaID).FirstOrDefault();

            if (makbuz == null)
            {
                TempData["Hata"] = "Makbuz bulunamadı.";
                return RedirectToAction("Index", "TopluMakbuz");
            }

            // YENİ EKLENEN KONTROL ALANI:
            // Makbuz onaylıysa VE (Bina ayarı null veya false ise) silmeye izin verme!
            // Eğer MakbuzOnayKaldir == true ise bu if bloğuna hiç girmeyecek ve silmeye izin verecek.
            if (makbuz.OnayliMi == true && (binaAyar?.MakbuzOnayKaldir != true))
            {
                TempData["Hata"] = "Bu Makbuz Onaylandığı için işlem yapılamaz";
                return RedirectToAction("Index", "TopluMakbuz");
            }

            // --- BUNDAN SONRASI MEVCUT YAPINIZIN BİREBİR AYNISIDIR (HİÇBİR ŞEY BOZULMADI) ---

            var aralik = DonemTarihHelper.AktifIslemAraligi(db, BinaID);

            if (!makbuz.MakbuzTarihi.HasValue || makbuz.MakbuzTarihi.Value < aralik.MinTarih || makbuz.MakbuzTarihi.Value > aralik.MaxTarih)
            {
                TempData["Hata"] = "Aktif dönem dışındaki verileri silemezsiniz";
                return RedirectToAction("Index", "TopluMakbuz");
            }

            try
            {
                if (!aralik.DonemVar)
                {
                    TempData["Hata"] = "Henüz dönem eklenmediği için bu işlemi yapamazsınız";
                    return RedirectToAction("Index", "TopluMakbuz");
                }

                if (makbuz.MabuzTutar != 0)
                {
                    var makbuzsatir = db.MakbuzSatirs.Where(x => x.MakbuzID == id && x.BinaID == BinaID && x.Durum == "A").ToList();
                    int DaireID = Convert.ToInt32(makbuz.DaireID);
                    var daire = db.Dairelers.Where(x => x.DaireID == DaireID && x.BinaID == BinaID).FirstOrDefault();

                    //daire.Borc += makbuz.MabuzTutar;
                    db.SaveChanges();

                    foreach (var item in makbuzsatir)
                    {
                        item.Durum = "P";
                        db.SaveChanges();

                        string ayadi = item.AyAdi;
                        int? yiladi = item.YilAdi;
                        int? daireid = item.DaireID;

                        var dairesec = db.Dairelers.Where(x => x.DaireID == daireid).FirstOrDefault();
                        int? daireno = dairesec.DaireNo;
                        string ekmiaidatmi = item.EkMiAidatMi;

                        // KISMİ ÖDEME satırı mı? ("<Ay> - Kısmi Ödeme") — asıl kayıt hâlâ "A" olup tutarı
                        // düşürülmüştü; iptalde geri eklenir. Normal satırlarda ise "P" olan kayıt "A" yapılır.
                        bool kismiMi = !string.IsNullOrEmpty(ayadi) && ayadi.EndsWith(" - Kısmi Ödeme");
                        string ayAsil = kismiMi ? ayadi.Replace(" - Kısmi Ödeme", "") : ayadi;

                        if (ekmiaidatmi == "A")
                        {
                            if (kismiMi)
                            {
                                // Asıl aidat kaydı (tutarı düşürülmüş, hâlâ "A"); kısmi tutarı geri ekle
                                var aidatsec = db.Aidats.Where(x => x.DaireNo == daireno && x.AidatAy == ayAsil && x.AidatYil == yiladi && x.BinaID == BinaID && x.Durum == "A").FirstOrDefault()
                                             ?? db.Aidats.Where(x => x.DaireNo == daireno && x.AidatAy == ayAsil && x.AidatYil == yiladi && x.BinaID == BinaID && x.Durum == "P").FirstOrDefault();
                                if (aidatsec != null)
                                {
                                    aidatsec.AidatTutar = (aidatsec.AidatTutar ?? 0) + (item.Tutar ?? 0);
                                    aidatsec.Durum = "A";
                                }
                            }
                            else
                            {
                                var aidatsec = db.Aidats.Where(x => x.DaireNo == daireno && x.AidatAy == ayadi && x.AidatYil == yiladi && x.BinaID == BinaID && x.Durum == "P").FirstOrDefault();
                                if (aidatsec != null) aidatsec.Durum = "A";
                            }
                        }
                        if (ekmiaidatmi == "E")
                        {
                            if (kismiMi)
                            {
                                var eksec = db.Eks.Where(x => x.DaireNo == daireno && x.EkAy == ayAsil && x.EkYil == yiladi && x.BinaID == BinaID && x.Durum == "A").FirstOrDefault()
                                          ?? db.Eks.Where(x => x.DaireNo == daireno && x.EkAy == ayAsil && x.EkYil == yiladi && x.BinaID == BinaID && x.Durum == "P").FirstOrDefault();
                                if (eksec != null)
                                {
                                    eksec.EkTutar = (eksec.EkTutar ?? 0) + (item.Tutar ?? 0);
                                    eksec.Durum = "A";
                                }
                            }
                            else
                            {
                                var eksec = db.Eks.Where(x => x.DaireNo == daireno && x.EkAy == ayadi && x.EkYil == yiladi && x.BinaID == BinaID && x.Durum == "P").FirstOrDefault();
                                if (eksec != null) eksec.Durum = "A";
                            }
                        }

                        db.SaveChanges();
                    }

                    makbuz.Durum = "P";
                    db.SaveChanges();
                    MakbuzNoDuzenle();

                    int DaireID2 = Convert.ToInt32(makbuz.DaireID);
                    borcduzenle(DaireID2);
                }
                else
                {
                    makbuz.Durum = "P";
                    db.SaveChanges();
                }

                TempData["Basarili"] = "Makbuz Başarıyla Silindi";
            }
            catch (Exception)
            {
                TempData["Hata"] = "Bir Hata Oluştu";
            }

            return RedirectToAction("Index", "TopluMakbuz");
        }

        // Ay adını (olası "Mayıs - 2" / "Mayıs-2" / "Mayıs - Kısmi Ödeme" eklerine rağmen) ay koduna çevirir.
        // Eşleşme yoksa 0 döner (sıralamada en başa gelir). Kısmi ödemede eski->yeni sıralama için kullanılır.
        private int AyKoduBul(string ay)
        {
            if (string.IsNullOrEmpty(ay)) return 0;
            string[] aylar = { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
            for (int i = 0; i < aylar.Length; i++)
            {
                if (ay.StartsWith(aylar[i])) return i + 1;
            }
            return 0;
        }

        // "700" / "1.500" / "1.250,50" gibi girişleri decimal'e çevirir (binlik nokta ayracı temizlenir).
        private bool TutarParse(string s, out decimal deger)
        {
            deger = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Replace(".", "").Replace(" ", "").Trim();
            return decimal.TryParse(s.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out deger);
        }

        // Kısmi ödeme sıralaması için geçici borç kalemi (aidat/ek birleşik, salt-okunur yardımcı).
        private class OdemeKalemi
        {
            public string Tip;       // "A" = Aidat, "E" = Ek
            public Aidat Aidat;
            public Ek Ek;
            public int Yil;
            public string AyAdi;
            public int AyKodu;
            public decimal Tutar;
        }

    }
}
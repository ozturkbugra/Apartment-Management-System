using System.Web.Mvc;

namespace ApartmanAidatTakip.Controllers
{
    public class HataController : Controller
    {
        public ActionResult Index(int? kod)
        {
            int statusCode = kod ?? 500;
            Response.StatusCode = statusCode;
            Response.TrySkipIisCustomErrors = true;

            ViewBag.StatusCode = statusCode;
            if (statusCode == 404)
            {
                ViewBag.Baslik = "Sayfa Bulunamadı";
                ViewBag.Aciklama = "Aradığınız sayfa kaldırılmış, adı değiştirilmiş veya geçici olarak erişilemiyor olabilir.";
            }
            else if (statusCode == 403)
            {
                ViewBag.Baslik = "Erişim Reddedildi";
                ViewBag.Aciklama = "Bu sayfayı görüntülemek için gerekli yetkiye sahip değilsiniz.";
            }
            else
            {
                ViewBag.Baslik = "Beklenmeyen Bir Hata Oluştu";
                ViewBag.Aciklama = "İsteğiniz işlenirken sunucu tarafında bir sorun oluştu. Lütfen tekrar deneyiniz.";
            }

            return View();
        }

        public ActionResult SayfaBulunamadi()
        {
            return RedirectToAction("Index", new { kod = 404 });
        }

        public ActionResult SunucuHatasi()
        {
            return RedirectToAction("Index", new { kod = 500 });
        }

        public ActionResult BaglantiYok()
        {
            return View();
        }
    }
}

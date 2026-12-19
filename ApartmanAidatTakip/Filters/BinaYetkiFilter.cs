using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using ApartmanAidatTakip.Helpers;
using ApartmanAidatTakip.Models;

namespace ApartmanAidatTakip.Filters
{
    /// <summary>
    /// Yönetici paneli isteklerinde KullaniciBilgileri çerezinin imzasını ve
    /// kullanıcının aktif BinaID üzerindeki yetkisini doğrular; ayrıca Layout için
    /// yetkili binalar listesini ViewBag.YetkiliBinalar'a yükler.
    /// </summary>
    public class BinaYetkiFilter : ActionFilterAttribute
    {
        private static readonly HashSet<string> MuafControllerlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Admin", "Daire", "MobilApi", "Home", "Hata"
        };

        private static readonly HashSet<string> MuafAnaSayfaActionlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Login", "LoginDogrula", "SifremiUnuttum", "SifreYenile", "Logout", "BinaSec"
        };

        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            string controller = filterContext.ActionDescriptor.ControllerDescriptor.ControllerName;
            string action = filterContext.ActionDescriptor.ActionName;

            if (MuafControllerlar.Contains(controller))
            {
                base.OnActionExecuting(filterContext);
                return;
            }

            if (string.Equals(controller, "AnaSayfa", StringComparison.OrdinalIgnoreCase) &&
                MuafAnaSayfaActionlar.Contains(action))
            {
                base.OnActionExecuting(filterContext);
                return;
            }

            HttpCookie userCookie = filterContext.HttpContext.Request.Cookies["KullaniciBilgileri"];
            if (userCookie == null)
            {
                base.OnActionExecuting(filterContext);
                return;
            }

            int kullaniciId, binaId;
            if (!CookieSecurityHelper.ImzaDogrula(userCookie) ||
                !int.TryParse(userCookie.Values["KullaniciID"], out kullaniciId) ||
                !int.TryParse(userCookie.Values["BinaID"], out binaId))
            {
                CereziTemizleVeYonlendir(filterContext);
                return;
            }

            string cacheKey = "BinaYetki_" + kullaniciId;
            var cached = HttpRuntime.Cache[cacheKey] as YetkiCacheItem;

            if (cached == null)
            {
                using (var db = new AptVTEntities())
                {
                    db.Configuration.LazyLoadingEnabled = false;
                    db.Configuration.ProxyCreationEnabled = false;

                    DateTime simdi = DateTime.Now.Date;
                    bool kullaniciAktif = db.Kullanicilars.AsNoTracking()
                        .Any(k => k.KullaniciID == kullaniciId && k.Durum == "A");

                    var yetkiliBinalar = kullaniciAktif
                        ? (from kb in db.KullaniciBinalars.AsNoTracking()
                           join b in db.Binalars.AsNoTracking() on kb.BinaID equals b.BinaID
                           where kb.KullaniciID == kullaniciId
                                 && kb.Durum == "A"
                                 && b.Durum == "A"
                                 && b.SozlesmeBitisTarihi >= simdi
                           orderby b.BinaAdi
                           select b).ToList()
                        : new List<Binalar>();

                    cached = new YetkiCacheItem
                    {
                        KullaniciAktif = kullaniciAktif,
                        YetkiliBinalar = yetkiliBinalar
                    };

                    HttpRuntime.Cache.Insert(cacheKey, cached, null,
                        DateTime.Now.AddSeconds(60), System.Web.Caching.Cache.NoSlidingExpiration);
                }
            }

            if (!cached.KullaniciAktif || !cached.YetkiliBinalar.Any(b => b.BinaID == binaId))
            {
                HttpRuntime.Cache.Remove(cacheKey);
                CereziTemizleVeYonlendir(filterContext);
                return;
            }

            filterContext.Controller.ViewBag.YetkiliBinalar = cached.YetkiliBinalar;
            filterContext.Controller.ViewBag.AktifBinaID = binaId;

            base.OnActionExecuting(filterContext);
        }

        private class YetkiCacheItem
        {
            public bool KullaniciAktif { get; set; }
            public List<Binalar> YetkiliBinalar { get; set; }
        }

        private static void CereziTemizleVeYonlendir(ActionExecutingContext filterContext)
        {
            HttpCookie expired = new HttpCookie("KullaniciBilgileri")
            {
                Expires = DateTime.Now.AddDays(-1)
            };
            filterContext.HttpContext.Response.Cookies.Add(expired);

            if (filterContext.HttpContext.Request.IsAjaxRequest())
            {
                filterContext.Result = new JsonResult
                {
                    Data = new { success = false, message = "Oturumunuz geçersiz veya yetkiniz yok. Lütfen tekrar giriş yapın." },
                    JsonRequestBehavior = JsonRequestBehavior.AllowGet
                };
            }
            else
            {
                filterContext.Result = new RedirectResult("/AnaSayfa/Login");
            }
        }
    }
}

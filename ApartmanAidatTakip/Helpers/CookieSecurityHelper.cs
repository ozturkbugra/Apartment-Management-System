using System;
using System.Text;
using System.Web;
using System.Web.Security;

namespace ApartmanAidatTakip.Helpers
{
    /// <summary>
    /// KullaniciBilgileri çerezinin tarayıcı tarafında değiştirilmesini (BinaID / KullaniciID manipülasyonu)
    /// engellemek için MachineKey tabanlı imzalama/doğrulama sağlar.
    /// </summary>
    public static class CookieSecurityHelper
    {
        private const string Purpose = "ApartmanAidatTakip.KullaniciBilgileri.v1";

        public static string ImzaOlustur(string kullaniciId, string binaId, string kullaniciAdi, string parolaHash)
        {
            string payload = string.Join("|",
                kullaniciId ?? "",
                binaId ?? "",
                kullaniciAdi ?? "",
                parolaHash ?? "");

            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            byte[] protectedBytes = MachineKey.Protect(bytes, Purpose);
            return Convert.ToBase64String(protectedBytes);
        }

        public static bool ImzaDogrula(HttpCookie cookie)
        {
            if (cookie == null) return false;

            string sig = cookie.Values["Sig"];
            if (string.IsNullOrWhiteSpace(sig)) return false;

            try
            {
                byte[] protectedBytes = Convert.FromBase64String(sig);
                byte[] unprotectedBytes = MachineKey.Unprotect(protectedBytes, Purpose);
                if (unprotectedBytes == null) return false;

                string expectedPayload = string.Join("|",
                    cookie.Values["KullaniciID"] ?? "",
                    cookie.Values["BinaID"] ?? "",
                    HttpUtility.UrlDecode(cookie.Values["KullaniciAdi"]) ?? "",
                    HttpUtility.UrlDecode(cookie.Values["Parola"]) ?? "");

                string actualPayload = Encoding.UTF8.GetString(unprotectedBytes);
                return string.Equals(actualPayload, expectedPayload, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }
    }
}

using System;
using System.Configuration;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace ApartmanAidatTakip.Helpers
{
    /// <summary>
    /// KullaniciBilgileri çerezinin tarayıcı tarafında değiştirilmesini (BinaID / KullaniciID manipülasyonu)
    /// engellemek için sabit sunucu anahtarlı HMAC-SHA256 imzalama/doğrulama sağlar.
    /// (AppPool/IIS yeniden başlatmalarında ve derlemelerde çerezi bozmaz.)
    /// </summary>
    public static class CookieSecurityHelper
    {
        private const string FallbackSecret = "AptAidatTakip#2026!MultiBina$CookieHmacKey_v1";

        private static byte[] GetKeyBytes()
        {
            string secret = ConfigurationManager.AppSettings["CookieSecret"];
            if (string.IsNullOrWhiteSpace(secret))
            {
                secret = FallbackSecret;
            }
            return Encoding.UTF8.GetBytes(secret);
        }

        private static string ComputeHmac(string payload)
        {
            using (var hmac = new HMACSHA256(GetKeyBytes()))
            {
                byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
                return Convert.ToBase64String(hash)
                    .Replace('+', '-')
                    .Replace('/', '_')
                    .TrimEnd('=');
            }
        }

        public static string ImzaOlustur(string kullaniciId, string binaId, string kullaniciAdi, string parolaHash)
        {
            string payload = string.Join("|",
                kullaniciId ?? "",
                binaId ?? "",
                kullaniciAdi ?? "",
                parolaHash ?? "");

            return ComputeHmac(payload);
        }

        public static bool ImzaDogrula(HttpCookie cookie)
        {
            if (cookie == null) return false;

            string sig = cookie.Values["Sig"];
            if (string.IsNullOrWhiteSpace(sig)) return false;

            try
            {
                string expectedPayload = string.Join("|",
                    cookie.Values["KullaniciID"] ?? "",
                    cookie.Values["BinaID"] ?? "",
                    HttpUtility.UrlDecode(cookie.Values["KullaniciAdi"]) ?? "",
                    HttpUtility.UrlDecode(cookie.Values["Parola"]) ?? "");

                string expectedSig = ComputeHmac(expectedPayload);
                return SabitZamanliEsitMi(sig, expectedSig);
            }
            catch
            {
                return false;
            }
        }

        private static bool SabitZamanliEsitMi(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}

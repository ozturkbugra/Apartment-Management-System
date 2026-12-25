using System;
using System.Configuration;
using System.Security.Cryptography;
using System.Text;

namespace ApartmanAidatTakip.Helpers
{
    /// <summary>
    /// Daire sakinleri için telefon/PIN girmeden tek tıkla oturum açabilen
    /// HMAC-SHA256 imzalı otomatik giriş bağlantısı token'ı üretir ve doğrular.
    /// Token imza verisi DaireID, BinaID ve mevcut GirisKodu (PIN) değerlerine bağlıdır;
    /// PIN yenilendiğinde veya sakin değiştiğinde eski bağlantılar otomatik olarak geçersiz olur.
    /// </summary>
    public static class DaireLinkHelper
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

        public static string TokenOlustur(int daireId, int? binaId, string girisKodu)
        {
            if (daireId <= 0 || !binaId.HasValue || string.IsNullOrWhiteSpace(girisKodu))
            {
                return null;
            }

            string payload = string.Join("|",
                "DaireOtoGiris",
                "v1",
                daireId.ToString(),
                binaId.Value.ToString(),
                girisKodu.Trim());

            string sig = ComputeHmac(payload);
            return daireId + "." + sig;
        }

        public static bool TryParseToken(string token, out int daireId, out string sig)
        {
            daireId = 0;
            sig = null;

            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            int noktaIndex = token.IndexOf('.');
            if (noktaIndex <= 0 || noktaIndex >= token.Length - 1)
            {
                return false;
            }

            string idPart = token.Substring(0, noktaIndex);
            string sigPart = token.Substring(noktaIndex + 1).Trim();

            if (!int.TryParse(idPart, out daireId) || daireId <= 0 || string.IsNullOrWhiteSpace(sigPart))
            {
                return false;
            }

            sig = sigPart;
            return true;
        }

        public static bool TokenDogrula(int daireId, int? binaId, string girisKodu, string sig)
        {
            if (daireId <= 0 || !binaId.HasValue || string.IsNullOrWhiteSpace(girisKodu) || string.IsNullOrWhiteSpace(sig))
            {
                return false;
            }

            string payload = string.Join("|",
                "DaireOtoGiris",
                "v1",
                daireId.ToString(),
                binaId.Value.ToString(),
                girisKodu.Trim());

            string expectedSig = ComputeHmac(payload);
            return SabitZamanliEsitMi(sig, expectedSig);
        }

        private static bool SabitZamanliEsitMi(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}

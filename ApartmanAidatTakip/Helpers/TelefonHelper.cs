using System.Linq;

namespace ApartmanAidatTakip.Helpers
{
    public static class TelefonHelper
    {
        /// <summary>
        /// Girilen telefon numarasındaki boşluk ve özel karakterleri temizler,
        /// baştaki 0'ı kaldırarak veritabanı (nvarchar(10)) için 10 haneli formata (5XXXXXXXXX) indirger.
        /// </summary>
        public static string Normalize10Hane(string telefon)
        {
            if (string.IsNullOrWhiteSpace(telefon)) return null;

            string digits = new string(telefon.Where(char.IsDigit).ToArray());
            if (digits.StartsWith("90") && digits.Length == 12)
            {
                digits = digits.Substring(2);
            }
            if (digits.StartsWith("0") && digits.Length > 10)
            {
                digits = digits.Substring(1);
            }
            if (digits.Length > 10)
            {
                digits = digits.Substring(digits.Length - 10);
            }

            return string.IsNullOrEmpty(digits) ? null : digits;
        }

        /// <summary>
        /// 10 haneli telefon numarasını ekranda 0555 555 55 55 biçiminde gösterir.
        /// </summary>
        public static string Formatla(string telefon)
        {
            string digits = Normalize10Hane(telefon);
            if (string.IsNullOrEmpty(digits)) return "-";
            if (digits.Length != 10) return telefon;

            return string.Format("0{0} {1} {2} {3}",
                digits.Substring(0, 3),
                digits.Substring(3, 3),
                digits.Substring(6, 2),
                digits.Substring(8, 2));
        }
    }
}

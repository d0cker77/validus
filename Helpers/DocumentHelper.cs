using System.IO;
using System.Security.Cryptography;

namespace ValidusWeb.Helpers
{
    public static class DocumentHelper
    {
        // Byte array'i base64 string'e dönüştür
        public static string ToBase64(byte[] bytes)
        {
            return Convert.ToBase64String(bytes);
        }

        // Dosya hash'i (SHA256) - duplicate kontrolü için
        public static string ComputeFileHash(byte[] bytes)
        {
            using var sha256 = SHA256.Create();
            var hash = sha256.ComputeHash(bytes);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        // Sayfa sayısı - basit implementasyon
        public static int GetPageCount(string fileName, byte[] fileBytes)
        {
            var ext = Path.GetExtension(fileName)?.ToLowerInvariant();

            if (ext == ".pdf")
            {
                // Şimdilik sadece 0 dönüyoruz, ileride gerçek PDF sayımını ekleriz
                return 0;
            }
            else if (ext == ".tif" || ext == ".tiff")
            {
                // TIF için şimdilik 1 sayfa kabul ediyoruz
                return 1;
            }

            return 0;
        }
    }
}

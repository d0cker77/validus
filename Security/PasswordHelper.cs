// Security/PasswordHelper.cs
using System.Security.Cryptography;
using System.Text;

namespace ValidusWeb.Security
{
    public static class PasswordHelper
    {
        // Kayıt/seed sırasında kullanmak istersen:
        public static string HashPasswordSingle(string password)
        {
            using var sha256 = SHA256.Create();
            var hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
        }

        // Girişte doğrulama
        public static bool VerifyPasswordSingle(string password, string stored)
        {
            using var sha256 = SHA256.Create();
            var inputHash = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
            var inputHashHex = BitConverter.ToString(inputHash).Replace("-", "").ToLower();

            return inputHashHex == stored.ToLower(); // Karşılaştır
        }
    }

}

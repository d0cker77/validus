using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using ValidusWeb.Data;

namespace ValidusWeb.Controllers
{
    public class UserController : Controller
    {
        private readonly ApplicationDbContext _db;

        public UserController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var uname = HttpContext.Session.GetString("Username");
            if (string.IsNullOrEmpty(uname)) return RedirectToAction("Login", "Account");

            var user = await _db.Users.FirstOrDefaultAsync(x => x.Username == uname);
            if (user == null) return RedirectToAction("Login", "Account");

            return View(user); // İstersen özel bir ViewModel ile dönebiliriz
        }

        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View(); // basit form: current/new/confirm
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            if (string.IsNullOrWhiteSpace(newPassword) || newPassword != confirmPassword)
            {
                ModelState.AddModelError("", "Yeni şifre doğrulanamadı.");
                return View();
            }

            var uname = HttpContext.Session.GetString("Username");
            if (string.IsNullOrEmpty(uname)) return RedirectToAction("Login", "Account");

            var user = await _db.Users.FirstOrDefaultAsync(x => x.Username == uname);
            if (user == null) return RedirectToAction("Login", "Account");

            string Hash(string s)
            {
                using var sha = SHA256.Create();
                return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
            }

            var currentHash = Hash(currentPassword ?? "");
            if (!string.Equals(user.PasswordHash, currentHash, StringComparison.Ordinal))
            {
                ModelState.AddModelError("", "Mevcut şifre yanlış.");
                return View();
            }

            user.PasswordHash = Hash(newPassword);
            await _db.SaveChangesAsync();

            TempData["ok"] = "Şifreniz güncellendi.";
            return RedirectToAction(nameof(Profile));
        }
    }
}

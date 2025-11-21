using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ValidusWeb.Data;
using ValidusWeb.Helpers;
using ValidusWeb.Models;
using ValidusWeb.Security;


namespace ValidusWeb.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<AccountController> _logger;
        private readonly IConfiguration _cfg;
        public AccountController(ApplicationDbContext db, IConfiguration cfg,ILogger<AccountController> logger)
        { 
            _db = db;
            _logger = logger;
            _cfg = cfg;
        }



        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View(); // Views/Account/AccessDenied.cshtml
        }


        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
           => View(new Models.LoginViewModel { ReturnUrl = returnUrl });

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(ValidusWeb.Models.LoginViewModel model)
        {
            // Form verilerinden şifreyi al (güvenlik için trim)
            var rawPwd = Request.HasFormContentType ? Request.Form["Password"].ToString().Trim() : null;

            // 1. Model state kontrolü
            if (!ModelState.IsValid)
            {
                return Json(new { success = false, message = "Invalid login attempt. Please check your input." });
            }

            // 2. Kullanıcı adı veya e-posta üzerinden kullanıcıyı bul
            var input = model.Username?.Trim();
            var user = await _db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Username == input || u.Email == input);

            if (user == null)
            {
                return Json(new { success = false, message = "Invalid username or password." });
            }

            // 3. Kullanıcının aktif olup olmadığını kontrol et
            if (!user.IsActive)
            {
                return Json(new { success = false, message = "This account is currently disabled. Please contact the administrator." });
            }

            // 4. Şifre kontrolü
            if (!PasswordHelper.VerifyPasswordSingle(model.Password, user.PasswordHash))
            {
                return Json(new { success = false, message = "Invalid username or password." });
            }

            // 5. Rol belirleme
            var effectiveRole = user.IsAdmin ? "Admin"
                              : string.IsNullOrWhiteSpace(user.Role) ? "User"
                              : user.Role;

            // 6. Claims tanımlama
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Email, user.Email ?? string.Empty),
                new Claim(ClaimTypes.GivenName, user.FullName ?? user.Username),
                new Claim(ClaimTypes.Role, effectiveRole)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            // 7. Cookie Authentication özellikleri
            var authProps = new AuthenticationProperties
            {
                IsPersistent = model.RememberMe,
                ExpiresUtc = model.RememberMe
                    ? DateTimeOffset.UtcNow.AddDays(14)
                    : DateTimeOffset.UtcNow.AddHours(8)
            };

            // 8. Cookie login işlemi
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, authProps);

            // 9. Session bilgilerini kaydet
            HttpContext.Session.SetInt32("UserId", user.Id);

            
            var role = user.IsAdmin ? "Admin" : "User";
            HttpContext.Session.SetString("UserRole", role);

            // AdminOnly filter'ı için net bayrak
            HttpContext.Session.SetInt32("IsAdmin", user.IsAdmin ? 1 : 0);
            HttpContext.Session.SetString("Email", user.Email ?? "");
            HttpContext.Session.SetString("Username", user.Username);
            HttpContext.Session.SetString("FullName", user.FullName ?? user.Username);


            // 10. Başarılı login sonucu
            return Json(new
            {
                success = true,
                message = "Login successful. Redirecting...",
                redirectUrl = !string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl)
                    ? model.ReturnUrl
                    : Url.Action("Index", "Home")
            });
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            HttpContext.Session.Clear();
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login", "Account");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel vm)
        {
            if (vm == null || string.IsNullOrWhiteSpace(vm.NewPassword) || string.IsNullOrWhiteSpace(vm.ConfirmNewPassword))
                return Json(new { success = false, message = "Please fill all required fields." });

            if (vm.NewPassword != vm.ConfirmNewPassword)
                return Json(new { success = false, message = "New password and confirmation do not match." });

            if (vm.NewPassword.Length < 6)
                return Json(new { success = false, message = "New password must be at least 6 characters." });

            // Aktif kullanıcıyı bul
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
                return Json(new { success = false, message = "User not found." });

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
            if (user == null)
                return Json(new { success = false, message = "User not found or inactive." });

             
            // Yeni şifreyi hash’le ve kaydet
             
            user.PasswordHash = PasswordHelper.HashPasswordSingle(vm.NewPassword); // varsa bu yolu tercih et

        
            // string Hash(string s) {
            //     using var sha = SHA256.Create();
            //     return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
            // }
            // user.PasswordHash = Hash(vm.NewPassword);

            await _db.SaveChangesAsync();

 
            return Json(new { success = true, message = "Password updated successfully." });
        }
        // ===== Forgot Password (Username) =====
        [HttpGet]
        public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword([Bind("Email")] ForgotPasswordViewModel vm, CancellationToken ct)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var email = vm.Email?.Trim();
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email && u.IsActive, ct);

            // Güvenlik: her durumda aynı yanıt
            if (user is null) return Ok();

            var token = Guid.NewGuid().ToString("N");
            user.PasswordResetToken = token;
            user.PasswordResetTokenExpires = DateTime.UtcNow.AddHours(2);
            await _db.SaveChangesAsync(ct);

            var resetUrl = Url.Action(nameof(ResetPassword), "Account",
                new { token, email = user.Email }, Request.Scheme)!;

            var html = $@"
            <p>Hello,</p>
            <p>You requested a password reset for your Validus account.</p>
            <p><a href=""{resetUrl}"">Click here to reset your password</a></p>
            <p>This link will expire in 2 hours.</p>";

            try
            {
                await ValidusWeb.Helpers.MailHelper.SendMailAsync(_cfg, user.Email, "Reset your Validus password", html, ct);
            }
            catch
            {
                
                // _logger.LogError(ex, "ForgotPassword email sending failed");
            }

            return Ok();
        }
        // ===== Reset Password (Username) =====
        [HttpGet]
        public IActionResult ResetPassword(string token, string username)
        {
            var model = new ResetPasswordViewModel
            {
                Token = token ?? string.Empty,
                Username = username ?? string.Empty
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel vm)
        {
            if (!ModelState.IsValid) return View(vm);

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == vm.Username && u.IsActive);
            if (user == null)
            {
                ModelState.AddModelError("", "Kullanıcı bulunamadı.");
                return View(vm);
            }

            if (string.IsNullOrEmpty(user.PasswordResetToken) ||
                !string.Equals(user.PasswordResetToken, vm.Token, StringComparison.Ordinal) ||
                user.PasswordResetTokenExpires == null ||
                user.PasswordResetTokenExpires <= DateTime.UtcNow)
            {
                ModelState.AddModelError("", "Token geçersiz veya süresi dolmuş.");
                return View(vm);
            }

            string Hash(string s)
            {
                using var sha = SHA256.Create();
                return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
            }

            user.PasswordHash = Hash(vm.NewPassword);
            // Token tek kullanımlık
            user.PasswordResetToken = null;
            user.PasswordResetTokenExpires = null;

            await _db.SaveChangesAsync();

            TempData["ok"] = "Şifreniz güncellendi. Giriş yapabilirsiniz.";
            return RedirectToAction(nameof(Login));
        }
    }
}

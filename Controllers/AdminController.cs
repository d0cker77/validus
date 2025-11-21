using DocumentFormat.OpenXml.Vml.Office;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ValidusWeb.Data;
using ValidusWeb.Filters;
using ValidusWeb.Models;

namespace ValidusWeb.Controllers
{
    [AdminOnly]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AdminController(ApplicationDbContext db)
        {
            _db = db;
        }

        // =========================================================
        // =============== USERS (UserList / Create / Edit / Delete)
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> UserList()
        {
            var users = await _db.Users
                .OrderByDescending(u => u.CreatedDate)
                .ToListAsync();

            return View(users);
        }

        [HttpGet]
        public IActionResult CreateUser()
        {
            return View(new UserCreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(UserCreateViewModel vm)
        {
            if (!ModelState.IsValid)
                return View(vm);

            // Username tekil mi?
            var exists = await _db.Users.AnyAsync(u => u.Username == vm.Username);
            if (exists)
            {
                ModelState.AddModelError(nameof(vm.Username), "Bu kullanıcı adı zaten mevcut.");
                return View(vm);
            }

            string Hash(string s)
            {
                using var sha = SHA256.Create();
                return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
            }

            var user = new User
            {
                Username = vm.Username,
                Email = vm.Email ?? $"{vm.Username}@local",
                // FullName viewmodel’de yoksa Username ile dolduruyoruz (DB’de NOT NULL)
                FullName = vm.Username,
                PasswordHash = Hash(vm.Password),
                Role = string.IsNullOrWhiteSpace(vm.Role) ? "User" : vm.Role,
                IsAdmin = string.Equals(vm.Role, "Admin", StringComparison.OrdinalIgnoreCase),
                IsActive = vm.IsActive,
                CreatedDate = DateTime.UtcNow
            };

            _db.Users.Add(user); 
            await _db.SaveChangesAsync();

            return RedirectToAction(nameof(UserList));
        }

        [HttpGet]
        public async Task<IActionResult> EditUser(int id)
        {
            var user = await _db.Users.FindAsync(id);
            if (user == null)
                return NotFound();

            var vm = new UserEditViewModel
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role,
                IsActive = user.IsActive
            };

            return View(vm);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditUser(UserEditViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(ms => ms.Value.Errors.Count > 0)
                    .Select(ms => new {
                        Key = ms.Key,
                        Errors = ms.Value.Errors.Select(e => e.ErrorMessage).ToList()
                    }).ToList();

                Console.WriteLine(JsonConvert.SerializeObject(errors));
                return View(vm);
            }

            var user = await _db.Users.FindAsync(vm.Id);
            if (user == null)
                return NotFound();

            // Güncellemeler
            user.Username = vm.Username;
            user.Email = vm.Email;
            user.FullName = vm.FullName;
            user.Role = vm.Role;
            user.IsActive = vm.IsActive;

            // Şifre değiştirildiyse güncelle
            if (!string.IsNullOrWhiteSpace(vm.Password))
            {
                using var sha = SHA256.Create();
                user.PasswordHash = Convert.ToHexString(
                    sha.ComputeHash(Encoding.UTF8.GetBytes(vm.Password))
                );
            }

            await _db.SaveChangesAsync();

            return RedirectToAction(nameof(UserList));
        }

        [HttpGet]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _db.Users.FindAsync(id);
            if (user == null)
                return Json(new { success = false, message = "User not found." });

            _db.Users.Remove(user);
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // =========================================================
        // =============== DOCUMENT TYPES (List / Create)
        // =========================================================

        //[HttpGet]
        //public async Task<IActionResult> DocumentTypeList()
        //{
        //    var list = await _db.DocumentTypes
        //        .OrderByDescending(x => x.Id)
        //        .ToListAsync();
        //    return View(list);
        //}
        //[HttpGet]
        //public async Task<IActionResult> CreateDocumentType()
        //{
        //    // Session'dan kullanıcı adını al
        //    var username = HttpContext.Session.GetString("Username") ?? "System";

        //    var model = new CreateDocumentTypeViewModel
        //    {
        //        Language = "tr",      // Varsayılan dil
        //        IsActive = true,      // Varsayılan aktif
        //        CreatedBy = username, // Session'dan gelen kullanıcı
        //        CreatedTime = DateTime.UtcNow,

        //         DocumentTypeList = await _db.DocumentTypes
        //        .AsNoTracking()
        //        .OrderByDescending(x => x.Id)
        //        .ToListAsync()
        //    };

        //    return View(model);
        //}
        [HttpGet]
        public async Task<IActionResult> CreateDocumentType()
        {
            var vm = new CreateDocumentTypeViewModel
            {
                DocumentTypeList = await _db.DocumentTypes.OrderByDescending(x => x.Id).ToListAsync()
            };
            return View(vm);
        }


        [ValidateAntiForgeryToken]
        [HttpPost]
        public async Task<IActionResult> CreateDocumentType(CreateDocumentTypeViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                  var errs = ModelState.Where(x=>x.Value?.Errors.Any()==true)
                      .Select(x => new { x.Key, x.Value!.Errors[0].ErrorMessage }).ToList();
                vm.DocumentTypeList = await _db.DocumentTypes
                    .OrderByDescending(x => x.Id)
                    .ToListAsync();
                return View(vm);
                
                 
            }
            var now = DateTime.UtcNow;
            var createdBy = HttpContext.Session.GetString("Username") ?? "system";
            var entity = new DocumentType
            {
                Name = vm.Name.Trim(),
                IntellivusDocTypeID = vm.IntellivusDocTypeID.Trim(),
                Language = vm.Language ?? "en",
                Title = string.IsNullOrWhiteSpace(vm.Title) ? vm.Name.Trim() : vm.Title.Trim(),
                IsActive = vm.IsActive,
                CreatedBy = createdBy,
                CreatedTime = now
            };

            _db.DocumentTypes.Add(entity);
            await _db.SaveChangesAsync();

            // PRG pattern: yenile, liste güncel gelsin
            return RedirectToAction(nameof(CreateDocumentType));
        }

        // --- Listeyi parça olarak getir (AJAX yenileme için)
        [HttpGet]
        public async Task<IActionResult> GetDocumentTypeList()
        {
            var list = await _db.DocumentTypes
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            return PartialView("_DocumentTypeList", list);
        }

        // --- Çoklu silme
        [ValidateAntiForgeryToken]
        [HttpPost]
        public async Task<IActionResult> DeleteDocumentTypes([FromBody] List<int> ids)
        {
            if (ids == null || ids.Count == 0)
                return Json(new { success = false, message = "No selection." });

            var items = await _db.DocumentTypes.Where(x => ids.Contains(x.Id)).ToListAsync();
            if (items.Count == 0)
                return Json(new { success = false, message = "Not found." });

            _db.DocumentTypes.RemoveRange(items);
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // --- Edit Modal (inline)
        [HttpGet]
        public async Task<IActionResult> EditDocumentTypeModal(int id)
        {
            var t = await _db.DocumentTypes.FindAsync(id);
            if (t == null) return NotFound();

            var vm = new CreateDocumentTypeViewModel
            {
                Id = t.Id,
                Name = t.Name,
                IntellivusDocTypeID = t.IntellivusDocTypeID,
                Language = t.Language,
                FieldsDefinition = t.FieldsDefinition,
                Title = t.Title,
                IsActive = t.IsActive,
                CreatedBy = t.CreatedBy,
                CreatedTime = t.CreatedTime
            };

            return PartialView("_EditDocumentTypeModal", vm);
        }

        // --- Edit kaydet (modal submit)
        [ValidateAntiForgeryToken]
        [HttpPost]
        public async Task<IActionResult> SaveDocumentTypeEdit(CreateDocumentTypeViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                // Gerekirse validation detaylarını dönebiliriz
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();

                return Json(new { success = false, message = "Validation failed.", errors });
            }

            var entity = await _db.DocumentTypes.FindAsync(vm.Id);
            if (entity == null)
                return Json(new { success = false, message = "Document type not found." });

            // Sadece düzenlenebilen alanlar
            entity.Name = vm.Name?.Trim();
            entity.IntellivusDocTypeID = vm.IntellivusDocTypeID?.Trim();

            // Güncelleme zamanı varsa (opsiyonel)
            // entity.UpdatedTime = DateTime.UtcNow;

            try
            {
                await _db.SaveChangesAsync();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = $"Error while saving: {ex.Message}" });
            }
        }

    }
}

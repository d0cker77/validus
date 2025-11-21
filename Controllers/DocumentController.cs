using ClosedXML.Excel;
using DocumentFormat.OpenXml.InkML;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using ValidusWeb.Data;
using ValidusWeb.Helpers;
using ValidusWeb.Models;


namespace ValidusWeb.Controllers
{
    public class DocumentController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IHttpClientFactory? _httpFactory;
        private readonly IConfiguration _cfg;
        private readonly IntellivusService _intellivusService;
        private readonly ILogger<DocumentController> _logger;
        public DocumentController(ApplicationDbContext db, IConfiguration cfg, IHttpClientFactory? httpFactory = null)
        {
            _db = db;
            _cfg = cfg;
            _httpFactory = httpFactory;
            _intellivusService = new IntellivusService(db);
        }

        // ===================== LIST VIEWS =====================

        [HttpGet]
        public async Task<IActionResult> DocumentList()
        {
            var vm = new DocumentListAndUploadViewModel
            {
                DocumentTypes = await _db.DocumentTypes
                              .OrderBy(x => x.Name)
                              .ToListAsync(),
                Documents = await _db.Documents
                          .Include(d => d.DocumentType)
                          .Include(d => d.User)
                          .Where(d => d.IsDeleted == false)// Artık UserId → Users.Id join yapılır
                          .OrderByDescending(d => d.Id)
                          .ToListAsync()
            };

            return View(vm); // Views/Document/DocumentList.cshtml
        }

        [HttpGet]
        public async Task<IActionResult> GetDocumentListPartial()
        {
            var vm = new DocumentListAndUploadViewModel
            {
                DocumentTypes = await _db.DocumentTypes.OrderBy(x => x.Name).ToListAsync(),
                Documents = await _db.Documents.Include(d => d.DocumentType)
                                                .Include(d => d.User)
                                                .Where(d => d.IsDeleted == false)
                                               .OrderByDescending(d => d.Id)
                                               .ToListAsync()
            };
            return PartialView("_DocumentListPartial", vm);
        }

        // ===================== UPLOAD =====================

        // View/JS tarafında form: UploadModel.DocumentTypeId + UploadModel.File


        [HttpPost]
        [RequestSizeLimit(1024L * 1024L * 200L)]
        public async Task<IActionResult> UploadDocumentFromModal(IFormFile file, int documentTypeId)
        {
            if (file == null || file.Length == 0) return BadRequest("No file selected.");
            if (documentTypeId <= 0) return BadRequest("Document type not selected.");

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? "";
            if (ext != ".pdf" )
                return BadRequest("Only PDF files are allowed.");

          
            // Dosyayı belleğe al
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var bytes = ms.ToArray();

            // Helper'larla üretimler
            var base64 = DocumentHelper.ToBase64(bytes);
            var fileHash = DocumentHelper.ComputeFileHash(bytes);
            var pageCount = DocumentHelper.GetPageCount(file.FileName, bytes); 
            // Dosya zaten var mı kontrol et
            var duplicate = await _db.Documents
                .AnyAsync(d => d.FileHash == fileHash && d.IsDeleted == false);
            if (duplicate)
                return BadRequest("This file has already been uploaded before.");

            // Kullanıcıyı bul (önce session UserId, yoksa Username ile)
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                var username = HttpContext.Session.GetString("Username");
                if (string.IsNullOrWhiteSpace(username))
                    return Unauthorized("Session not found.");

                userId = await _db.Users
                    .Where(u => u.Username == username)
                    .Select(u => (int?)u.Id)
                    .FirstOrDefaultAsync();

                if (userId == null)
                    return Unauthorized("User not found.");
            }


             
            // Barcode oluştur
            string prefix = "DOC";
            string today = DateTime.Now.ToString("ddMMyy"); // Örn: 250728
            string randomPart = Guid.NewGuid().ToString("N").Substring(0, 4).ToUpper(); // Örn: 8BED

            string barcode = $"{prefix}-{today}-{randomPart}";
            // Document kaydı
            var doc = new Document
            {
                DocumentTypeId = documentTypeId,
                UserId = userId,
                FileName = file.FileName,
                Barcode = barcode,
                PageCount = pageCount,
                Status = "Uploaded",
                Base64Content = base64,
                CreatedDate = DateTime.UtcNow,
                LastModifiedDate = null,
                IsDeleted = false,
                ApiResultJson = null,
                SentToApiTime = null,
                DocumentFieldValueId = null,
                ExternalDocumentId = null,
                IntellivusJsonResult = null,
                IntellivusDocTypeID = null,
                ValidatedFieldsJson = null,
                FileHash = fileHash
            };

            _db.Documents.Add(doc);
            await _db.SaveChangesAsync();

            // Listeyi güncelle
            var listVm = new ValidusWeb.Models.DocumentListAndUploadViewModel
            {
                DocumentTypes = await _db.DocumentTypes.OrderBy(x => x.Name).ToListAsync(),
                Documents = await _db.Documents
                                    .Include(d => d.DocumentType)
                                    .Include(d => d.User) // User bilgisi artık FK ile gelir
                                    .OrderByDescending(d => d.Id)
                                    .AsNoTracking()
                                    .ToListAsync()
            };

            return PartialView("_DocumentListPartial", listVm);
        }



        // ===================== INTELLIVUS ENTEGRASYONU =====================

        // JS: fetch('/Document/SendDocumentsToIntellivus', { method:'POST', headers:{'Content-Type':'application/json'}, body: JSON.stringify([1,2,3]) })
        
        private int GetPageCount(byte[] fileBytes, string extension)
        {
            extension = extension.ToLower();

            // PDF sayfa sayısı
            if (extension == "pdf")
            {
                using (var stream = new MemoryStream(fileBytes))
                {
                    using (var document = PdfDocument.Open(stream))
                    {
                        return document.NumberOfPages;
                    }
                }
            }
             
            // Desteklenmeyen dosya tipi
            throw new NotSupportedException("Page count cannot be calculated for this file type.");
        }

        [HttpPost]
        public async Task<IActionResult> UploadDocumentToIntellivus([FromBody] int documentId)
        {
            var document = _db.Documents
                .Include(d => d.DocumentType)
                .FirstOrDefault(d => d.Id == documentId);

            if (document == null)
                return Json(new { success = false, message = "Document not found." });

            var extension = Path.GetExtension(document.FileName)?.Replace(".", "").ToLower();
            byte[] fileBytes = Convert.FromBase64String(document.Base64Content);
            int pageCount = GetPageCount(fileBytes, extension);

            if (string.IsNullOrWhiteSpace(document.DocumentType.IntellivusDocTypeID))
                return Json(new { success = false, message = "IntellivusDocTypeID is missing for this DocumentType." });

            var payload = new[]
            {
            new { key = "_clientId", value = "Validus" },
            new { key = "_platform", value = "TEST" },
            //new { key = "_callbackurl", value = "https://validus.net.tr/Intellivus/Notify" },
            new { key = "_callbackUrl", value = "https://maleah-waterless-photoelectrically.ngrok-free.dev/Intellivus/Notify" },
            new { key = "_token", value = "9395dd91-c8ab-42c9-ab8f-f9b72bfc34a6" },
            new { key = "_documentName", value = document.FileName },
            new { key = "_base64", value = document.Base64Content },
            new { key = "_xType", value = extension },
            new { key = "_documentType", value = document.DocumentType.IntellivusDocTypeID },
            new { key = "_numberOfPage", value = pageCount.ToString() }
        };

            string jsonPayload = JsonConvert.SerializeObject(payload);

            using var httpClient = new HttpClient();
            httpClient.BaseAddress = new Uri("https://ai.paperwork.com.tr/IV/DocumentService/");

            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync("UploadDocument", content);

            if (!response.IsSuccessStatusCode)
                return Json(new { success = false, message = "UploadDocument çağrısı başarısız." });

            var resultString = await response.Content.ReadAsStringAsync();
            var root = JObject.Parse(resultString);

            if (root["Code"]?.ToString() != "200" || root["Status"]?.ToString().ToLower() != "true")
                return Json(new { success = false, message = root["Message"]?.ToString() ?? "Hata alındı." });

            var responseString = root["Response"]?.ToString();

            if (string.IsNullOrEmpty(responseString))
                return Json(new { success = false, message = "Empty response data received." });

            var responseJson = JObject.Parse(responseString.Trim());

            var documentIdFromResponse = responseJson.SelectToken("$.DocumentId")?.ToString();
            if (string.IsNullOrEmpty(documentIdFromResponse))
                return Json(new { success = false, message = "DocumentId could not be retrieved from response." });

            document.Status = "Analyzing";
            // Veritabanına DocumentId kaydet
            document.ExternalDocumentId = documentIdFromResponse;
            _db.SaveChanges();

            return Json(new
            {
                success = true,
                message = "Document successfully uploaded to Intellivus.",
                intellivusDocumentId = documentIdFromResponse
            });
        }



       


        // ===================== VIEWER / FIELD API’LERİ =====================

        // Viewer için: base64 + tipi
        [HttpGet]
        public async Task<IActionResult> GetBase64Document(int documentId)
        {
            var doc = await _db.Documents.FirstOrDefaultAsync(x => x.Id == documentId);
            if (doc == null) return NotFound();

            var ext = Path.GetExtension(doc.FileName).ToLowerInvariant();
            var fileType = ext == ".pdf" ? "pdf" : "tiff";
            return Json(new { base64 = doc.Base64Content, fileType });
        }


        [HttpGet]
        public async Task<IActionResult> GetAIDetailFields(int documentId)
        {
            // 1. Belge kontrolü
            var doc = await _db.Documents.FirstOrDefaultAsync(x => x.Id == documentId);
            if (doc == null)
                return Json(new { success = false, message = "Belge bulunamadı." });

            // 2. Validated alanlar
            var validatedFields = await _db.DocumentValidations
                .Where(v => v.DocumentId == documentId)
                .Select(v => new
                {
                    v.FieldName,
                    v.Value,
                    v.IsValidated,
                    v.ValidationDate,
                    ValidatedByUser = v.ValidatedByUser != null ? v.ValidatedByUser.Username : null
                })
                .ToListAsync();

            // 3. Raw alanlar
            var rawFields = await _db.DocumentFieldRawValues
                .Where(r => r.DocumentId == documentId)
                .Select(r => new
                {
                    FieldName = r.FieldId,
                    Value = r.RawValue
                })
                .ToListAsync();

            // 4. Merge
            var merged = new Dictionary<string, object>();

            // a) raw
            foreach (var raw in rawFields)
            {
                merged[raw.FieldName] = new
                {
                    fieldName = raw.FieldName,
                    value = raw.Value,
                    isValidated = false,
                    validatedBy = (string)null,
                    validationDate = (DateTime?)null
                };
            }

            // b) validated (aynı varsa override)
            foreach (var val in validatedFields)
            {
                merged[val.FieldName] = new
                {
                    fieldName = val.FieldName,
                    value = val.Value,
                    isValidated = val.IsValidated,
                    validatedBy = val.ValidatedByUser,
                    validationDate = val.ValidationDate
                };
            }

            // ------------------------------------------------------
            // 5) Parent field'ları gizle (ör: recipient_details)
            //    Eğer baseName = "recipient_details" için
            //    "recipient_details" + "recipient_details_0_xxx" birlikte varsa,
            //    "recipient_details" hiç gönderilmez.
            // ------------------------------------------------------
            string GetBaseName(string fieldName)
            {
                // recipient_details_0_recipient_name  -> base = recipient_details
                var m = Regex.Match(fieldName, @"^(?<base>.+?)_(\d+)_");
                if (m.Success)
                    return m.Groups["base"].Value;

                return fieldName;
            }

            var allKeys = merged.Keys.ToList();

            // baseName -> o baseName'e ait tüm key'ler
            var grouped = allKeys.GroupBy(k => GetBaseName(k));

            var toHide = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var group in grouped)
            {
                var baseName = group.Key;

                // Bu base için expanded child var mı?
                bool hasExpandedChild = group.Any(k =>
                    !k.Equals(baseName, StringComparison.OrdinalIgnoreCase) &&
                    Regex.IsMatch(k, "^" + Regex.Escape(baseName) + @"_\d+_"));

                // Hem ana field hem de child varsa, ana'yı gizle
                if (hasExpandedChild && group.Any(k => k.Equals(baseName, StringComparison.OrdinalIgnoreCase)))
                {
                    toHide.Add(baseName);  // Ör: "recipient_details"
                }
            }

            var filtered = merged
                .Where(kvp => !toHide.Contains(kvp.Key))
                .Select(kvp => kvp.Value)
                .ToList();

            return Json(filtered);
        }


        [HttpPost]
        public async Task<IActionResult> SaveValidatedFieldSingle(int documentId, string fieldName, string value, bool validate)
       {
            
            

            try
            {
                if (documentId <= 0 || string.IsNullOrWhiteSpace(fieldName))
                    return Json(new { success = false, message = "Invalid parameters." });

                if (string.IsNullOrWhiteSpace(value))
                    return Json(new { success = false, message = "Field value cannot be empty." });

                var currentUserId = HttpContext.Session.GetInt32("UserId");
                if (currentUserId == null)
                    return Json(new { success = false, message = "User session not found." });

                var currentUsername = HttpContext.Session.GetString("FullName") ?? HttpContext.Session.GetString("Username");
                if (string.IsNullOrWhiteSpace(currentUsername))
                    return Json(new { success = false, message = "User session not found." });  

                var document = await _db.Documents
                    .FirstOrDefaultAsync(d => d.Id == documentId && d.IsDeleted == false);

                if (document == null)
                    return Json(new { success = false, message = "Document not found." });

                var existingValidation = await _db.DocumentValidations
                    .FirstOrDefaultAsync(v => v.DocumentId == documentId && v.FieldName == fieldName);

                if (existingValidation != null)
                {
                    existingValidation.Value = value;

                    if (validate)
                    {
                        // Enter ile valide edildi
                        existingValidation.IsValidated = true;
                        existingValidation.ValidationDate = DateTime.UtcNow;
                        existingValidation.ValidatedBy = currentUserId;
                        existingValidation.UserId = currentUserId;
                    }
                    else
                    {
                        // Sadece kaydedildi, henüz valide değil
                        existingValidation.IsValidated = false;
                        existingValidation.ValidationDate = null;
                        existingValidation.ValidatedBy = null;

                    }
                }
                else
                {
                    // İlk kez oluşturuluyor
                    var validation = new DocumentValidation
                    {
                        DocumentId = documentId,
                        FieldName = fieldName,
                        Value = value,
                        IsValidated = validate,
                        ValidationDate = validate ? DateTime.UtcNow : null,
                        ValidatedBy = validate ? currentUserId : null,
                        UserId = document.UserId
                    };

                    await _db.DocumentValidations.AddAsync(validation);
                }

                // Tüm alanlar kontrol edilir
                var totalFields = await _db.DocumentFieldRawValues.CountAsync(f => f.DocumentId == documentId);
                var validatedFields = await _db.DocumentValidations.CountAsync(v => v.DocumentId == documentId && v.IsValidated);

                if (totalFields > 0 && validatedFields >= totalFields)
                    document.Status = "Validated";
                else if (validatedFields > 0)
                    document.Status = "InProgress";
                else
                    document.Status = "Analyzed";

                document.LastModifiedDate = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                return Json(new { success = true, message = validate ? "Field validated successfully." : "Field saved but not validated." });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Unexpected error occurred.",
                    error = ex.Message
                });
            }
        }
        public class BulkFieldUpdateDto
        {
            public int DocumentId { get; set; }
            public List<FieldUpdateItem> Fields { get; set; } = new();
        }
        public class FieldUpdateItem
        {
            public string FieldName { get; set; }
            public string Value { get; set; }
            public bool IsValidated { get; set; } // frontendden true/false geliyor
        }

        [HttpPost]
        public async Task<IActionResult> SaveBulkFieldChanges([FromBody] List<FieldChangeDto> changes)
        {
            if (changes == null || !changes.Any())
                return Json(new { success = false, message = "No changes received." });

            try
            {
                var currentUserId = HttpContext.Session.GetInt32("UserId");
                var currentUsername = HttpContext.Session.GetString("FullName") ?? HttpContext.Session.GetString("Username");
                if (currentUserId == null || string.IsNullOrWhiteSpace(currentUsername))
                    return Json(new { success = false, message = "User session not found." });

                // ---------------------------
                // 1) Değişiklikleri kaydet
                // ---------------------------
                foreach (var change in changes)
                {
                    if (change.DocumentId <= 0 || string.IsNullOrWhiteSpace(change.FieldName))
                        continue;

                    var validation = await _db.DocumentValidations
                        .FirstOrDefaultAsync(v => v.DocumentId == change.DocumentId && v.FieldName == change.FieldName);

                    if (validation != null)
                    {
                        validation.Value = change.Value;

                        if (change.Validate)
                        {
                            validation.IsValidated = true;
                            validation.ValidationDate = DateTime.UtcNow;
                            validation.ValidatedBy = currentUserId;
                        }
                        else
                        {
                            validation.IsValidated = false;
                            validation.ValidationDate = null;
                            validation.ValidatedBy = null;
                        }
                    }
                    else
                    {
                        var newValidation = new DocumentValidation
                        {
                            DocumentId = change.DocumentId,
                            FieldName = change.FieldName,
                            Value = change.Value,
                            IsValidated = change.Validate,
                            ValidationDate = change.Validate ? DateTime.UtcNow : null,
                            ValidatedBy = change.Validate ? currentUserId : null,
                        };
                        await _db.DocumentValidations.AddAsync(newValidation);
                    }
                }

                await _db.SaveChangesAsync();


                // ---------------------------
                // 2) Parent field filtering (recipient_details gibi)
                // ---------------------------
                string GetBaseName(string fieldName)
                {
                    var m = Regex.Match(fieldName, @"^(?<base>.+?)_(\d+)_");
                    return m.Success ? m.Groups["base"].Value : fieldName;
                }

                HashSet<string> GetHiddenParents(List<string> names)
                {
                    var grouped = names.GroupBy(n => GetBaseName(n), StringComparer.OrdinalIgnoreCase);
                    var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var g in grouped)
                    {
                        string baseName = g.Key;

                        bool hasChild = g.Any(n =>
                            !n.Equals(baseName, StringComparison.OrdinalIgnoreCase) &&
                            Regex.IsMatch(n, "^" + Regex.Escape(baseName) + @"_\d+_"));

                        if (hasChild && g.Any(n => n.Equals(baseName, StringComparison.OrdinalIgnoreCase)))
                            hidden.Add(baseName);
                    }

                    return hidden;
                }


                // ---------------------------
                // 3) Her belge için status hesapla
                // ---------------------------
                var distinctDocIds = changes.Select(c => c.DocumentId).Distinct().ToList();

                foreach (var docId in distinctDocIds)
                {
                    var document = await _db.Documents.FirstOrDefaultAsync(d => d.Id == docId && !d.IsDeleted);
                    if (document == null) continue;

                    // RAW field list
                    var rawFields = await _db.DocumentFieldRawValues
                        .Where(r => r.DocumentId == docId)
                        .Select(r => r.FieldId)
                        .Distinct()
                        .ToListAsync();

                    // VALIDATED field list
                    var validatedFields = await _db.DocumentValidations
                        .Where(v => v.DocumentId == docId && v.IsValidated)
                        .Select(v => v.FieldName)
                        .Distinct()
                        .ToListAsync();

                    // birleşik liste
                    var allNames = rawFields.Concat(validatedFields).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

                    var hiddenParents = GetHiddenParents(allNames);

                    var visibleRaw = rawFields.Where(n => !hiddenParents.Contains(n)).ToList();
                    var visibleValidated = validatedFields.Where(n => !hiddenParents.Contains(n)).ToList();

                    int total = visibleRaw.Count;
                    int valid = visibleValidated.Count;

                    // ---- Yeni Status Kuralları ----
                    if (total > 0 && valid >= total)
                        document.Status = "Validated";
                    else if (valid > 0)
                        document.Status = "InProgress";
                    else
                        document.Status = "Analyzed";

                    document.LastModifiedDate = DateTime.UtcNow;
                }

                await _db.SaveChangesAsync();

                return Json(new { success = true, message = "Bulk save completed and document status updated." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Bulk save failed", error = ex.Message });
            }
        }


        // Daha önce onaylanan alan kimlikleri (FieldId listesi)
        [HttpGet]
        public async Task<IActionResult> GetValidatedFields(int documentId)
        {
            var keys = await _db.DocumentFieldValues
                                .Where(x => x.DocumentId == documentId && (x.Confirmed || x.Value != null))
                                .Select(x => x.FieldId)
                                .ToListAsync();
            return Json(keys);
        }

        // Enter ile alan onayı (form-urlencoded: documentId, fields[])
        [HttpPost]
        public async Task<IActionResult> SaveValidatedFields(int documentId, [FromForm] List<string> fields)
        {
            var doc = await _db.Documents.FindAsync(documentId);
            if (doc == null) return BadRequest("Belge bulunamadı.");

            fields = fields?.Distinct().ToList() ?? new();

            // JSON olarak tut
            doc.ValidatedFieldsJson = System.Text.Json.JsonSerializer.Serialize(fields);
            doc.LastModifiedDate = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // Tümü onaylandığında belgeyi Validated’a çek
        [HttpPost]
        public async Task<IActionResult> MarkDocumentAsValidated(int documentId)
        {
            var doc = await _db.Documents.FindAsync(documentId);
            if (doc == null) return Json(new { success = false });

            doc.Status = "Validated"; // Enum ise: DocumentStatus.Validated
            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        // ===================== GROUPED / TREELIST =====================

        [HttpGet]
        public async Task<IActionResult> GetAnalyzedDocumentsGrouped()
        {
            var list = await _db.Documents.Include(d => d.DocumentType)
                .Where(d => d.Status == "Analyzed" || d.Status == "Validated" || d.Status == "InProgress")
                .OrderByDescending(d => d.Id)
                .ToListAsync();

            var grouped = list
                .GroupBy(d => d.DocumentType?.Name ?? $"Type#{d.DocumentTypeId}")
                .ToDictionary(g => g.Key, g => g.Select(d => new
                {
                    id = d.Id,
                    fileName =  d.FileName,
                    status = d.Status
                }).ToList());

            return Json(grouped);
        }

        [HttpPost]
        public async Task<IActionResult> GetSelectedAnalyzedOrValidatedDocumentsGrouped([FromBody] List<int> ids)
        {
            ids ??= new List<int>();

            // Eski kısımdaki filtreler + order BY korunuyor
            var docs = await _db.Documents
                .Include(d => d.DocumentType)
                .Where(d =>
                    ids.Contains(d.Id) &&
                    (d.Status == "Analyzed" || d.Status == "Validated" || d.Status == "InProgress"))
                .OrderByDescending(d => d.Id)
                .ToListAsync();

            var result = new Dictionary<string, List<object>>();

            foreach (var doc in docs)
            {
                // Bu belgeye ait RAW alan isimleri
                var rawNames = await _db.DocumentFieldRawValues
                    .Where(r => r.DocumentId == doc.Id)
                    .Select(r => r.FieldId)
                    .Distinct()
                    .ToListAsync();

                // Bu belgeye ait VALİDATED alan isimleri
                var validatedNames = await _db.DocumentValidations
                    .Where(v => v.DocumentId == doc.Id && v.IsValidated)
                    .Select(v => v.FieldName)
                    .Distinct()
                    .ToListAsync();

                // Parent tespiti için tüm isimleri birleştir
                var allNames = rawNames
                    .Concat(validatedNames)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var hiddenParents = GetHiddenParentFields(allNames);

                // Sadece ekranda gösterdiğimiz (parent olmayan) field’lar
                var visibleRaw = rawNames
                    .Where(n => !hiddenParents.Contains(n))
                    .ToList();

                var visibleValidated = validatedNames
                    .Where(n => !hiddenParents.Contains(n))
                    .ToList();

                int totalFields = visibleRaw.Count;
                int validatedCount = visibleValidated.Count;

                // Eski grouping key aynen korunuyor:
                var groupKey =
                    doc.DocumentType?.Title ??
                    doc.DocumentType?.Name ??
                    $"Type#{doc.DocumentTypeId}";

                if (!result.TryGetValue(groupKey, out var list))
                {
                    list = new List<object>();
                    result[groupKey] = list;
                }

                list.Add(new
                {
                    id = doc.Id,
                    fileName = doc.FileName,
                    status = doc.Status,
                    validatedCount,
                    totalFields
                });
            }

            return Json(result);
        }



        // ===================== DELETE / EXPORT =====================

        [HttpPost]
        public async Task<IActionResult> SoftDeleteDocuments([FromBody] List<int> ids)
        {
            ids ??= new();
            var docs = await _db.Documents.Where(d => ids.Contains(d.Id)).ToListAsync();
            if (docs.Count == 0) return Json(new { success = false });

            foreach (var d in docs)
            {
                d.IsDeleted = true;
                d.LastModifiedDate = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> ExportDocumentsAsExcel([FromBody] List<int> documentIds)
        {
            if (documentIds == null || !documentIds.Any())
                return BadRequest("No documents selected for export.");

            // 1) Sadece Validated olanlar
            var validStatuses = new[] { "Validated" };

            var documents = await _db.Documents
                .Include(d => d.DocumentType)
                .Where(d => documentIds.Contains(d.Id) && validStatuses.Contains(d.Status))
                .ToListAsync();

            if (!documents.Any())
                return BadRequest("No valid status found among the selected documents.");

            // 2) Bu belgelerdeki ham alanları çek (hepsi)
            var rawFieldsAll = await _db.DocumentFieldRawValues
                .Where(f => documentIds.Contains(f.DocumentId))
                .OrderBy(f => f.CreatedAt)           // ilk oluşan alanlar önce gelsin
                .ToListAsync();

            if (!rawFieldsAll.Any())
                return BadRequest("No fields found for the selected documents.");

            // ---- Parent/child detay mantığı: parent'ı gizle ----
            // Ör: recipient_details  +  recipient_details_0_xxx ==> recipient_details gösterilmesin

            string GetBaseName(string fieldName)
            {
                // recipient_details_0_recipient_name  -> base = recipient_details
                var m = Regex.Match(fieldName, @"^(?<base>.+?)_(\d+)_");
                return m.Success ? m.Groups["base"].Value : fieldName;
            }

            var allFieldNames = rawFieldsAll
                .Select(f => f.FieldId)
                .Distinct()
                .ToList();

            var groupedByBase = allFieldNames.GroupBy(fn => GetBaseName(fn));
            var toHide = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var group in groupedByBase)
            {
                var baseName = group.Key;

                // Bu base için child var mı? (recipient_details_0_xxx gibi)
                bool hasExpandedChild = allFieldNames.Any(k =>
                    !k.Equals(baseName, StringComparison.OrdinalIgnoreCase) &&
                    Regex.IsMatch(k, "^" + Regex.Escape(baseName) + @"_\d+_"));

                // Hem ana field (recipient_details) hem de child'lar varsa, ana'yı gizle
                if (hasExpandedChild &&
                    group.Any(k => k.Equals(baseName, StringComparison.OrdinalIgnoreCase)))
                {
                    toHide.Add(baseName);
                }
            }

            // 3) Excel’de kullanılacak alan listesi:
            //    - Parent'lar hariç
            //    - İlk oluştuğu sıraya göre (CreatedAt)
            var fieldNames = rawFieldsAll
                .Select(f => f.FieldId)
                .Where(fn => !toHide.Contains(fn))  // gizlenecek parent'lar filtrelendi
                .Distinct()
                .ToList();

            if (!fieldNames.Any())
                return BadRequest("No visible fields found for the selected documents.");

            // 4) Excel oluştur
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet("Export");

            // Başlıklar
            ws.Cell(1, 1).Value = "Document Name";
            ws.Cell(1, 2).Value = "Document Type";

            for (int i = 0; i < fieldNames.Count; i++)
            {
                ws.Cell(1, i + 3).Value = fieldNames[i];
            }

            var headerRange = ws.Range(1, 1, 1, 2 + fieldNames.Count);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.LightGray;
            headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            headerRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            headerRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            int row = 2;

            // 5) Satırlar
            foreach (var doc in documents)
            {
                ws.Cell(row, 1).Value = doc.FileName;
                ws.Cell(row, 2).Value = doc.DocumentType?.Name ?? "";

                var validatedValues = await _db.DocumentValidations
                    .Where(v => v.DocumentId == doc.Id && v.IsValidated == true)
                    .ToDictionaryAsync(v => v.FieldName, v => v.Value);

                // Bu dokümana ait raw field'lar (parent zaten fieldNames’den atıldı)
                var docRawValues = rawFieldsAll
                    .Where(r => r.DocumentId == doc.Id)
                    .ToDictionary(r => r.FieldId, r => r.RawValue);

                for (int i = 0; i < fieldNames.Count; i++)
                {
                    string fieldName = fieldNames[i];
                    string value = validatedValues.ContainsKey(fieldName)
                        ? validatedValues[fieldName]      // Öncelik validasyon
                        : docRawValues.ContainsKey(fieldName)
                            ? docRawValues[fieldName]     // Yoksa raw
                            : "";

                    ws.Cell(row, i + 3).Value = value;
                }

                row++;
            }

            ws.Columns().AdjustToContents();

            var tableRange = ws.Range(1, 1, row - 1, 2 + fieldNames.Count);
            tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;

            var fileName = $"Export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx";

            // 6) Export log (daha önce düzeltip çalıştırdığımız versiyon)
            try
            {
                var currentUserId = HttpContext.Session.GetInt32("UserId");
                var currentUserName =
                    HttpContext.Session.GetString("FullName")
                    ?? HttpContext.Session.GetString("Username")
                    ?? "System";

                if (currentUserId != null)
                {
                    var path = $"/exports/{fileName}";
                    if (path.Length > 200)
                        path = path.Substring(0, 200);

                    var exportLogs = documents.Select(doc => new ExportLog
                    {
                        DocumentId = doc.Id,
                        ExportType = "Excel",
                        ExportedBy = currentUserId.Value,
                        ExportedUser = currentUserName,
                        ExportedAt = DateTime.UtcNow,
                        ExportPath = path,
                        UserId = currentUserId.Value
                    }).ToList();

                    _db.ExportLogs.AddRange(exportLogs);
                    await _db.SaveChangesAsync();
                }
                else
                {
                    _logger.LogWarning("ExportDocumentsAsExcel: UserId not found in session, skipping ExportLog.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while saving ExportLogs for export {FileName}", fileName);
            }

            // 7) Excel dönüşü
            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName
            );
        }



        [HttpGet]
        public async Task<IActionResult> GetDashboardStats()
        {
            // Toplam döküman sayısı
            var totalDocuments = await _db.Documents.CountAsync();

            // Status bazlı dağılım
            var statusCounts = await _db.Documents
                .GroupBy(d => d.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();

            // Kullanıcı bazlı validasyon sayıları
            var validationCounts = await _db.DocumentValidations
                .GroupBy(v => v.ValidatedBy)
                .Select(g => new
                {
                    Username = _db.Users
                                  .Where(u => u.Id == g.Key)
                                  .Select(u => u.FullName)
                                  .FirstOrDefault(),
                    Count = g.Count()
                })
                .ToListAsync();

            // Son 30 günde eklenen dökümanlar
            var last30Days = DateTime.UtcNow.AddDays(-30);

            var dailyDocuments =  _db.Documents
                .Where(d => !d.IsDeleted && d.CreatedDate >= last30Days)
                .AsEnumerable() // <-- EF'den verileri çektikten sonra formatlama yapılır
                .GroupBy(d => d.CreatedDate.Date)
                .Select(g => new
                {
                    Date = g.Key.ToString("yyyy-MM-dd"), // Artık memory'de çalışıyor
                    Count = g.Count()
                })
                .OrderBy(g => g.Date)
                .ToList();


            return Json(new
            {
                totalDocuments,
                statusCounts,
                validationCounts,
                dailyDocuments
            });
        }


        // Render the tab page
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> ExportedDocuments()
        {
            // Document types for filter
            ViewBag.DocumentTypes = await _db.DocumentTypes
                .OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name })
                .ToListAsync();

            return View(); // Views/Document/ExportedDocuments.cshtml
        }

        // Data provider (partial HTML or JSON). Here: partial HTML for simplicity
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LoadExportedDocuments([FromForm] ExportedDocsFilter filter)
        {
            // örnek: ExportLog + Documents + DocumentType tablolarına göre uyarla
            var query = from e in _db.ExportLogs.AsNoTracking()
                        join d in _db.Documents.AsNoTracking() on e.DocumentId equals d.Id
                        join t in _db.DocumentTypes.AsNoTracking() on d.DocumentTypeId equals t.Id
                        where e.IsDeleted == false // soft delete ise
                        select new ExportedDocumentRow
                        {
                            Id = e.Id,
                            DocumentName = d.FileName  ,
                            DocumentTypeName = t.Name,
                            DocumentTypeId = t.Id,
                            PageCount = d.PageCount,
                            ExportedAt = e.ExportedAt,         // kendi kolonuna göre ayarla
                            ExportStatus = e.ExportStatus           // string veya enum -> string
                        };

            if (filter.From.HasValue) query = query.Where(x => x.ExportedAt >= filter.From.Value);
            if (filter.To.HasValue) query = query.Where(x => x.ExportedAt < filter.To.Value.AddDays(1));
            if (filter.DocumentTypeId.HasValue) query = query.Where(x => x.DocumentTypeId == filter.DocumentTypeId);
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var s = filter.Search.Trim();
                query = query.Where(x => x.DocumentName.Contains(s));
            }

            var total = await query.CountAsync();
            var rows = await query
                .OrderByDescending(x => x.ExportedAt)
                .Skip((filter.Page - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync();

            ViewBag.Total = total;
            ViewBag.Page = filter.Page;
            ViewBag.PageSize = filter.PageSize;

            return PartialView("_ExportedDocumentsGrid", rows);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReExport([FromBody] List<int> exportLogIds)
        {
            if (exportLogIds == null || exportLogIds.Count == 0)
                return Json(new { success = false, message = "Please select at least one row." });

            var documentIds = await _db.ExportLogs
                .Where(x => exportLogIds.Contains(x.Id))
                .Select(x => x.DocumentId)
                .Distinct()
                .ToListAsync();

            if (!documentIds.Any())
                return Json(new { success = false, message = "No related documents found." });

            var (bytes, exportedDocs) = await GenerateExcelForDocumentsAsync(documentIds);

             
            // 🧾 Dosya adı (örneğin ReExport_20251029_örnek2.xlsx)
            string firstDocName = exportedDocs.FirstOrDefault()?.FileName ?? "Documents";
            firstDocName = Path.GetFileNameWithoutExtension(firstDocName);
            firstDocName = new string(firstDocName.Take(30).ToArray()); // kısalt

            string safeName = firstDocName;
            foreach (var c in Path.GetInvalidFileNameChars())
                safeName = safeName.Replace(c, '_');

            string fileName = $"ReExport_{DateTime.UtcNow:yyyyMMdd}_{safeName}.xlsx";

            // ⚙️ Log kaydı (değiştirme yok)
            var currentUserId = HttpContext.Session.GetInt32("UserId") ?? 0;
            var currentUserName = HttpContext.Session.GetString("FullName") ?? "admin";
            var exportLogs = exportedDocs.Select(doc => new ExportLog
            {
                DocumentId = doc.Id,
                ExportType = "Excel",
                ExportedUser = currentUserName ,
                ExportedBy = currentUserId,
                ExportedAt = DateTime.UtcNow,
                ExportPath = $"/exports/{fileName}",
                UserId = currentUserId
            }).ToList();

            _db.ExportLogs.AddRange(exportLogs);
            await _db.SaveChangesAsync();
 
            Response.Headers.Remove("Content-Disposition");

            var utf8Bytes = System.Text.Encoding.UTF8.GetBytes(fileName);
            var base64FileName = Convert.ToBase64String(utf8Bytes);

  
            Response.Headers.Append("Content-Disposition",
                $"attachment; filename=\"ReExport.xlsx\"; " +
                $"filename*=UTF-8''{Uri.EscapeDataString(fileName)}; " +
                $"filename=\"=?utf-8?B?{base64FileName}?=\"");

            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        }



        private async Task<(byte[] Bytes, List<Document> ExportedDocs)> GenerateExcelForDocumentsAsync(List<int> documentIds)
        {
            var validStatuses = new[] { "Validated" };

            var documents = await _db.Documents
                .Include(d => d.DocumentType)
                .Where(d => documentIds.Contains(d.Id) && validStatuses.Contains(d.Status))
                .ToListAsync();

            if (!documents.Any())
                throw new InvalidOperationException("No valid documents found.");

            var fieldNames = await _db.DocumentFieldRawValues
                .Where(f => documentIds.Contains(f.DocumentId))
                .Select(f => f.FieldId)
                .Distinct()
                .OrderBy(f => f)
                .ToListAsync();

            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet("Export");

            ws.Cell(1, 1).Value = "Document Name";
            ws.Cell(1, 2).Value = "Document Type";

            for (int i = 0; i < fieldNames.Count; i++)
                ws.Cell(1, i + 3).Value = fieldNames[i];

            int row = 2;
            foreach (var doc in documents)
            {
                ws.Cell(row, 1).Value = doc.FileName;
                ws.Cell(row, 2).Value = doc.DocumentType?.Name ?? "";

                var validatedValues = await _db.DocumentValidations
                    .Where(v => v.DocumentId == doc.Id && v.IsValidated)
                    .ToDictionaryAsync(v => v.FieldName, v => v.Value);

                var rawValues = await _db.DocumentFieldRawValues
                    .Where(r => r.DocumentId == doc.Id)
                    .ToDictionaryAsync(r => r.FieldId, r => r.RawValue);

                for (int i = 0; i < fieldNames.Count; i++)
                {
                    string fieldName = fieldNames[i];
                    string value = validatedValues.ContainsKey(fieldName)
                        ? validatedValues[fieldName]
                        : rawValues.ContainsKey(fieldName) ? rawValues[fieldName] : "";
                    ws.Cell(row, i + 3).Value = value;
                }
                row++;
            }

            ws.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;

            return (stream.ToArray(), documents);
        }


        // Bulk Delete (soft delete)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteExported([FromBody] List<int> ids)
        {
            if (ids == null || ids.Count == 0)
                return Json(new { success = false, message = "Please select at least one item." });

            var items = await _db.ExportLogs.Where(e => ids.Contains(e.Id)).ToListAsync();
            foreach (var it in items) it.IsDeleted = true; // soft delete
            await _db.SaveChangesAsync();

            return Json(new { success = true, message = "Selected items deleted." });
        }


        // recipient_details_0_recipient_name -> base = recipient_details
        private static string GetBaseName(string fieldName)
        {
            if (string.IsNullOrWhiteSpace(fieldName))
                return fieldName;

            var m = Regex.Match(fieldName, @"^(?<base>.+?)_(\d+)_");
            if (m.Success)
                return m.Groups["base"].Value;

            return fieldName;
        }

        private static HashSet<string> GetHiddenParentFields(IEnumerable<string> fieldNames)
        {
            var names = fieldNames
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var grouped = names.GroupBy(n => GetBaseName(n), StringComparer.OrdinalIgnoreCase);

            var toHide = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var group in grouped)
            {
                var baseName = group.Key;

                // Bu base için child var mı? (recipient_details_0_...)
                bool hasExpandedChild = group.Any(n =>
                    !n.Equals(baseName, StringComparison.OrdinalIgnoreCase) &&
                    Regex.IsMatch(n, "^" + Regex.Escape(baseName) + @"_\d+_"));

                // Hem base hem child varsa -> base'i gizle
                if (hasExpandedChild && group.Any(n => n.Equals(baseName, StringComparison.OrdinalIgnoreCase)))
                {
                    toHide.Add(baseName);
                }
            }

            return toHide;
        }
        private async Task UpdateDocumentStatusFromValidationAsync(int documentId)
        {
            var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == documentId);
            if (doc == null) return;

            // RAW field isimleri
            var rawNames = await _db.DocumentFieldRawValues
                .Where(r => r.DocumentId == documentId)
                .Select(r => r.FieldId)
                .Distinct()
                .ToListAsync();

            // VALIDATED field isimleri
            var validatedNames = await _db.DocumentValidations
                .Where(v => v.DocumentId == documentId && v.IsValidated)
                .Select(v => v.FieldName)
                .Distinct()
                .ToListAsync();

            // Parent/child filtresi
            var allNames = rawNames
                .Concat(validatedNames)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var hiddenParents = GetHiddenParentFields(allNames);

            var visibleRaw = rawNames
                .Where(n => !hiddenParents.Contains(n))
                .ToList();

            var visibleValidated = validatedNames
                .Where(n => !hiddenParents.Contains(n))
                .ToList();

            int totalFields = visibleRaw.Count;
            int validatedCount = visibleValidated.Count;

            // ---- Status kuralı ----
            if (totalFields > 0 && validatedCount >= totalFields)
            {
                doc.Status = "Validated";
            }
            else if (validatedCount > 0)
            {
                doc.Status = "InProgress";
            }
            else
            {
                // Hiç validated yoksa analiz edilmiş ama işlenmemiş say
                // İstersen mevcut statüyü koru:
                if (doc.Status == "Validated")
                    doc.Status = "Analyzed";
            }

            doc.LastModifiedDate = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using ValidusWeb.Data;
using ValidusWeb.Models;

namespace ValidusWeb.Controllers
{
    [Route("webhook/intellivus")]
    public class WebhookController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IConfiguration _cfg;

        public WebhookController(ApplicationDbContext db, IConfiguration cfg)
        {
            _db = db;
            _cfg = cfg;
        }

        // POST /webhook/intellivus/notify
        [HttpPost("notify")]
        public async Task<IActionResult> Notify([FromBody] object payload)
        {
            // --- 0) Ham JSON
            var raw = payload?.ToString() ?? "{}";

            // --- 1) Parse
            JObject j;
            try { j = JObject.Parse(raw); }
            catch { return BadRequest("Invalid JSON"); }

            // Çeşitli yerlerde olabilecek alanlar
            string? token = j["_token"]?.ToString() ?? j["token"]?.ToString();
            string? status = j["Status"]?.ToString() ?? j["status"]?.ToString();
            string? externalId =
                j["DocumentId"]?.ToString() ??
                j["documentId"]?.ToString() ??
                j["ExternalDocumentId"]?.ToString() ??
                j.SelectToken("Response.DocumentId")?.ToString();

            // Opsiyonel: IntellivusDocTypeID gelebilir
            string? ivDocTypeId =
                j["IntellivusDocTypeID"]?.ToString() ??
                j["DocTypeId"]?.ToString() ??
                j["documentType"]?.ToString();

            // Güvenlik: shared token kontrolü (opsiyonel)
            var expectedToken = _cfg["Intellivus:Token"];
            if (!string.IsNullOrWhiteSpace(expectedToken))
            {
                if (string.IsNullOrWhiteSpace(token) || !string.Equals(token, expectedToken, StringComparison.Ordinal))
                    return Unauthorized(); // token yok/yanlış
            }

            if (string.IsNullOrWhiteSpace(externalId))
                return BadRequest("DocumentId (external) not found in payload.");

            // --- 2) İlgili Document’i bul
            // Birincil eşleşme: ExternalDocumentId
            var doc = await _db.Documents
                .Include(d => d.DocumentType)
                .FirstOrDefaultAsync(d => d.ExternalDocumentId == externalId);

            // Fallback: bazı sistemler bizde ExternalDocumentId set edilmeden webhook gönderir.
            // Böyle bir durumda DocType + FileHash gibi farklı bir eşleşme senaryosu belirlenebilir.
            // Şimdilik sadece ExternalDocumentId ile ilerliyoruz.
            if (doc == null)
            {
                // Eğer ilk kez geliyorsa ve elimizde yoksa, externalId'yi
                // henüz "SentToApiTime" yakınındaki dokümanlara set etmeyi deneyebilirsin.
                // Bu block'u yorumda bırakıyorum; tasarım kararı gerektirir.
                return NotFound($"Document with ExternalDocumentId='{externalId}' not found.");
            }

            // --- 3) Doc’u güncelle
            doc.ApiResultJson = raw;                  // ham cevabı sakla
            if (!string.IsNullOrWhiteSpace(status))   // "Analyzed", "Completed", "Failed" vb.
                doc.Status = status;
            doc.LastModifiedDate = DateTime.UtcNow;

            // (İsteğe bağlı) Ayrı bir alanda da saklamak istersen:
            if (string.IsNullOrEmpty(doc.IntellivusJsonResult))
                doc.IntellivusJsonResult = raw;

            // DocType doğrulama (geldiyse)
            if (!string.IsNullOrWhiteSpace(ivDocTypeId) && doc.DocumentType != null)
            {
                // Uyuşmazlık varsa loglamak isteyebilirsin; şimdilik yalnızca not düşelim.
                if (!string.Equals(doc.DocumentType.IntellivusDocTypeID, ivDocTypeId, StringComparison.OrdinalIgnoreCase))
                {
                    // mismatch: doc.DocumentType.IntellivusDocTypeID vs ivDocTypeId
                }
            }

            // --- 4) Field'ları upsert et (varsa)
            // Payload şablonu farklı olabilir:
            //  - kökte "fields" : { "TCKN": "123", ... }
            //  - "Response.fields"
            var fieldsNode = j["fields"] ?? j["Fields"] ?? j.SelectToken("Response.fields") ?? j.SelectToken("Response.Fields");

            if (fieldsNode is JObject fieldsObj)
            {
                foreach (var prop in fieldsObj.Properties())
                {
                    var fieldId = prop.Name;
                    var value = prop.Value?.ToString();

                    // Upsert: (DocumentId, FieldId) benzersiz
                    var existing = await _db.DocumentFieldValues
                        .FirstOrDefaultAsync(f => f.DocumentId == doc.Id && f.FieldId == fieldId);

                    if (existing == null)
                    {
                        _db.DocumentFieldValues.Add(new DocumentFieldValue
                        {
                            DocumentId = doc.Id,
                            FieldId = fieldId,
                            Value = value,
                            Confirmed = false,
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                    else
                    {
                        existing.Value = value;
                        // Confirmed'ı kullanıcı Enter ile işaretliyorsa burada dokunmuyoruz
                    }
                }
            }

            await _db.SaveChangesAsync();
            return Ok(new { ok = true });
        }
    }
}

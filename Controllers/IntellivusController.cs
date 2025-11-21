using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using System.Text;
using ValidusWeb.Data;
using ValidusWeb.Hubs;           // <-- SignalR hub
using ValidusWeb.Models;         // Document, DocumentFieldValues vs.
using System.Text.Json;
using System.Xml;
namespace ValidusWeb.Controllers
{
    [ApiController]
    [Route("Intellivus")] // mevcut entegrasyonunu bozmasın diye bırakıyoruz
    public class IntellivusController : ControllerBase
    {
        private readonly ILogger<IntellivusController> _logger;
        private readonly IConfiguration _config;
        private readonly ApplicationDbContext _db;   
        private readonly IHttpClientFactory _http;
        private readonly IHubContext<DocumentHub> _hub;

        public IntellivusController(
            ILogger<IntellivusController> logger,
            IConfiguration config,
            ApplicationDbContext db,                 
            IHttpClientFactory http,
            IHubContext<DocumentHub> hub)
        {
            _logger = logger;
            _config = config;
            _db = db;
            _http = http;
            _hub = hub;
        }

        /// <summary>
        /// Intellivus analiz tamamlandığında POST eder.
        /// Her iki route'u da kabul ediyoruz:
        ///   - POST /Intellivus/Notify
        ///   - POST /api/intellivus/notify
        /// </summary>
        [HttpPost("Notify")]
        [HttpPost("/api/intellivus/notify")]
        public async Task<IActionResult> Notify([FromBody] JObject payload)
        {
            try
            {
               

                // Payload'tan olası alan adları
                var docIdFromPayload =
                    payload.Value<string>("_documentId")
                    ?? payload.Value<string>("DocumentId")
                    ?? payload.Value<string>("documentId");

                var statusFromPayload =
                    payload.Value<string>("_status")
                    ?? payload.Value<string>("Status")
                    ?? payload.Value<string>("status");

                if (string.IsNullOrWhiteSpace(docIdFromPayload))
                    return Ok(new { received = true, matched = false, reason = "No document id in payload." });

                // Bizdeki dokümanı eşle: IntellivusDocumentId / ExternalDocumentId / (son çare) local Id
                var doc = await _db.Documents
                    .FirstOrDefaultAsync(d =>
                        d.IntellivusDocTypeID == docIdFromPayload ||
                        d.ExternalDocumentId == docIdFromPayload);

                if (doc == null && int.TryParse(docIdFromPayload, out var localId))
                    doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == localId);

                if (doc == null)
                    return Ok(new { received = true, matched = false });

                // Vendor bazen "received/known" gibi erken sinyal atabiliyor.
                // Status'a bakmaksızın sonucu çekmeyi deniyoruz.
                var idToQuery = doc.IntellivusDocTypeID
                                ?? doc.ExternalDocumentId
                                ?? docIdFromPayload;

                var (raw, ok) = await FetchResultAsync(idToQuery);
                if (!ok)
                {
                    _logger.LogWarning("GetDocumentResult failed for {id}", idToQuery);
                    return Ok(new { received = true, matched = true, fetched = false });
                }

                await PersistResultAsync(doc, raw);

                // Statüyü güncelle
                doc.Status = "Analyzed"; 
                doc.LastModifiedDate = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                await _hub.Clients.Group("document-list")
                .SendAsync("DocumentUpdated", new { documentId = doc.Id, status = doc.Status, updatedAtUtc = DateTime.UtcNow });

                // SignalR: sadece ilgili kullanıcı grubuna yayın
                await _hub.Clients.Group($"user:{doc.UserId}")
                    .SendAsync("DocumentUpdated", new { documentId = doc.Id, status = doc.Status });

                return Ok(new { received = true, matched = true, fetched = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Notify failed.");
                // Vendor tarafını üzmemek için 200 dönmeye devam ediyoruz:
                return Ok(new { received = true, error = true, message = ex.Message });
            }
        }

       

        // --------------------------
        // Private Helpers
        // --------------------------

        private async Task<(string raw, bool ok)> FetchResultAsync(string documentId)
        {
            try
            {
                using var httpClient = new HttpClient
                {
                    BaseAddress = new Uri("https://ai.paperwork.com.tr/IV/DocumentService/"),
                    Timeout = TimeSpan.FromSeconds(60)
                };
                var payload = new[]
            { 
                new { key = "_token", value = "9395dd91-c8ab-42c9-ab8f-f9b72bfc34a6" },             
                new { key = "_documentId", value = documentId } 
              };
                var jsonPayload = JsonSerializer.Serialize(payload);
                using var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
                using var resp = await httpClient.PostAsync("GetDocumentResult", content);
                if (!resp.IsSuccessStatusCode)
                    return (string.Empty, false);

                var raw = await resp.Content.ReadAsStringAsync();

                // Bazı durumlarda "Response" alanı stringleşmiş JSON gelebiliyor: normalize edelim
                try
                {
                    using var doc = JsonDocument.Parse(raw);
                    if (doc.RootElement.TryGetProperty("Response", out var respProp) &&
                        respProp.ValueKind == JsonValueKind.String)
                    {
                        var inner = respProp.GetString();
                        if (!string.IsNullOrWhiteSpace(inner))
                        {
                            using var innerDoc = JsonDocument.Parse(inner);
                            using var ms = new MemoryStream();
                            using (var writer = new Utf8JsonWriter(ms))
                            {
                                writer.WriteStartObject();
                                foreach (var prop in doc.RootElement.EnumerateObject())
                                {
                                    if (prop.NameEquals("Response"))
                                    {
                                        writer.WritePropertyName("Response");
                                        innerDoc.RootElement.WriteTo(writer);
                                    }
                                    else
                                    {
                                        prop.WriteTo(writer);
                                    }
                                }
                                writer.WriteEndObject();
                            }
                            raw = Encoding.UTF8.GetString(ms.ToArray());
                        }
                    }
                }
                catch
                {
                    // parse edilemezse ham metni döneriz
                }

                return (raw, true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "FetchResultAsync HTTP error.");
                return (string.Empty, false);
            }
        }

        private async Task PersistResultAsync(Document doc, string rawJson)
        {
            // 0) Ham JSON'u sakla
            doc.IntellivusJsonResult = rawJson;

            // 1) Response -> JsonObject[] (base64) çek
            var root = JObject.Parse(rawJson);
            var responseToken = root["Response"];
            if (responseToken == null) return;

            JObject? responseObj = responseToken.Type switch
            {
                JTokenType.Object => (JObject)responseToken,
                JTokenType.String => JObject.Parse(responseToken.ToString()),
                _ => null
            };
            if (responseObj == null) return;

            var jsonObjectArr = responseObj["JsonObject"] as JArray;
            if (jsonObjectArr == null || jsonObjectArr.Count == 0) return;

            // 2) Eski ham değerleri temizle
            var oldRaw = _db.DocumentFieldRawValues.Where(x => x.DocumentId == doc.Id);
            _db.DocumentFieldRawValues.RemoveRange(oldRaw);

            // 3) Her base64 girdiyi çöz ve 'response' altındaki alanları yaz
            foreach (var token in jsonObjectArr)
            {
                var b64 = token?.ToString();
                if (string.IsNullOrWhiteSpace(b64)) continue;

                try
                {
                    var bytes = Convert.FromBase64String(b64);
                    var innerJson = Encoding.UTF8.GetString(bytes);

                    var innerObj = JObject.Parse(innerJson);
                    var respObj = innerObj["response"] as JObject;
                    if (respObj == null) continue;

                    foreach (var prop in respObj.Properties())
                    {
                        var value = prop.Value;

                        // 3.a) Eğer scalar ise (string, number, bool, null) direkt yaz
                        if (value.Type is JTokenType.String
                                       or JTokenType.Integer
                                       or JTokenType.Float
                                       or JTokenType.Boolean
                                       or JTokenType.Null)
                        {
                            var scalar = value.Type switch
                            {
                                JTokenType.Null => "",
                                JTokenType.String => value.Value<string>() ?? "",
                                JTokenType.Boolean => value.Value<bool>() ? "true" : "false",
                                _ => value.ToString()
                            };

                            _db.DocumentFieldRawValues.Add(new DocumentFieldRawValue
                            {
                                DocumentId = doc.Id,
                                FieldId = prop.Name,
                                RawValue = scalar,
                                CreatedAt = DateTime.UtcNow
                            });

                            continue;
                        }

                        // 3.b) Eğer array ise (ör: recipient_details) hem parent'ı,
                        //     hem de child alanları flatten et
                        if (value is JArray arr && arr.Count > 0)
                        {
                            // Parent'ı JSON string olarak da kaydediyoruz (gerekirse)
                            _db.DocumentFieldRawValues.Add(new DocumentFieldRawValue
                            {
                                DocumentId = doc.Id,
                                FieldId = prop.Name,
                                RawValue = value.ToString((Newtonsoft.Json.Formatting)Formatting.None),
                                CreatedAt = DateTime.UtcNow
                            });

                            for (int i = 0; i < arr.Count; i++)
                            {
                                if (arr[i] is not JObject childObj) continue;

                                foreach (var childProp in childObj.Properties())
                                {
                                    string childVal = childProp.Value.Type switch
                                    {
                                        JTokenType.Null => "",
                                        JTokenType.String => childProp.Value.Value<string>() ?? "",
                                        JTokenType.Boolean => childProp.Value.Value<bool>() ? "true" : "false",
                                        JTokenType.Integer or JTokenType.Float => childProp.Value.ToString(),
                                        _ => childProp.Value.ToString()
                                    };

                                    var fieldId = $"{prop.Name}_{i}_{childProp.Name}";

                                    _db.DocumentFieldRawValues.Add(new DocumentFieldRawValue
                                    {
                                        DocumentId = doc.Id,
                                        FieldId = fieldId,
                                        RawValue = childVal,
                                        CreatedAt = DateTime.UtcNow
                                    });
                                }
                            }

                            continue;
                        }

                        // 3.c) Eğer tekil object ise (örn: Address { City, Country })
                        if (value is JObject objVal)
                        {
                            // Parent JSON
                            _db.DocumentFieldRawValues.Add(new DocumentFieldRawValue
                            {
                                DocumentId = doc.Id,
                                FieldId = prop.Name,
                                RawValue = value.ToString((Newtonsoft.Json.Formatting)Formatting.None),
                                CreatedAt = DateTime.UtcNow
                            });

                            foreach (var childProp in objVal.Properties())
                            {
                                string childVal = childProp.Value.Type switch
                                {
                                    JTokenType.Null => "",
                                    JTokenType.String => childProp.Value.Value<string>() ?? "",
                                    JTokenType.Boolean => childProp.Value.Value<bool>() ? "true" : "false",
                                    JTokenType.Integer or JTokenType.Float => childProp.Value.ToString(),
                                    _ => childProp.Value.ToString()
                                };

                                var fieldId = $"{prop.Name}_0_{childProp.Name}";

                                _db.DocumentFieldRawValues.Add(new DocumentFieldRawValue
                                {
                                    DocumentId = doc.Id,
                                    FieldId = fieldId,
                                    RawValue = childVal,
                                    CreatedAt = DateTime.UtcNow
                                });
                            }

                            continue;
                        }

                        // 3.d) Diğer tipler (fallback) -> stringle kaydet
                        _db.DocumentFieldRawValues.Add(new DocumentFieldRawValue
                        {
                            DocumentId = doc.Id,
                            FieldId = prop.Name,
                            RawValue = value.ToString((Newtonsoft.Json.Formatting)Formatting.None),
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "PersistResultAsync: invalid base64 / json skipped.");
                }
            }

            await _db.SaveChangesAsync();
        }



    }
}

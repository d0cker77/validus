using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using ValidusWeb.Data;
using ValidusWeb.Models;

public class IntellivusService
{
    private readonly ApplicationDbContext _db;
    private readonly HttpClient _httpClient;

    public IntellivusService(ApplicationDbContext db)
    {
        _db = db;
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri("https://ai.paperwork.com.tr/IV/DocumentService/")
        };
    }

    public async Task<object> GetDocumentResultFromIntellivus(string intellivusDocumentId, int localDocumentId)
    {
        var payload = new[]
        {
            new { key = "_token", value = "9395dd91-c8ab-42c9-ab8f-f9b72bfc34a6" },
            new { key = "_documentId", value = intellivusDocumentId }
        };

        string jsonPayload = JsonConvert.SerializeObject(payload);

        var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("GetDocumentResult", content);

        if (!response.IsSuccessStatusCode)
            return new { success = false, message = "GetDocumentResult request failed." };

        var resultString = await response.Content.ReadAsStringAsync();
        var root = JObject.Parse(resultString);

        if (root["Code"]?.ToObject<int>() != 200 || root["Status"]?.ToObject<bool>() != true)
            return new { success = false, message = root["Message"]?.ToString() ?? "Hata alındı." };

        var responseString = root["Response"]?.Value<string>();
        if (string.IsNullOrEmpty(responseString))
            return new { success = false, message = "Response field is empty or missing." };

        var responseJson = JObject.Parse(responseString);
        var jsonObjectArray = responseJson["JsonObject"] as JArray;

        if (jsonObjectArray == null || jsonObjectArray.Count == 0)
            return new { success = false, message = "JsonObject array is empty or missing." };

        // İlk elemanı al ve decode et
        var base64Encoded = jsonObjectArray[0]?.ToString();
        byte[] data = Convert.FromBase64String(base64Encoded);
        string decodedJson = Encoding.UTF8.GetString(data);

        JObject finalJson;
        try
        {
            finalJson = JObject.Parse(decodedJson);
        }
        catch (JsonReaderException ex)
        {
            return new { success = false, message = "Decoded JSON could not be parsed.", error = ex.Message, rawJson = decodedJson };
        }

        var responseData = finalJson["response"];

        // Veritabanına kaydet
        var document = _db.Documents.FirstOrDefault(d => d.Id == localDocumentId);
        if (document == null)
            return new { success = false, message = "Local document not found." };

        document.IntellivusJsonResult = resultString;
        document.Status = "Analyzed";
        _db.SaveChanges();

        SaveDocumentFieldRawValues(localDocumentId, responseData);

        return new { success = true, data = responseData };
    }

    private void SaveDocumentFieldRawValues(int documentId, JToken responseData)
    {
        foreach (var property in responseData.Children<JProperty>())
        {
            string fieldId = property.Name;
            string rawValue = property.Value.ToString();

            if (string.IsNullOrEmpty(fieldId) || string.IsNullOrEmpty(rawValue))
                continue;

            var newRecord = new DocumentFieldRawValue
            {
                DocumentId = documentId,
                FieldId = fieldId,
                RawValue = rawValue,
                CreatedAt = DateTime.UtcNow
            };

            _db.DocumentFieldRawValues.Add(newRecord);
        }

        _db.SaveChanges();
    }
}

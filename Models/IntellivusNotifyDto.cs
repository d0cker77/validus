using System.Text.Json.Serialization;

namespace ValidusWeb.Models
{
    public class IntellivusNotifyDto
    {

        [JsonPropertyName("_platform")]
        public string Platform { get; set; }

        [JsonPropertyName("_documentId")]
        public string DocumentId { get; set; }

        [JsonPropertyName("_status")]
        public string Status { get; set; }


        public DateTime? timestamp { get; set; }    // opsiyonel
    }
}

using System;

namespace ValidusWeb.Models
{
    // Intellivus tarafının webhook POST gövdesini temsil eder
    public class WebhookPayload
    {
        // SetNotifyService ile bildirdiğimiz parametreler
        public string? Token { get; set; }    // _token
        public string? Domain { get; set; }   // _domain
        public string? Method { get; set; }   // _method (notify)

        // İş parçacığı bilgileri
        public string? DocumentId { get; set; }   // Intellivus’ın döndürdüğü/ilettiği id (string olabilir)
        public string? DocumentType { get; set; } // Opsiyonel: tip adı
        public int? NumberOfPage { get; set; }    // Opsiyonel

        // Sonuç/durum alanları
        public string? Status { get; set; }       // ör. "Analyzed", "Completed", "Failed"
        public string? Message { get; set; }      // hata/açıklama mesajı varsa

        // Ham gövdeyi de saklayalım (ileride farklı alanlar gelirse parse edebiliriz)
        public string? RawJson { get; set; }

        // Sunucumuza ulaştığı zaman damgası
        public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    }
}

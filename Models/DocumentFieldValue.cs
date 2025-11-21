using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace ValidusWeb.Models
{
    public class DocumentFieldValue
    {
        public int Id { get; set; }

        // Bağlı olduğu Document
        [ForeignKey(nameof(Document))]
        public int DocumentId { get; set; }
        public Document Document { get; set; }

        // Alan kimliği (DocumentTypeFieldsGen.FieldId veya AI’dan gelen FieldId)
        public string FieldId { get; set; } = string.Empty;

        // Alanın değeri (AI’dan gelen veya kullanıcı onayladığı)
        public string? Value { get; set; }

        // Onaylandı mı (Validation modalında ENTER ile)
        public bool Confirmed { get; set; } = false;

        // Zaman damgaları
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

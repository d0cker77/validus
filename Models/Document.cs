using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ValidusWeb.Models
{
    public class Document
    {
        [Key]
        public int Id { get; set; }
        public int? UserId { get; set; }
        public int DocumentTypeId { get; set; }
        [NotMapped]
        public string Username { get; set; }

        public string FileName { get; set; } = string.Empty;
        public string? Barcode { get; set; }

        public int PageCount { get; set; }

        // Uploaded / Sent / Analyzed / Validated vb.
        public string Status { get; set; } = "Uploaded";

        // PDF/TIF içeriği base64
        public string Base64Content { get; set; } = string.Empty;

        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? LastModifiedDate { get; set; }

        public bool IsDeleted { get; set; } = false;

        // Servisten gelen ham sonuçlar (opsiyonel alanlar)
        public string? ApiResultJson { get; set; }
        public DateTime? SentToApiTime { get; set; }
        public int? DocumentFieldValueId { get; set; }

        // Dış sistem (Intellivus) id’si
        public string? ExternalDocumentId { get; set; }

        // Eski projedeki adlar
        public string? IntellivusJsonResult { get; set; }
        public string? IntellivusDocTypeID { get; set; }

        // UI’da onaylanan alanlar (JSON array/string)
        public string? ValidatedFieldsJson { get; set; }

        // İçerik hash (örn. SHA256)
        public string? FileHash { get; set; }

        // İsteğe bağlı navigations
        public ICollection<DocumentFieldRawValue> DocumentFieldRawValues { get; set; }
        public DocumentType? DocumentType { get; set; }
        public User? User { get; set; }
    }
}

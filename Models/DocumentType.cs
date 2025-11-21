using System;
using System.ComponentModel.DataAnnotations;

namespace ValidusWeb.Models
{
    public class DocumentType
    {
        [Key]
        public int Id { get; set; }

        // nvarchar(MAX) ama biz yine de null bırakmayalım
        [Required]
        public string Name { get; set; } = string.Empty;

        [Required]
        public string Language { get; set; } = "tr";

        // Admin ekranında JSON olarak tanımladığın alanlar (opsiyonel)
        public string? FieldsDefinition { get; set; }

        public bool IsActive { get; set; } = true;

        [Required]
        public string CreatedBy { get; set; } = "system";

        [Required]
        public DateTime CreatedTime { get; set; } = DateTime.UtcNow;

        // Intellivus tarafındaki doküman türü kimliği (zorunlu)
        [Required]
        public string IntellivusDocTypeID { get; set; } = string.Empty;

        // Opsiyonel başlık
        public string? Title { get; set; }
    }
}

using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ValidusWeb.Models
{
    public class DocumentTypeFieldsGen
    {
        [Key]
        public int Id { get; set; }

        // Hangi DocumentType’a ait olduğunu belirtir
        [Required]
        public int DocumentTypeId { get; set; }
        public DocumentType DocumentType { get; set; }

        // Sistem tarafından otomatik üretilen benzersiz kimlik (FieldId)
        [Required]
        [MaxLength(50)]
        public string FieldId { get; set; } = Guid.NewGuid().ToString("N");

        // Adminin girdiği alan adı
        [Required]
        [MaxLength(200)]
        public string FieldName { get; set; }

        // Alan zorunlu mu?
        public bool IsRequired { get; set; } = false;

        // Alan tipi (text, number, date vs. ileride işlemek için)
        [MaxLength(50)]
        public string? FieldType { get; set; } = "text";

        // Sıralama desteği
        public int Order { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

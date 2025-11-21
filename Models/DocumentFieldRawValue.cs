using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ValidusWeb.Models
{
    [Table("DocumentFieldRawValues")]
    public class DocumentFieldRawValue
    {
        [Key]
        public int Id { get; set; }  // Primary key

        [Required]
        public int DocumentId { get; set; }  // FK -> Documents tablosu

        [Required]
        public string FieldId { get; set; }  // Intellivus'tan gelen alanın ID'si

        [Required]
        public string RawValue { get; set; } // Intellivus'tan gelen değeri

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation property
        public virtual Document Document { get; set; }
    }
}


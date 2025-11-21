using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ValidusWeb.Models
{
    [Table("DocumentValidations")]
    public class DocumentValidation
    {
        [Key]
        public int Id { get; set; }

        // Belge ilişkisi
        [Required]
        public int DocumentId { get; set; }
        public virtual Document Document { get; set; }

        // Alan bilgileri
        [Required]
        public string FieldName { get; set; }  // AI'den gelen alan adı

        [Required]
        public string Value { get; set; }      // Kullanıcının onayladığı değer

        // Validasyon durumu
        [Required]
        public bool IsValidated { get; set; } = false;

        // Onaylayan kullanıcı
        public int? ValidatedBy { get; set; }
        [ForeignKey("ValidatedBy")]
        public virtual User ValidatedByUser { get; set; }

        public DateTime? ValidationDate { get; set; }

        // Belgeyi yükleyen kullanıcı (Opsiyonel)
        public int? UserId { get; set; }
        [ForeignKey("UserId")]
        public virtual User UploadedByUser { get; set; }
    }
}

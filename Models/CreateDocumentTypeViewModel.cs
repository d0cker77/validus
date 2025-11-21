using System;
using System.ComponentModel.DataAnnotations;

namespace ValidusWeb.Models
{
    public class CreateDocumentTypeViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Name is required.")]
        [MaxLength(200, ErrorMessage = "Name cannot exceed 200 characters.")]
        public string Name { get; set; } = string.Empty;

        public string? Language { get; set; }              // <- nullable
        public string? FieldsDefinition { get; set; }
        public bool IsActive { get; set; } = true;

        public string? CreatedBy { get; set; }             // <- nullable
        public DateTime CreatedTime { get; set; } = DateTime.UtcNow;

        [Required(ErrorMessage = "Intellivus Document Type ID is required.")]
        [MaxLength(100, ErrorMessage = "IntellivusDocTypeID cannot exceed 100 characters.")]
        public string IntellivusDocTypeID { get; set; } = string.Empty;

        public string? Title { get; set; }                 // <- nullable
        public List<DocumentType> DocumentTypeList { get; set; } = new();
    }

}

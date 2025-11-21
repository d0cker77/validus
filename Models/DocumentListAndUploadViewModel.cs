using System.Collections.Generic;
using ValidusWeb.Models;

namespace ValidusWeb.Models
{
    public class DocumentListAndUploadViewModel
    {
        // Grid’de gösterilen belgeler
        public List<Document> Documents { get; set; } = new();

        // Dropdown için DocumentType’lar
        public List<DocumentType> DocumentTypes { get; set; } = new();

        // Modalda JSON’dan çözülen alanların listelenmesi için
        public List<ValidatableFieldViewModel> Fields { get; set; } = new();

        // Yükleme sırasında kullanılacak geçici alanlar
        public string? SelectedDocumentTypeId { get; set; }
        public string? UploadFileName { get; set; }
        public int NumberOfPages { get; set; }

        // UI tarafında işaretleme / filtreleme için
        public List<int> SelectedDocumentIds { get; set; } = new();
    }
}

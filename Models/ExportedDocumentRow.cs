namespace ValidusWeb.Models
{
    public class ExportedDocumentRow
    {
        public int Id { get; set; }                 // ExportLog.Id (veya Documents.Id)
        public string DocumentName { get; set; }
        public string DocumentTypeName { get; set; }
        public int? DocumentTypeId { get; set; }
        public int? PageCount { get; set; }
        public DateTime ExportedAt { get; set; }
        public string ExportStatus { get; set; }    // e.g., Completed / Failed / Pending
    }
}

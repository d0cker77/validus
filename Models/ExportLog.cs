namespace ValidusWeb.Models
{
    public class ExportLog
    {
        public int Id { get; set; }
        public int DocumentId { get; set; }
        public string ExportType { get; set; }
        public string ExportedUser { get; set; }
        public int ExportedBy { get; set; }
        public DateTime ExportedAt { get; set; }
        public string ExportPath { get; set; }
        public int? UserId { get; set; }
        // Yeni alanlar:
        public string ExportStatus { get; set; } = "Completed";
        public bool IsDeleted { get; set; } = false;

        // Navigation
        public Document Document { get; set; }
    }

}

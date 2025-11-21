namespace ValidusWeb.Models
{
    public class ExportedDocsFilter
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int? DocumentTypeId { get; set; }
        public string Search { get; set; } // optional quick search
        public int Page { get; set; } = 1; // optional pagination
        public int PageSize { get; set; } = 20;
    }
}

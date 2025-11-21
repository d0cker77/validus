namespace ValidusWeb.Models
{
    public class DocumentEditViewModel
    {
        public int Id { get; set; }
        public int DocumentTypeId { get; set; }
        public string FileName { get; set; } = "";
        public string? Description { get; set; }
    }
}

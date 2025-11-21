namespace ValidusWeb.Models
{
    public class FieldChangeDto
    {
        public int DocumentId { get; set; }
        public string FieldName { get; set; }
        public string Value { get; set; }
        public bool Validate { get; set; }
    }
}

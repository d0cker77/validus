using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ValidusWeb.Models
{
    // /Document/SaveValidatedFields endpoint’i için basit payload
    public class SaveValidatedFieldsRequest
    {
        [Required]
        public int DocumentId { get; set; }

        // Onaylanan alan kimlikleri (FieldId veya alan adı)
        public List<string> Fields { get; set; } = new();
    }
}

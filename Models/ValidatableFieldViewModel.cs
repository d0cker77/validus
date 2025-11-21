namespace ValidusWeb.Models
{
    // AI’dan gelen ve validasyon ekranında gösterilen tek bir alanı temsil eder
    public class ValidatableFieldViewModel
    {
        // Alanın teknik kimliği (AI/Intellivus'tan gelen key ya da DocumentTypeField.FieldId)
        public string FieldId { get; set; } = string.Empty;

        // UI'da gösterilecek etiket (alan adı). Boşsa FieldId gösterilebilir.
        public string DisplayName { get; set; } = string.Empty;

        // AI'dan/JSON'dan gelen değer
        public string? Value { get; set; }

        // ENTER ile onaylandı mı?
        public bool Confirmed { get; set; }

        // (Opsiyonel) AI güven skoru
        public double? Confidence { get; set; }

        // (Opsiyonel) UI'da gruplayabilmek için
        public string? Group { get; set; }

        // (Opsiyonel) Sıralama için
        public int Order { get; set; }
    }
}

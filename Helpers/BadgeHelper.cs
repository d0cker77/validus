namespace ValidusWeb.Helpers
{
    public static class BadgeHelper
    {
        public static string GetStatusBadgeClass(string status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return "badge badge-secondary";

            return status.ToLower() switch
            {
                "uploaded" => "badge badge-info",        // mavi
                "analyzed" => "badge badge-primary",     // koyu mavi
                "validated" => "badge badge-success",     // yeşil
                "failed" => "badge badge-danger",      // kırmızı
                "deleted" => "badge badge-dark",        // gri
                _ => "badge badge-light"        // default
            };
        }

        public static string GetStatusText(string status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return "Unknown";

            return status switch
            {
                "Uploaded" => "Yüklendi",
                "Analyzed" => "Analiz Edildi",
                "Validated" => "Doğrulandı",
                "Failed" => "Hatalı",
                "Deleted" => "Silindi",
                _ => status
            };
        }
    }
}

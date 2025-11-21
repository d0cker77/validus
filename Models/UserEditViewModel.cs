namespace ValidusWeb.Models
{

    public class UserEditViewModel
    {
        public int Id { get; set; }

        public string Username { get; set; }

        public string Email { get; set; }

        public string FullName { get; set; }

        public string Role { get; set; }

        public bool IsActive { get; set; }

        // Şifreyi opsiyonel olarak güncellemek için
        public string? Password { get; set; }
    }
}
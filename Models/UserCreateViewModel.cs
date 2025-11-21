using System.ComponentModel.DataAnnotations;

namespace ValidusWeb.Models
{
    public class UserCreateViewModel
    {
        [Required, StringLength(100)]
        public string Username { get; set; }

        [Required, EmailAddress]
        public string Email { get; set; }  // AppUser’da yoksa yine de form için tutuyoruz

        [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 6)]
        public string Password { get; set; }

        [Required]
        public string Role { get; set; } = "User";

        public bool IsActive { get; set; } 
    }
}

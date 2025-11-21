// ValidusWeb/Models/LoginViewModel.cs
using System.ComponentModel.DataAnnotations;

namespace ValidusWeb.Models
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Kullanıcı adı zorunludur.")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre zorunludur.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }

        // ZORUNLU DEĞİL: null olabilir
        public string? ReturnUrl { get; set; }
    }
}

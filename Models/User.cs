using System;
using System.ComponentModel.DataAnnotations;

namespace ValidusWeb.Models
{
    public class User
    {
        [Key] public int Id { get; set; }

        [Required] public string Username { get; set; } = string.Empty;
        [Required] public string PasswordHash { get; set; } = string.Empty;

        [Required] public string Email { get; set; } = string.Empty;
        [Required] public string FullName { get; set; } = string.Empty;

        [Required] public string Role { get; set; } = "User";

        [Required] public bool IsActive { get; set; } 

        [Required] public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        [Required] public bool IsAdmin { get; set; } = false;

        // Şifre sıfırlama artık User tablosunda tutuluyor
        public string? PasswordResetToken { get; set; }
        public DateTime? PasswordResetTokenExpires { get; set; }
    }
}

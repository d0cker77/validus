using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ValidusWeb.Models
{
    [NotMapped]
    public class PasswordResetToken
    {
        [Key]
        public int Id { get; set; }

        [Required]
 
        public User? Username { get; set; }

        [Required]
        public string Token { get; set; } = string.Empty;

        public DateTime Expiration { get; set; }
        public bool IsUsed { get; set; } = false;
    }
}

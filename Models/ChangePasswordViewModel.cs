namespace ValidusWeb.Models
{
    public class ChangePasswordViewModel
    {
        public string CurrentPassword { get; set; }  // dilersen UI’da gizleyebilirsin
        public string NewPassword { get; set; }
        public string ConfirmNewPassword { get; set; }
    }
}

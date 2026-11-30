using System.ComponentModel.DataAnnotations;

namespace Student_Management.ViewModels
{
    public class ProfileViewModel
    {
        [Required(ErrorMessage = "Display Name is required.")]
        [StringLength(100, ErrorMessage = "Display Name cannot exceed 100 characters.")]
        [Display(Name = "Display Name")]
        public string DisplayName { get; set; } = string.Empty;

        [Display(Name = "Email")]
        public string? Email { get; set; }
    }
}
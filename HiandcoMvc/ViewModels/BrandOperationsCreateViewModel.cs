using System.ComponentModel.DataAnnotations;

namespace HiandcoMvc.ViewModels;

public class BrandOperationsCreateViewModel
{
    [Required(ErrorMessage = "Brand name is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Brand name must be between 2 and 200 characters.")]
    [Display(Name = "Brand Name")]
    public string BrandName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Contact email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(200)]
    [Display(Name = "Contact Email")]
    public string ContactEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "First name is required.")]
    [StringLength(100)]
    [Display(Name = "First Name")]
    public string ContactFirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(100)]
    [Display(Name = "Last Name")]
    public string ContactLastName { get; set; } = string.Empty;
}

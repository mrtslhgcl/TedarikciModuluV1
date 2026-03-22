using System.ComponentModel.DataAnnotations;

namespace HiandcoMvc.ViewModels;

public class CreateUserViewModel
{
    [Required(ErrorMessage = "Kullanıcı adı gereklidir.")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "Kullanıcı adı 3-50 karakter olmalıdır.")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta gereklidir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre gereklidir.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az 6 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Rol seçimi gereklidir.")]
    public string Role { get; set; } = "User";
}

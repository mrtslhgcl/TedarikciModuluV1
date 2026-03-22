namespace HiandcoMvc.ViewModels;

using System.ComponentModel.DataAnnotations;

public class ProductEditViewModel : ProductCreateViewModel
{
    [Required]
    public int Id { get; set; }

    public int? TicimaxUrunKartiID { get; set; }
}

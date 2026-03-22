using HiandcoMvc.Models;

namespace HiandcoMvc.ViewModels;

public class BrandOperationsIndexViewModel
{
    public BrandOperationsCreateViewModel Form { get; set; } = new();
    public List<SupplierOnboardingRecord> Brands { get; set; } = [];
    public string? CurrentSortOrder { get; set; }
}

using HiandcoMvc.Models;

namespace HiandcoMvc.ViewModels;

public class BrandOperationsIndexViewModel
{
    public BrandOperationsCreateViewModel Form { get; set; } = new();
    public List<SupplierOnboardingRecord> RecentRecords { get; set; } = [];
}

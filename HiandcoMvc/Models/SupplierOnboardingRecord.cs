namespace HiandcoMvc.Models;

public class SupplierOnboardingRecord
{
    public int Id { get; set; }

    public string BrandName { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactFirstName { get; set; } = string.Empty;
    public string ContactLastName { get; set; } = string.Empty;

    public int? TicimaxBrandId { get; set; }
    public int? TicimaxSupplierId { get; set; }

    public int? LocalUserId { get; set; }
    public string LocalUserName { get; set; } = string.Empty;

    public string Status { get; set; } = "Pending";
    public string? ErrorMessage { get; set; }

    public int? CreatedByUserId { get; set; }
    public string? CreatedByUserName { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

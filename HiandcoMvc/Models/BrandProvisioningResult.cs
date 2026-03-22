namespace HiandcoMvc.Models;

public class BrandProvisioningResult
{
    public int OnboardingRecordId { get; set; }
    public string BrandName { get; set; } = string.Empty;
    public int TicimaxBrandId { get; set; }
    public int TicimaxSupplierId { get; set; }
    public int LocalUserId { get; set; }
    public string LocalUserName { get; set; } = string.Empty;
    public string TemporaryPassword { get; set; } = string.Empty;
}

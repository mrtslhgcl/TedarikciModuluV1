using HiandcoMvc.Models;

namespace HiandcoMvc.Services.BrandOperations;

public interface IBrandProvisioningService
{
    Task<BrandProvisioningResult> ProvisionAsync(
        BrandProvisioningRequest request,
        int? createdByUserId,
        string? createdByUserName,
        CancellationToken cancellationToken = default);
}

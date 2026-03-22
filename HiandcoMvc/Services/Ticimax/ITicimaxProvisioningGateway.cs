namespace HiandcoMvc.Services.Ticimax;

public interface ITicimaxProvisioningGateway
{
    Task<int> CreateBrandAsync(string brandName, CancellationToken cancellationToken = default);
    Task<int> CreateSupplierAsync(string supplierName, string? email, CancellationToken cancellationToken = default);
}

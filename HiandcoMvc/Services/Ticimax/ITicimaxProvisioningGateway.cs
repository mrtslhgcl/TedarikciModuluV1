using HiandcoMvc.Models;

namespace HiandcoMvc.Services.Ticimax;

public interface ITicimaxProvisioningGateway
{
    Task<int> CreateBrandAsync(string brandName, CancellationToken cancellationToken = default);
    Task<int> CreateSupplierAsync(string supplierName, string? email, CancellationToken cancellationToken = default);
    Task DeleteBrandAsync(int ticimaxBrandId, CancellationToken cancellationToken = default);
    Task DeleteSupplierAsync(int ticimaxSupplierId, CancellationToken cancellationToken = default);

    // Product / Catalog operations
    Task<List<TicimaxKategori>> GetKategoriListAsync(CancellationToken cancellationToken = default);
    Task<List<TicimaxVaryasyonGrup>> GetVaryasyonGrupListAsync(CancellationToken cancellationToken = default);
    Task<int> SaveProductAsync(string productXmlBody, CancellationToken cancellationToken = default);
    Task DeleteProductAsync(int ticimaxUrunKartiId, CancellationToken cancellationToken = default);

    Task<IEnumerable<System.Xml.Linq.XElement>> SelectUrunlerAsync(int? targetTedarikciId = null, CancellationToken cancellationToken = default);
}

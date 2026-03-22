using HiandcoMvc.Models;

namespace HiandcoMvc.Services.ProductOperations;

public interface IProductService
{
    Task<Product> CreateAsync(
        ProductCreateRequest request,
        int? createdByUserId,
        string? createdByUserName,
        CancellationToken cancellationToken = default);

    Task<Product> UpdateAsync(
        ProductUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(int productId, CancellationToken cancellationToken = default);
    Task<Product?> GetByIdAsync(int productId, CancellationToken cancellationToken = default);
    Task<int> GetCountAsync(string? searchTerm, int? tedarikciId, CancellationToken cancellationToken = default);
    Task<List<Product>> GetAllBySupplierAsync(int tedarikciId, string? sortOrder, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<List<Product>> GetAllAsync(string? sortOrder, string? searchTerm, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<int> SyncFromTicimaxAsync(string? userName, bool isAdmin, CancellationToken cancellationToken = default);
}

public class ProductCreateRequest
{
    public string UrunAdi { get; set; } = string.Empty;
    public string Aciklama { get; set; } = string.Empty;
    public int AnaKategoriID { get; set; }
    public string AnaKategoriAdi { get; set; } = string.Empty;
    public List<int> KategoriIDleri { get; set; } = [];
    public int MarkaID { get; set; }
    public int TedarikciID { get; set; }
    public List<string> ResimLinkleri { get; set; } = [];
    public string VaryasyonlarJson { get; set; } = "[]";
    public int? TicimaxUrunKartiID { get; set; }
}

public class ProductUpdateRequest : ProductCreateRequest
{
    public int Id { get; set; }
}

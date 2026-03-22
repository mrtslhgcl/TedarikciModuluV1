using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HiandcoMvc.Data;
using HiandcoMvc.Models;
using HiandcoMvc.Services.Ticimax;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HiandcoMvc.Services.ProductOperations;

public class ProductService : IProductService
{
    private static readonly XNamespace Tem = "http://tempuri.org/";
    private static readonly XNamespace Dat = "http://schemas.datacontract.org/2004/07/";
    private static readonly XNamespace Arr = "http://schemas.microsoft.com/2003/10/Serialization/Arrays";

    private readonly AppDbContext _dbContext;
    private readonly ITicimaxProvisioningGateway _gateway;
    private readonly TicimaxOptions _ticimaxOptions;
    private readonly ILogger<ProductService> _logger;

    public ProductService(
        AppDbContext dbContext,
        ITicimaxProvisioningGateway gateway,
        IOptions<TicimaxOptions> ticimaxOptions,
        ILogger<ProductService> logger)
    {
        _dbContext = dbContext;
        _gateway = gateway;
        _ticimaxOptions = ticimaxOptions.Value;
        _logger = logger;
    }

    public async Task<Product> CreateAsync(
        ProductCreateRequest request,
        int? createdByUserId,
        string? createdByUserName,
        CancellationToken cancellationToken = default)
    {
        var slug = await GenerateUniqueSlugAsync(request.UrunAdi, null, cancellationToken);

        var product = new Product
        {
            UrunAdi = request.UrunAdi.Trim(),
            Aciklama = request.Aciklama.Trim(),
            AnaKategoriID = request.AnaKategoriID,
            AnaKategoriAdi = request.AnaKategoriAdi,
            KategoriIDleri = JsonSerializer.Serialize(request.KategoriIDleri),
            MarkaID = request.MarkaID,
            TedarikciID = request.TedarikciID,
            Resimler = JsonSerializer.Serialize(request.ResimLinkleri),
            UrunSayfaAdresi = slug,
            VaryasyonlarJson = request.VaryasyonlarJson,
            Aktif = false, // her zaman pasif
            Status = "Pending",
            CreatedByUserId = createdByUserId,
            CreatedByUserName = createdByUserName,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _dbContext.Products.Add(product);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Try to send to Ticimax
        try
        {
            var soapXml = BuildSaveUrunXml(product);
            var ticimaxId = await _gateway.SaveProductAsync(soapXml, cancellationToken);

            product.TicimaxUrunKartiID = ticimaxId;
            product.Status = "Success";
            _logger.LogInformation("Product '{Name}' sent to Ticimax. TicimaxID={TicimaxId}", product.UrunAdi, ticimaxId);
        }
        catch (Exception ex)
        {
            product.Status = "Failed";
            product.ErrorMessage = ex.Message;
            _logger.LogError(ex, "Failed to send product '{Name}' to Ticimax.", product.UrunAdi);
        }

        product.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return product;
    }

    public async Task<Product> UpdateAsync(
        ProductUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var product = await _dbContext.Products.FindAsync([request.Id], cancellationToken)
            ?? throw new InvalidOperationException($"Ürün bulunamadı (ID: {request.Id}).");

        var slug = product.UrunAdi != request.UrunAdi.Trim()
            ? await GenerateUniqueSlugAsync(request.UrunAdi, request.Id, cancellationToken)
            : product.UrunSayfaAdresi;

        product.UrunAdi = request.UrunAdi.Trim();
        product.Aciklama = request.Aciklama.Trim();
        product.AnaKategoriID = request.AnaKategoriID;
        product.AnaKategoriAdi = request.AnaKategoriAdi;
        product.KategoriIDleri = JsonSerializer.Serialize(request.KategoriIDleri);
        product.MarkaID = request.MarkaID;
        product.TedarikciID = request.TedarikciID;
        product.Resimler = JsonSerializer.Serialize(request.ResimLinkleri);
        product.UrunSayfaAdresi = slug;
        product.VaryasyonlarJson = request.VaryasyonlarJson;
        product.Aktif = false; // her zaman pasif
        product.UpdatedAtUtc = DateTime.UtcNow;

        // Try to send to Ticimax
        try
        {
            var soapXml = BuildSaveUrunXml(product);
            var ticimaxId = await _gateway.SaveProductAsync(soapXml, cancellationToken);
            product.TicimaxUrunKartiID = ticimaxId;
            product.Status = "Success";
            product.ErrorMessage = null;
        }
        catch (Exception ex)
        {
            product.Status = "Failed";
            product.ErrorMessage = ex.Message;
            _logger.LogError(ex, "Failed to update product '{Name}' on Ticimax.", product.UrunAdi);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return product;
    }

    public async Task DeleteAsync(int productId, CancellationToken cancellationToken = default)
    {
        var product = await _dbContext.Products.FindAsync([productId], cancellationToken)
            ?? throw new InvalidOperationException($"Ürün bulunamadı (ID: {productId}).");

        // Try to delete from Ticimax if we have a Ticimax ID
        if (product.TicimaxUrunKartiID.HasValue && product.TicimaxUrunKartiID > 0)
        {
            try
            {
                await _gateway.DeleteProductAsync(product.TicimaxUrunKartiID.Value, cancellationToken);
                _logger.LogInformation("Product '{Name}' deleted from Ticimax.", product.UrunAdi);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to delete product '{Name}' from Ticimax.", product.UrunAdi);
                // Continue with local deletion even if Ticimax fails
            }
        }

        _dbContext.Products.Remove(product);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<Product?> GetByIdAsync(int productId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == productId, cancellationToken);
    }

    public async Task<List<Product>> GetAllBySupplierAsync(int tedarikciId, string? sortOrder, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Products.AsNoTracking().Where(x => x.TedarikciID == tedarikciId);
        return await ApplySortAndExecute(query, sortOrder, cancellationToken);
    }

    public async Task<List<Product>> GetAllAsync(string? sortOrder, string? searchTerm, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim().ToLower();
            query = query.Where(x => x.UrunAdi.ToLower().Contains(term));
        }

        return await ApplySortAndExecute(query, sortOrder, cancellationToken);
    }

    public async Task<int> GetCountAsync(string? searchTerm, int? tedarikciId, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Products.AsNoTracking();

        if (tedarikciId.HasValue)
            query = query.Where(p => p.TedarikciID == tedarikciId.Value);

        if (!string.IsNullOrWhiteSpace(searchTerm))
            query = query.Where(p => p.UrunAdi.Contains(searchTerm));

        return await query.CountAsync(cancellationToken);
    }

    public async Task<List<Product>> GetAllBySupplierAsync(int tedarikciId, string? sortOrder, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Products.AsNoTracking().Where(p => p.TedarikciID == tedarikciId);
        query = ApplySorting(query, sortOrder);
        
        return await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Product>> GetAllAsync(string? sortOrder, string? searchTerm, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(searchTerm))
            query = query.Where(p => p.UrunAdi.Contains(searchTerm));

        query = ApplySorting(query, sortOrder);

        return await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> SyncFromTicimaxAsync(string? userName, bool isAdmin, CancellationToken cancellationToken = default)
    {
        int? targetTedarikciId = null;

        if (!isAdmin)
        {
            if (string.IsNullOrWhiteSpace(userName)) return 0;
            var record = await _dbContext.SupplierOnboardingRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.LocalUserName == userName && x.Status == "Success", cancellationToken);
                
            if (record?.TicimaxSupplierId == null) return 0;
            targetTedarikciId = record.TicimaxSupplierId.Value;
        }

        var ticimaxUrunler = await _gateway.SelectUrunlerAsync(targetTedarikciId, cancellationToken);
        int syncedCount = 0;

        foreach (var el in ticimaxUrunler)
        {
            // Parse common properties
            var idEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "ID");
            var adEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "UrunAdi");
            var tedarikciEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "TedarikciID");
            
            if (idEl == null || adEl == null) continue;

            var ticimaxId = int.Parse(idEl.Value);
            var urunAdi = adEl.Value;
            var tedarikciId = tedarikciEl != null && !string.IsNullOrWhiteSpace(tedarikciEl.Value) ? int.Parse(tedarikciEl.Value) : 0;

            // Apply supplier filter
            if (targetTedarikciId.HasValue && tedarikciId != targetTedarikciId.Value)
                continue;

            // Check if exists locally
            var existing = await _dbContext.Products.FirstOrDefaultAsync(p => p.TicimaxUrunKartiID == ticimaxId, cancellationToken);
            
            // Build / Update fields
            var markaEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "MarkaID");
            var kategoriIdEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "AnaKategoriID");
            var kategoriAdiEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "AnaKategori"); // Ticimax often sends name in AnaKategori
            var slugEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "UrunSayfaAdresi");
            var aktifEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "Aktif");
            var aciklamaEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "Aciklama");

            // Parse Images
            var resimler = new List<string>();
            var resimlerEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "Resimler");
            if (resimlerEl != null)
            {
                foreach (var r in resimlerEl.Descendants().Where(x => x.Name.LocalName == "Resim" || x.Name.LocalName == "UrunResim"))
                {
                    var url = r.Value;
                    if (!string.IsNullOrWhiteSpace(url)) resimler.Add(url);
                }
            }

            // Parse Variations (Prices, Stock, Barcode)
            var varyasyonlar = new List<object>();
            var varyasyonlarEl = el.Elements().FirstOrDefault(x => x.Name.LocalName == "Varyasyonlar");
            if (varyasyonlarEl != null)
            {
                foreach (var v in varyasyonlarEl.Elements().Where(x => x.Name.LocalName == "Varyasyon"))
                {
                    var barcodeEl = v.Elements().FirstOrDefault(x => x.Name.LocalName == "Barkod");
                    var stockCodeEl = v.Elements().FirstOrDefault(x => x.Name.LocalName == "StokKodu");
                    var stockQtyEl = v.Elements().FirstOrDefault(x => x.Name.LocalName == "StokAdedi");
                    var priceEl = v.Elements().FirstOrDefault(x => x.Name.LocalName == "SatisFiyati");
                    var discPriceEl = v.Elements().FirstOrDefault(x => x.Name.LocalName == "IndirimliFiyat");
                    var kdvEl = v.Elements().FirstOrDefault(x => x.Name.LocalName == "KdvOrani");

                    // Parse Features (Attributes)
                    var ozellikler = new List<object>();
                    var ozelliklerEl = v.Elements().FirstOrDefault(x => x.Name.LocalName == "VaryasyonOzellikleri");
                    if (ozelliklerEl != null)
                    {
                        foreach (var oz in ozelliklerEl.Elements().Where(x => x.Name.LocalName == "VaryasyonOzellik"))
                        {
                            var gIdEl = oz.Elements().FirstOrDefault(x => x.Name.LocalName == "OzellikGrupID");
                            var gAdEl = oz.Elements().FirstOrDefault(x => x.Name.LocalName == "Tanim");
                            var dIdEl = oz.Elements().FirstOrDefault(x => x.Name.LocalName == "OzellikDegerID");
                            var dAdEl = oz.Elements().FirstOrDefault(x => x.Name.LocalName == "Deger");

                            ozellikler.Add(new
                            {
                                GrupId = int.TryParse(gIdEl?.Value, out var gid) ? gid : 0,
                                GrupTanim = gAdEl?.Value ?? "",
                                DegerId = int.TryParse(dIdEl?.Value, out var did) ? did : 0,
                                DegerTanim = dAdEl?.Value ?? ""
                            });
                        }
                    }

                    varyasyonlar.Add(new
                    {
                        Barkod = barcodeEl?.Value ?? "",
                        StokKodu = stockCodeEl?.Value ?? "",
                        StokAdedi = double.TryParse(stockQtyEl?.Value, out var sq) ? sq : 0,
                        SatisFiyati = decimal.TryParse(priceEl?.Value, out var sp) ? sp : 0,
                        IndirimliFiyati = decimal.TryParse(discPriceEl?.Value, out var dp) ? dp : 0,
                        KdvOrani = int.TryParse(kdvEl?.Value, out var ko) ? ko : 20,
                        Desi = 0,
                        OzelliklerJson = JsonSerializer.Serialize(ozellikler),
                        VaryasyonResimlerJson = "[]" // Could also parse VaryasyonResimler if present
                    });
                }
            }

            if (existing == null)
            {
                var newProduct = new Product
                {
                    UrunAdi = urunAdi ?? string.Empty,
                    Aciklama = aciklamaEl?.Value ?? "",
                    TicimaxUrunKartiID = ticimaxId,
                    TedarikciID = tedarikciId,
                    MarkaID = markaEl != null && !string.IsNullOrWhiteSpace(markaEl.Value) ? int.Parse(markaEl.Value) : 0,
                    AnaKategoriID = kategoriIdEl != null && !string.IsNullOrWhiteSpace(kategoriIdEl.Value) ? int.Parse(kategoriIdEl.Value) : 0,
                    AnaKategoriAdi = kategoriAdiEl?.Value ?? "",
                    Aktif = aktifEl != null && (aktifEl.Value.ToLower() == "true" || aktifEl.Value == "1"),
                    Status = "Success",
                    UrunSayfaAdresi = slugEl?.Value ?? await GenerateUniqueSlugAsync(urunAdi ?? "urun", null, cancellationToken),
                    Resimler = JsonSerializer.Serialize(resimler),
                    VaryasyonlarJson = JsonSerializer.Serialize(varyasyonlar),
                    CreatedAtUtc = DateTime.UtcNow,
                    UpdatedAtUtc = DateTime.UtcNow
                };
                _dbContext.Products.Add(newProduct);
                syncedCount++;
            }
            else
            {
                // Update existing product if needed
                existing.AnaKategoriAdi = kategoriAdiEl?.Value ?? existing.AnaKategoriAdi;
                existing.Resimler = JsonSerializer.Serialize(resimler);
                existing.VaryasyonlarJson = JsonSerializer.Serialize(varyasyonlar);
                existing.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return syncedCount;
    }

    private IQueryable<Product> ApplySorting(IQueryable<Product> query, string? sortOrder)
    {
        return sortOrder switch
        {
            "name_desc" => query.OrderByDescending(p => p.UrunAdi),
            "date_asc" => query.OrderBy(p => p.CreatedAtUtc),
            "date_desc" => query.OrderByDescending(p => p.CreatedAtUtc),
            _ => query.OrderBy(p => p.UrunAdi),
        };
    }

    // ─────────────────────── Private helpers ───────────────────────

    private static async Task<List<Product>> ApplySortAndExecute(
        IQueryable<Product> query, string? sortOrder, CancellationToken ct)
    {
        query = sortOrder switch
        {
            "name_asc" => query.OrderBy(x => x.UrunAdi),
            "name_desc" => query.OrderByDescending(x => x.UrunAdi),
            "date_asc" => query.OrderBy(x => x.CreatedAtUtc),
            "status_asc" => query.OrderBy(x => x.Status),
            "status_desc" => query.OrderByDescending(x => x.Status),
            _ => query.OrderByDescending(x => x.CreatedAtUtc) // default: newest first
        };

        return await query.ToListAsync(ct);
    }

    private async Task<string> GenerateUniqueSlugAsync(string urunAdi, int? excludeId, CancellationToken ct)
    {
        var baseSlug = Slugify(urunAdi);
        var slug = baseSlug;
        var counter = 2;

        while (true)
        {
            var exists = excludeId.HasValue
                ? await _dbContext.Products.AnyAsync(x => x.UrunSayfaAdresi == slug && x.Id != excludeId, ct)
                : await _dbContext.Products.AnyAsync(x => x.UrunSayfaAdresi == slug, ct);

            if (!exists) break;

            slug = $"{baseSlug}-{counter}";
            counter++;
        }

        return slug;
    }

    private static string Slugify(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "urun";

        // Turkish character replacements
        var sb = new StringBuilder(text.ToLowerInvariant());
        sb.Replace('ç', 'c').Replace('ğ', 'g').Replace('ı', 'i')
          .Replace('ö', 'o').Replace('ş', 's').Replace('ü', 'u')
          .Replace('Ç', 'c').Replace('Ğ', 'g').Replace('İ', 'i')
          .Replace('Ö', 'o').Replace('Ş', 's').Replace('Ü', 'u');

        var normalized = sb.ToString().Normalize(NormalizationForm.FormKD);
        var result = new StringBuilder();

        foreach (var c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                if (char.IsLetterOrDigit(c))
                    result.Append(c);
                else if (c == ' ' || c == '-')
                    result.Append('-');
            }
        }

        // Collapse multiple dashes and trim
        var slug = Regex.Replace(result.ToString(), @"-{2,}", "-").Trim('-');
        return string.IsNullOrEmpty(slug) ? "urun" : slug;
    }

    private string BuildSaveUrunXml(Product product)
    {
        var kategoriIds = JsonSerializer.Deserialize<List<int>>(product.KategoriIDleri) ?? [];
        var resimler = JsonSerializer.Deserialize<List<string>>(product.Resimler) ?? [];
        var varyasyonlar = JsonSerializer.Deserialize<List<JsonElement>>(product.VaryasyonlarJson) ?? [];

        // Build kategori ID elements
        var kategoriElements = new XElement(Dat + "Kategoriler",
            kategoriIds.Select(id => new XElement(Arr + "int", id)));

        // Build resim elements
        var resimElements = new XElement(Dat + "Resimler",
            resimler.Select(r => new XElement(Arr + "string", r)));

        // Build varyasyon elements
        var varyasyonXmlElements = new List<XElement>();
        var varyasyonIndex = 0;
        foreach (var v in varyasyonlar)
        {
            varyasyonIndex++;
            var tedarikciKodu = $"{product.TedarikciID}|{product.UrunSayfaAdresi}|{varyasyonIndex}";

            // Parse variation properties
            var ozellikElements = new XElement(Dat + "Ozellikler");
            if (v.TryGetProperty("OzelliklerJson", out var ozelliklerProp))
            {
                var ozellikler = JsonSerializer.Deserialize<List<JsonElement>>(ozelliklerProp.GetString() ?? "[]") ?? [];
                foreach (var oz in ozellikler)
                {
                    ozellikElements.Add(new XElement(Dat + "VaryasyonOzellik",
                        new XElement(Dat + "Tanim", oz.TryGetProperty("GrupTanim", out var gt) ? gt.GetString() : ""),
                        new XElement(Dat + "Deger", oz.TryGetProperty("DegerTanim", out var dt) ? dt.GetString() : "")));
                }
            }

            // Parse variation images
            var vResimElements = new XElement(Dat + "Resimler");
            if (v.TryGetProperty("VaryasyonResimlerJson", out var vResimProp))
            {
                var vResimler = JsonSerializer.Deserialize<List<string>>(vResimProp.GetString() ?? "[]") ?? [];
                foreach (var r in vResimler)
                    vResimElements.Add(new XElement(Arr + "string", r));
            }

            varyasyonXmlElements.Add(new XElement(Dat + "Varyasyon",
                new XElement(Dat + "ID", 0),
                new XElement(Dat + "Aktif", false), // pasif
                new XElement(Dat + "AlisFiyati", 0),
                new XElement(Dat + "Barkod", v.TryGetProperty("Barkod", out var barkod) ? barkod.GetString() : ""),
                new XElement(Dat + "Desi", v.TryGetProperty("Desi", out var desi) ? desi.GetDouble() : 0),
                new XElement(Dat + "KargoUcreti", 0),
                new XElement(Dat + "KdvDahil", true),
                new XElement(Dat + "KdvOrani", v.TryGetProperty("KdvOrani", out var kdv) ? kdv.GetInt32() : 20),
                ozellikElements,
                new XElement(Dat + "ParaBirimiID", 1), // TL
                vResimElements,
                new XElement(Dat + "SatisFiyati", v.TryGetProperty("SatisFiyati", out var sf) ? sf.GetDouble() : 0),
                new XElement(Dat + "StokAdedi", v.TryGetProperty("StokAdedi", out var sa) ? sa.GetInt32() : 0),
                new XElement(Dat + "StokKodu", v.TryGetProperty("StokKodu", out var sk) ? sk.GetString() : ""),
                new XElement(Dat + "IndirimliFiyati", v.TryGetProperty("IndirimliFiyati", out var inf) ? inf.GetDouble() : 0),
                new XElement(Dat + "TedarikciKodu", tedarikciKodu)));
        }

        var varyasyonlarElement = new XElement(Dat + "Varyasyonlar", varyasyonXmlElements);

        // Build UrunKarti
        var urunKartiElement = new XElement(Dat + "UrunKarti",
            new XElement(Dat + "ID", product.TicimaxUrunKartiID ?? 0),
            new XElement(Dat + "Aktif", false), // her zaman pasif
            new XElement(Dat + "UrunAdi", product.UrunAdi),
            new XElement(Dat + "Aciklama", product.Aciklama),
            new XElement(Dat + "AnaKategori", product.AnaKategoriAdi),
            new XElement(Dat + "AnaKategoriID", product.AnaKategoriID),
            kategoriElements,
            new XElement(Dat + "MarkaID", product.MarkaID),
            new XElement(Dat + "TedarikciID", product.TedarikciID),
            resimElements,
            new XElement(Dat + "SatisBirimi", "Adet"),
            new XElement(Dat + "UcretsizKargo", false),
            new XElement(Dat + "OnYazi", ""),
            new XElement(Dat + "SeoAnahtarKelime", ""),
            new XElement(Dat + "SeoSayfaAciklama", ""),
            new XElement(Dat + "SeoSayfaBaslik", product.UrunAdi),
            varyasyonlarElement,
            new XElement(Dat + "Vitrin", false),
            new XElement(Dat + "YeniUrun", false),
            new XElement(Dat + "AdwordsAciklama", ""),
            new XElement(Dat + "AdwordsKategori", ""),
            new XElement(Dat + "AdwordsTip", ""),
            new XElement(Dat + "AramaAnahtarKelime", product.UrunAdi),
            new XElement(Dat + "FBStoreGoster", false),
            new XElement(Dat + "FirsatUrunu", false),
            new XElement(Dat + "IndirimliFiyatOzellik", 0),
            new XElement(Dat + "MaksTaksitSayisi", 9),
            new XElement(Dat + "OzelAlan1", ""),
            new XElement(Dat + "OzelAlan2", ""),
            new XElement(Dat + "OzelAlan3", ""),
            new XElement(Dat + "OzelAlan4", ""),
            new XElement(Dat + "OzelAlan5", ""),
            new XElement(Dat + "SeoNoFollow", true),
            new XElement(Dat + "SeoNoIndex", true),
            new XElement(Dat + "TedarikciKodu", $"{product.TedarikciID}|{product.UrunSayfaAdresi}"),
            new XElement(Dat + "UrunSayfaAdresi", product.UrunSayfaAdresi),
            new XElement(Dat + "UyeAlimMax", 9999),
            new XElement(Dat + "UyeAlimMin", 1));

        var urunKartlariElement = new XElement(Dat + "urunKartlari",
            urunKartiElement);

        // Build UrunKartiAyar (all update flags true for new, relevant ones for update)
        var urunKartiAyar = new XElement(Dat + "urunKartiAyar",
            new XElement(Dat + "AciklamaGuncelle", true),
            new XElement(Dat + "AktifGuncelle", true),
            new XElement(Dat + "FBStoreGosterGuncelle", true),
            new XElement(Dat + "FirsatUrunuGuncelle", true),
            new XElement(Dat + "KategoriGuncelle", true),
            new XElement(Dat + "MaksTaksitSayisiGuncelle", true),
            new XElement(Dat + "MarkaGuncelle", true),
            new XElement(Dat + "OnYaziGuncelle", true),
            new XElement(Dat + "ParaPuanGuncelle", false),
            new XElement(Dat + "SatisBirimiGuncelle", true),
            new XElement(Dat + "SeoAnahtarKelimeGuncelle", true),
            new XElement(Dat + "SeoSayfaAciklamaGuncelle", true),
            new XElement(Dat + "SeoSayfaBaslikGuncelle", true),
            new XElement(Dat + "TedarikciGuncelle", true),
            new XElement(Dat + "UcretsizKargoGuncelle", true),
            new XElement(Dat + "UrunAdiGuncelle", true),
            new XElement(Dat + "UrunResimGuncelle", true),
            new XElement(Dat + "VitrinGuncelle", true),
            new XElement(Dat + "YeniUrunGuncelle", true),
            new XElement(Dat + "AdwordsAciklamaGuncelle", true),
            new XElement(Dat + "AdwordsKategoriGuncelle", true),
            new XElement(Dat + "AdwordsTipGuncelle", true),
            new XElement(Dat + "UserAgent", ""),
            new XElement(Dat + "AramaAnahtarKelimeGuncelle", true),
            new XElement(Dat + "AsortiGrupGuncelle", false),
            new XElement(Dat + "Base64Resim", false),
            new XElement(Dat + "EtiketGuncelle", false),
            new XElement(Dat + "KargoTipiGuncelle", false),
            new XElement(Dat + "OncekiKategoriEslestirmeleriniTemizle", false),
            new XElement(Dat + "OncekiResimleriSil", false),
            new XElement(Dat + "OzelAlan1Guncelle", true),
            new XElement(Dat + "OzelAlan2Guncelle", true),
            new XElement(Dat + "OzelAlan3Guncelle", true),
            new XElement(Dat + "OzelAlan4Guncelle", true),
            new XElement(Dat + "OzelAlan5Guncelle", true),
            new XElement(Dat + "ResimleriIndirme", true),
            new XElement(Dat + "ResimOlmayanlaraResimEkle", true),
            new XElement(Dat + "SeoNoFollowGuncelle", true),
            new XElement(Dat + "SeoNoIndexGuncelle", true),
            new XElement(Dat + "TahminiTeslimSuresiGuncelle", false),
            new XElement(Dat + "TedarikciKodunaGoreGuncelle", false),
            new XElement(Dat + "TeknikDetayGuncelle", false),
            new XElement(Dat + "UrunAdresiniElleOlustur", false),
            new XElement(Dat + "UyeAlimMaksGuncelle", true),
            new XElement(Dat + "UyeAlimMinGuncelle", true));

        // Build VaryasyonAyar
        var varyasyonAyar = new XElement(Dat + "urunVaryasyonAyar",
            new XElement(Dat + "AktifGuncelle", true),
            new XElement(Dat + "AlisFiyatiGuncelle", true),
            new XElement(Dat + "BarkodGuncelle", true),
            new XElement(Dat + "IndirimliFiyatiGuncelle", true),
            new XElement(Dat + "KargoUcretiGuncelle", true),
            new XElement(Dat + "KargoAgirligiGuncelle", true),
            new XElement(Dat + "ParaBirimiGuncelle", true),
            new XElement(Dat + "PiyasaFiyatiGuncelle", false),
            new XElement(Dat + "SatisFiyatiGuncelle", true),
            new XElement(Dat + "StokAdediGuncelle", true),
            new XElement(Dat + "UyeTipiFiyat1Guncelle", false),
            new XElement(Dat + "UyeTipiFiyat2Guncelle", false),
            new XElement(Dat + "UyeTipiFiyat3Guncelle", false),
            new XElement(Dat + "UyeTipiFiyat4Guncelle", false),
            new XElement(Dat + "UyeTipiFiyat5Guncelle", false),
            new XElement(Dat + "EksiStokAdediGuncelle", false),
            new XElement(Dat + "KdvDahilGuncelle", true),
            new XElement(Dat + "KdvOraniGuncelle", true),
            new XElement(Dat + "OncekiResimleriSil", false),
            new XElement(Dat + "ResimOlmayanlaraResimEkle", true),
            new XElement(Dat + "StokKoduGuncelle", true),
            new XElement(Dat + "UrunResimGuncelle", true));

        // Build the SaveUrun element
        var saveUrunElement = new XElement(Tem + "SaveUrun",
            new XElement(Tem + "uyeKodu", _ticimaxOptions.UyeKodu),
            urunKartlariElement,
            urunKartiAyar,
            varyasyonAyar);

        return saveUrunElement.ToString(SaveOptions.DisableFormatting);
    }
}

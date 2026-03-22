using System.Text.Json;
using HiandcoMvc.Data;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.Services.ProductOperations;
using HiandcoMvc.Services.Ticimax;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HiandcoMvc.ViewModels;

namespace HiandcoMvc.Controllers;

[Authorize(Policy = "Products.Manage")]
public class ProductOperationsController : Controller
{
    private readonly AppDbContext _dbContext;
    private readonly IProductService _productService;
    private readonly ITicimaxProvisioningGateway _gateway;
    private readonly IImageUploadService _imageUploadService;
    private readonly ILogger<ProductOperationsController> _logger;

    public ProductOperationsController(
        AppDbContext dbContext,
        IProductService productService,
        ITicimaxProvisioningGateway gateway,
        IImageUploadService imageUploadService,
        ILogger<ProductOperationsController> logger)
    {
        _dbContext = dbContext;
        _productService = productService;
        _gateway = gateway;
        _imageUploadService = imageUploadService;
        _logger = logger;
    }

    // ────────────────── Index (List) ──────────────────

    [HttpGet]
    public async Task<IActionResult> Index(
        string? sortOrder,
        string? searchTerm,
        int page = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var userName = User.Identity?.Name;
        var isAdmin = User.IsInRole(AppRoles.Admin);

        int totalItems;
        List<Product> products;

        if (isAdmin)
        {
            totalItems = await _productService.GetCountAsync(searchTerm, null, cancellationToken);
            products = await _productService.GetAllAsync(sortOrder, searchTerm, page, pageSize, cancellationToken);
        }
        else
        {
            var tedarikciId = await GetUserTedarikciIdAsync(userName, cancellationToken);
            if (tedarikciId.HasValue)
            {
                totalItems = await _productService.GetCountAsync(searchTerm, tedarikciId.Value, cancellationToken);
                products = await _productService.GetAllBySupplierAsync(tedarikciId.Value, sortOrder, page, pageSize, cancellationToken);
            }
            else
            {
                totalItems = 0;
                products = [];
            }
        }

        var viewModel = new ProductIndexViewModel
        {
            Products = products,
            CurrentSortOrder = sortOrder,
            SearchTerm = searchTerm,
            CurrentPage = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
        };

        return View(viewModel);
    }

    // ────────────────── Create ──────────────────

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        await LoadViewDataAsync(cancellationToken);
        return View(new ProductCreateViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        ProductCreateViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductCreateFailed;
            HttpContext.Items["AuditMessage"] = "Product create form validation failed.";

            await LoadViewDataAsync(cancellationToken);
            return View(model);
        }

        try
        {
            var userName = User.Identity?.Name;
            var userId = TryGetCurrentUserId();
            var (markaId, tedarikciId) = await ResolveMarkaTedarikciAsync(userName, cancellationToken);

            // resolve kategori adı
            var anaKategoriAdi = "";
            var kategoriler = await _gateway.GetKategoriListAsync(cancellationToken);
            var selectedKategori = kategoriler.FirstOrDefault(k => k.Id == model.AnaKategoriID);
            if (selectedKategori != null) anaKategoriAdi = selectedKategori.Tanim;

            var request = new ProductCreateRequest
            {
                UrunAdi = model.UrunAdi,
                Aciklama = model.Aciklama,
                AnaKategoriID = model.AnaKategoriID,
                AnaKategoriAdi = anaKategoriAdi,
                KategoriIDleri = model.KategoriIDleri,
                MarkaID = markaId,
                TedarikciID = tedarikciId,
                ResimLinkleri = JsonSerializer.Deserialize<List<string>>(model.ResimLinkleriJson ?? "[]") ?? [],
                VaryasyonlarJson = model.VaryasyonlarJson
            };

            var product = await _productService.CreateAsync(request, userId, userName, cancellationToken);

            if (product.Status == "Success")
                TempData["SuccessMessage"] = $"'{product.UrunAdi}' ürünü başarıyla oluşturuldu (Pasif). Ticimax ID: {product.TicimaxUrunKartiID}";
            else
                TempData["SuccessMessage"] = $"'{product.UrunAdi}' ürünü yerel DB'ye kaydedildi. Ticimax aktarımı başarısız: {product.ErrorMessage}";

            HttpContext.Items["AuditSuccess"] = true;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductCreated;
            HttpContext.Items["AuditMessage"] = $"Product created: {product.UrunAdi}, TicimaxID: {product.TicimaxUrunKartiID}, Status: {product.Status}";

            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);

            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductCreateFailed;
            HttpContext.Items["AuditMessage"] = $"Product create failed: {ex.Message}";

            await LoadViewDataAsync(cancellationToken);
            return View(model);
        }
    }

    // ────────────────── Edit ──────────────────

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var product = await _productService.GetByIdAsync(id, cancellationToken);
        if (product is null)
        {
            TempData["ErrorMessage"] = "Ürün bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        var model = new ProductEditViewModel
        {
            Id = product.Id,
            TicimaxUrunKartiID = product.TicimaxUrunKartiID,
            UrunAdi = product.UrunAdi,
            Aciklama = product.Aciklama,
            AnaKategoriID = product.AnaKategoriID,
            KategoriIDleri = JsonSerializer.Deserialize<List<int>>(product.KategoriIDleri) ?? [],
            ResimLinkleriJson = product.Resimler,
            VaryasyonlarJson = product.VaryasyonlarJson
        };

        await LoadViewDataAsync(cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        ProductEditViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductUpdateFailed;
            HttpContext.Items["AuditMessage"] = $"Product edit validation failed (ID: {model.Id}).";

            await LoadViewDataAsync(cancellationToken);
            return View(model);
        }

        try
        {
            var userName = User.Identity?.Name;
            var (markaId, tedarikciId) = await ResolveMarkaTedarikciAsync(userName, cancellationToken);

            var anaKategoriAdi = "";
            var kategoriler = await _gateway.GetKategoriListAsync(cancellationToken);
            var selectedKategori = kategoriler.FirstOrDefault(k => k.Id == model.AnaKategoriID);
            if (selectedKategori != null) anaKategoriAdi = selectedKategori.Tanim;

            var request = new ProductUpdateRequest
            {
                Id = model.Id,
                UrunAdi = model.UrunAdi,
                Aciklama = model.Aciklama,
                AnaKategoriID = model.AnaKategoriID,
                AnaKategoriAdi = anaKategoriAdi,
                KategoriIDleri = model.KategoriIDleri,
                MarkaID = markaId,
                TedarikciID = tedarikciId,
                ResimLinkleri = JsonSerializer.Deserialize<List<string>>(model.ResimLinkleriJson ?? "[]") ?? [],
                VaryasyonlarJson = model.VaryasyonlarJson
            };

            var product = await _productService.UpdateAsync(request, cancellationToken);

            TempData["SuccessMessage"] = product.Status == "Success"
                ? $"'{product.UrunAdi}' ürünü başarıyla güncellendi."
                : $"'{product.UrunAdi}' yerel güncellendi. Ticimax hatası: {product.ErrorMessage}";

            HttpContext.Items["AuditSuccess"] = true;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductUpdated;
            HttpContext.Items["AuditMessage"] = $"Product updated: {product.UrunAdi}, Status: {product.Status}";

            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);

            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductUpdateFailed;
            HttpContext.Items["AuditMessage"] = $"Product update failed (ID: {model.Id}): {ex.Message}";

            await LoadViewDataAsync(cancellationToken);
            return View(model);
        }
    }

    // ────────────────── Delete ──────────────────

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var product = await _productService.GetByIdAsync(id, cancellationToken);
        if (product is null)
        {
            TempData["ErrorMessage"] = "Ürün bulunamadı.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductDeleteFailed;
            HttpContext.Items["AuditMessage"] = $"Product delete failed: not found (ID: {id}).";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await _productService.DeleteAsync(id, cancellationToken);

            TempData["SuccessMessage"] = $"'{product.UrunAdi}' ürünü silindi.";
            HttpContext.Items["AuditSuccess"] = true;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductDeleted;
            HttpContext.Items["AuditMessage"] = $"Product deleted: {product.UrunAdi}, TicimaxID: {product.TicimaxUrunKartiID}";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"Ürün silinirken hata oluştu: {ex.Message}";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductDeleteFailed;
            HttpContext.Items["AuditMessage"] = $"Product delete failed: {product.UrunAdi}. Error: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    // ────────────────── Sync ──────────────────

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncProducts(CancellationToken cancellationToken)
    {
        var userName = User.Identity?.Name;
        var isAdmin = User.IsInRole(AppRoles.Admin);

        try
        {
            var syncedCount = await _productService.SyncFromTicimaxAsync(userName, isAdmin, cancellationToken);
            
            TempData["SuccessMessage"] = $"{syncedCount} yeni ürün Ticimax'ten başarıyla senkronize edildi.";
            
            HttpContext.Items["AuditSuccess"] = true;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductSynced;
            HttpContext.Items["AuditMessage"] = $"Products synced from Ticimax. Count: {syncedCount}";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"Ürünler senkronize edilirken hata oluştu: {ex.Message}";
            
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.ProductSyncFailed;
            HttpContext.Items["AuditMessage"] = $"Product sync failed: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    // ────────────────── Image Upload (AJAX) ──────────────────

    [HttpPost]
    public async Task<IActionResult> UploadImage(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return Json(new { success = false, message = "Dosya seçilmedi." });

        try
        {
            await using var stream = file.OpenReadStream();
            var url = await _imageUploadService.SaveImageAsync(stream, file.FileName, cancellationToken);
            return Json(new { success = true, url });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    // ────────────────── Helpers ──────────────────

    private int? TryGetCurrentUserId()
    {
        var userIdRaw = User.FindFirst("UserId")?.Value;
        return int.TryParse(userIdRaw, out var parsedUserId) ? parsedUserId : null;
    }

    private async Task<int?> GetUserTedarikciIdAsync(string? userName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userName)) return null;

        var record = await _dbContext.SupplierOnboardingRecords
            .AsNoTracking()
            .Where(x => x.LocalUserName == userName && x.Status == "Success")
            .FirstOrDefaultAsync(ct);

        return record?.TicimaxSupplierId;
    }

    private async Task<(int MarkaId, int TedarikciId)> ResolveMarkaTedarikciAsync(string? userName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userName))
            throw new InvalidOperationException("Kullanıcı adı bulunamadı.");

        // Admin check: if admin, use first brand for now
        var isAdmin = User.IsInRole(AppRoles.Admin);

        var record = isAdmin
            ? await _dbContext.SupplierOnboardingRecords
                .AsNoTracking()
                .Where(x => x.Status == "Success")
                .FirstOrDefaultAsync(ct)
            : await _dbContext.SupplierOnboardingRecords
                .AsNoTracking()
                .Where(x => x.LocalUserName == userName && x.Status == "Success")
                .FirstOrDefaultAsync(ct);

        if (record is null)
            throw new InvalidOperationException("Bu kullanıcıya ait marka/tedarikçi kaydı bulunamadı. Önce marka oluşturun.");

        return (record.TicimaxBrandId ?? 0, record.TicimaxSupplierId ?? 0);
    }

    private async Task LoadViewDataAsync(CancellationToken ct)
    {
        try
        {
            var kategoriler = await _gateway.GetKategoriListAsync(ct);
            ViewBag.Kategoriler = kategoriler.Where(k => k.Aktif).OrderBy(k => k.Tanim).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load categories from Ticimax.");
            ViewBag.Kategoriler = new List<TicimaxKategori>();
            ViewBag.KategoriError = "Kategoriler Ticimax'tan yüklenemedi: " + ex.Message;
        }

        try
        {
            var varyasyonGruplari = await _gateway.GetVaryasyonGrupListAsync(ct);
            ViewBag.VaryasyonGruplari = varyasyonGruplari;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load variation groups from Ticimax.");
            ViewBag.VaryasyonGruplari = new List<TicimaxVaryasyonGrup>();
            ViewBag.VaryasyonError = "Varyasyonlar Ticimax'tan yüklenemedi: " + ex.Message;
        }
    }
}

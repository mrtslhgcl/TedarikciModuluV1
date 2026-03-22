using HiandcoMvc.Data;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.Services.BrandOperations;
using HiandcoMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HiandcoMvc.Controllers;

[Authorize(Policy = "Brands.Manage")]
public class BrandOperationsController : Controller
{
    private readonly AppDbContext _dbContext;
    private readonly IBrandProvisioningService _brandProvisioningService;

    public BrandOperationsController(
        AppDbContext dbContext,
        IBrandProvisioningService brandProvisioningService)
    {
        _dbContext = dbContext;
        _brandProvisioningService = brandProvisioningService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken, string? sortOrder = null)
    {
        var viewModel = new BrandOperationsIndexViewModel
        {
            Form = new BrandOperationsCreateViewModel(),
            Brands = await LoadBrandsAsync(sortOrder, cancellationToken),
            CurrentSortOrder = sortOrder
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(
        BrandOperationsIndexViewModel viewModel,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.SupplierOnboardingFailed;
            HttpContext.Items["AuditMessage"] = "Brand operation form validation failed.";

            viewModel.Brands = await LoadBrandsAsync(null, cancellationToken);
            return View(viewModel);
        }

        try
        {
            var createdByUserId = TryGetCurrentUserId();
            var createdByUserName = User.Identity?.Name;

            var request = new BrandProvisioningRequest
            {
                BrandName = viewModel.Form.BrandName.Trim(),
                ContactEmail = viewModel.Form.ContactEmail.Trim(),
                ContactFirstName = viewModel.Form.ContactFirstName.Trim(),
                ContactLastName = viewModel.Form.ContactLastName.Trim()
            };

            var result = await _brandProvisioningService.ProvisionAsync(
                request,
                createdByUserId,
                createdByUserName,
                cancellationToken);

            TempData["SuccessMessage"] =
                $"Marka, tedarikçi ve lokal kullanıcı başarıyla oluşturuldu. " +
                $"Username: {result.LocalUserName} | Temporary Password: {result.TemporaryPassword}";

            HttpContext.Items["AuditSuccess"] = true;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.SupplierOnboardingSuccess;
            HttpContext.Items["AuditMessage"] =
                $"Brand provisioning completed. Brand: {result.BrandName}, " +
                $"TicimaxBrandId: {result.TicimaxBrandId}, " +
                $"TicimaxSupplierId: {result.TicimaxSupplierId}, " +
                $"LocalUserName: {result.LocalUserName}";

            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);

            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.SupplierOnboardingFailed;
            HttpContext.Items["AuditMessage"] =
                $"Brand provisioning failed. Brand: {viewModel.Form.BrandName}. Error: {ex.Message}";

            viewModel.Brands = await LoadBrandsAsync(null, cancellationToken);
            return View(viewModel);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var record = await _dbContext.SupplierOnboardingRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (record is null)
        {
            TempData["ErrorMessage"] = "Marka kaydı bulunamadı.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.BrandDeleteFailed;
            HttpContext.Items["AuditMessage"] = $"Marka silme başarısız. Kayıt bulunamadı (Id: {id}).";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await _brandProvisioningService.DeprovisionAsync(id, cancellationToken);

            TempData["SuccessMessage"] = $"'{record.BrandName}' markası, Ticimax kaydları ve lokal kullanıcısı başarıyla silindi.";
            HttpContext.Items["AuditSuccess"] = true;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.BrandDeleteSuccess;
            HttpContext.Items["AuditMessage"] =
                $"Brand deprovisioned. Brand: {record.BrandName}, " +
                $"TicimaxBrandId: {record.TicimaxBrandId}, " +
                $"TicimaxSupplierId: {record.TicimaxSupplierId}, " +
                $"LocalUser: {record.LocalUserName}";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"Marka silinirken hata oluştu: {ex.Message}";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.BrandDeleteFailed;
            HttpContext.Items["AuditMessage"] =
                $"Brand deprovision failed. Brand: {record.BrandName}. Error: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<List<SupplierOnboardingRecord>> LoadBrandsAsync(string? sortOrder, CancellationToken cancellationToken)
    {
        var query = _dbContext.SupplierOnboardingRecords
            .AsNoTracking()
            .Where(x => x.Status == "Success");

        query = sortOrder switch
        {
            "name_desc" => query.OrderByDescending(x => x.BrandName),
            "name_asc" => query.OrderBy(x => x.BrandName),
            "contact_desc" => query.OrderByDescending(x => x.ContactFirstName),
            "contact_asc" => query.OrderBy(x => x.ContactFirstName),
            "date_asc" => query.OrderBy(x => x.CreatedAtUtc),
            "date_desc" => query.OrderByDescending(x => x.CreatedAtUtc),
            _ => query.OrderByDescending(x => x.CreatedAtUtc), // Default: date_desc
        };

        return await query.ToListAsync(cancellationToken);
    }

    private int? TryGetCurrentUserId()
    {
        var userIdRaw = User.FindFirst("UserId")?.Value;
        return int.TryParse(userIdRaw, out var parsedUserId) ? parsedUserId : null;
    }
}

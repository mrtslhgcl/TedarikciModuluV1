using HiandcoMvc.Data;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.Services.BrandOperations;
using HiandcoMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HiandcoMvc.Controllers;

[Authorize(Policy = "AdminOnly")]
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
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var viewModel = new BrandOperationsIndexViewModel
        {
            Form = new BrandOperationsCreateViewModel(),
            RecentRecords = await LoadRecentRecordsAsync(cancellationToken)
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

            viewModel.RecentRecords = await LoadRecentRecordsAsync(cancellationToken);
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

            viewModel.RecentRecords = await LoadRecentRecordsAsync(cancellationToken);
            return View(viewModel);
        }
    }

    private async Task<List<SupplierOnboardingRecord>> LoadRecentRecordsAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.SupplierOnboardingRecords
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);
    }

    private int? TryGetCurrentUserId()
    {
        var userIdRaw = User.FindFirst("UserId")?.Value;
        return int.TryParse(userIdRaw, out var parsedUserId) ? parsedUserId : null;
    }
}

using HiandcoMvc.Data;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HiandcoMvc.Controllers;

[Authorize(Policy = "Permissions.Manage")]
public class AdminPermissionsController : Controller
{
    private readonly AppDbContext _dbContext;

    public AdminPermissionsController(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, int pageSize = 25, string? sortOrder = null)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 200) pageSize = 25;

        HttpContext.Items["AuditSuccess"] = true;
        // Get view logları atlandı
        HttpContext.Items["AuditMessage"] = "Admin yetki yönetimi ekranını görüntüledi.";

        var totalCount = await _dbContext.Permissions.CountAsync();

        var query = _dbContext.Permissions.AsNoTracking();

        query = sortOrder switch
        {
            "name_desc" => query.OrderByDescending(x => x.Name),
            "name_asc" => query.OrderBy(x => x.Name),
            "key_desc" => query.OrderByDescending(x => x.Key),
            "key_asc" => query.OrderBy(x => x.Key),
            "date_asc" => query.OrderBy(x => x.CreatedAtUtc),
            "date_desc" => query.OrderByDescending(x => x.CreatedAtUtc),
            _ => query.OrderBy(x => x.Key), // Default: key_asc
        };

        var permissions = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var mappings = await _dbContext.RolePermissions
            .AsNoTracking()
            .ToListAsync();

        var permissionList = permissions
            .Select(permission => new PermissionMatrixItemViewModel
            {
                Id = permission.Id,
                Key = permission.Key,
                Name = permission.Name,
                Description = permission.Description,
                CreatedAtUtc = permission.CreatedAtUtc,
                AdminAssigned = mappings.Any(x => x.PermissionId == permission.Id && x.Role == AppRoles.Admin),
                UserAssigned = mappings.Any(x => x.PermissionId == permission.Id && x.Role == AppRoles.User)
            })
            .ToList();

        var model = new AdminPermissionsPagedViewModel
        {
            Permissions = permissionList,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            CurrentSortOrder = sortOrder
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePermission(string key, string name, string? description)
    {
        key = (key ?? string.Empty).Trim();
        name = (name ?? string.Empty).Trim();
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(name))
        {
            TempData["ErrorMessage"] = "Yetki anahtarı ve adı zorunludur.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.PermissionOperationFailed;
            HttpContext.Items["AuditMessage"] = "Yetki ekleme başarısız. Key/Name boş gönderildi.";
            return RedirectToAction(nameof(Index));
        }

        var normalizedKey = key.ToUpperInvariant();
        var exists = await _dbContext.Permissions.AnyAsync(x => x.Key == normalizedKey);
        if (exists)
        {
            TempData["ErrorMessage"] = "Bu yetki anahtarı zaten tanımlı.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.PermissionOperationFailed;
            HttpContext.Items["AuditMessage"] = $"Yetki ekleme başarısız. Mevcut key: {normalizedKey}";
            return RedirectToAction(nameof(Index));
        }

        var permission = new Permission
        {
            Key = normalizedKey,
            Name = name,
            Description = description,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.Permissions.Add(permission);
        await _dbContext.SaveChangesAsync();

        _dbContext.RolePermissions.Add(new RolePermission
        {
            Role = AppRoles.Admin,
            PermissionId = permission.Id
        });
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{permission.Key} yetkisi oluşturuldu.";
        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.PermissionCreated;
        HttpContext.Items["AuditMessage"] = $"Yeni yetki eklendi: {permission.Key}";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePermission(int permissionId)
    {
        var permission = await _dbContext.Permissions.FirstOrDefaultAsync(x => x.Id == permissionId);
        if (permission is null)
        {
            TempData["ErrorMessage"] = "Yetki bulunamadı.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.PermissionOperationFailed;
            HttpContext.Items["AuditMessage"] = $"Yetki silme başarısız. PermissionId: {permissionId}";
            return RedirectToAction(nameof(Index));
        }

        var protectedPermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "USERS.MANAGE",
            "PERMISSIONS.MANAGE",
            "AUDIT.VIEW"
        };

        if (protectedPermissions.Contains(permission.Key))
        {
            TempData["ErrorMessage"] = "Sistem çekirdek yetkileri silinemez.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.PermissionOperationFailed;
            HttpContext.Items["AuditMessage"] = $"Korunan yetki silinmek istendi: {permission.Key}";
            return RedirectToAction(nameof(Index));
        }

        _dbContext.Permissions.Remove(permission);
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{permission.Key} yetkisi silindi.";
        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.PermissionDeleted;
        HttpContext.Items["AuditMessage"] = $"Yetki silindi: {permission.Key}";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePermissionRoles(int permissionId, bool adminAssigned, bool userAssigned)
    {
        var permission = await _dbContext.Permissions.FirstOrDefaultAsync(x => x.Id == permissionId);
        if (permission is null)
        {
            TempData["ErrorMessage"] = "Yetki bulunamadı.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.PermissionOperationFailed;
            HttpContext.Items["AuditMessage"] = $"Yetki-role güncelleme başarısız. PermissionId: {permissionId}";
            return RedirectToAction(nameof(Index));
        }

        await SetRolePermissionAsync(permissionId, AppRoles.Admin, adminAssigned);
        await SetRolePermissionAsync(permissionId, AppRoles.User, userAssigned);
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{permission.Key} yetki eşleşmeleri güncellendi.";
        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.PermissionUpdated;
        HttpContext.Items["AuditMessage"] = $"Yetki-role güncellendi: {permission.Key} (Admin: {adminAssigned}, User: {userAssigned})";

        return RedirectToAction(nameof(Index));
    }

    private async Task SetRolePermissionAsync(int permissionId, string role, bool shouldExist)
    {
        var mapping = await _dbContext.RolePermissions
            .FirstOrDefaultAsync(x => x.PermissionId == permissionId && x.Role == role);

        if (shouldExist && mapping is null)
        {
            _dbContext.RolePermissions.Add(new RolePermission
            {
                Role = role,
                PermissionId = permissionId
            });
            return;
        }

        if (!shouldExist && mapping is not null)
        {
            _dbContext.RolePermissions.Remove(mapping);
        }
    }
}

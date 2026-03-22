using HiandcoMvc.Data;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HiandcoMvc.Controllers;

[Authorize(Policy = "Users.Manage")]
public class AdminUsersController : Controller
{
    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher<AppUser> _passwordHasher;

    public AdminUsersController(AppDbContext dbContext, IPasswordHasher<AppUser> passwordHasher)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, int pageSize = 25, string? sortOrder = null)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 200) pageSize = 25;

        HttpContext.Items["AuditSuccess"] = true;
        // Sadece başarılı işlem loglanacak
        HttpContext.Items["AuditMessage"] = "Admin kullanıcı yönetimi ekranını görüntüledi.";

        var totalCount = await _dbContext.Users.CountAsync();

        var query = _dbContext.Users.AsNoTracking();

        query = sortOrder switch
        {
            "name_desc" => query.OrderByDescending(x => x.UserName),
            "name_asc" => query.OrderBy(x => x.UserName),
            "email_desc" => query.OrderByDescending(x => x.Email),
            "email_asc" => query.OrderBy(x => x.Email),
            "role_desc" => query.OrderByDescending(x => x.Role),
            "role_asc" => query.OrderBy(x => x.Role),
            "date_asc" => query.OrderBy(x => x.CreatedAtUtc),
            _ => query.OrderByDescending(x => x.CreatedAtUtc), // date_desc (default)
        };

        var users = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new AdminUserViewModel
            {
                Id = x.Id,
                UserName = x.UserName,
                Email = x.Email,
                Role = x.Role,
                CreatedAtUtc = x.CreatedAtUtc,
                LastLoginAtUtc = x.LastLoginAtUtc
            })
            .ToListAsync();

        var model = new AdminUsersPagedViewModel
        {
            Users = users,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            CurrentSortOrder = sortOrder
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateRole(int userId, string role)
    {
        var normalizedRole = (role ?? string.Empty).Trim();
        if (normalizedRole != AppRoles.Admin && normalizedRole != AppRoles.User)
        {
            TempData["ErrorMessage"] = "Geçersiz rol seçimi.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRoleChangeFailed;
            HttpContext.Items["AuditMessage"] = $"Rol değişimi başarısız. Geçersiz rol: {role}";
            return RedirectToAction(nameof(Index));
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(x => x.Id == userId);
        if (user is null)
        {
            TempData["ErrorMessage"] = "Kullanıcı bulunamadı.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRoleChangeFailed;
            HttpContext.Items["AuditMessage"] = $"Rol değişimi başarısız. Kullanıcı bulunamadı (Id: {userId}).";
            return RedirectToAction(nameof(Index));
        }

        var currentUserIdRaw = User.FindFirst("UserId")?.Value;
        var currentUserId = int.TryParse(currentUserIdRaw, out var parsedCurrentUserId) ? parsedCurrentUserId : (int?)null;

        if (currentUserId == user.Id && normalizedRole != AppRoles.Admin)
        {
            TempData["ErrorMessage"] = "Kendi admin yetkini kaldıramazsın.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRoleChangeFailed;
            HttpContext.Items["AuditMessage"] = $"Rol değişimi engellendi. Admin kendi rolünü düşürmek istedi: {user.UserName}";
            return RedirectToAction(nameof(Index));
        }

        if (user.Role == AppRoles.Admin && normalizedRole == AppRoles.User)
        {
            var adminCount = await _dbContext.Users.CountAsync(x => x.Role == AppRoles.Admin);
            if (adminCount <= 1)
            {
                TempData["ErrorMessage"] = "Sistemde en az bir admin kalmalıdır.";
                HttpContext.Items["AuditSuccess"] = false;
                HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRoleChangeFailed;
                HttpContext.Items["AuditMessage"] = $"Rol değişimi engellendi. Son admin düşürülemez: {user.UserName}";
                return RedirectToAction(nameof(Index));
            }
        }

        if (user.Role == normalizedRole)
        {
            TempData["InfoMessage"] = "Kullanıcının rolü zaten bu değerde.";
            HttpContext.Items["AuditSuccess"] = true;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRoleChanged;
            HttpContext.Items["AuditMessage"] = $"Rol değişikliği gerekmedi. Kullanıcı: {user.UserName}, Rol: {user.Role}";
            return RedirectToAction(nameof(Index));
        }

        var previousRole = user.Role;
        user.Role = normalizedRole;
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{user.UserName} kullanıcısının rolü {normalizedRole} olarak güncellendi.";
        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRoleChanged;
        HttpContext.Items["AuditMessage"] = $"Rol değiştirildi. Kullanıcı: {user.UserName}, {previousRole} -> {normalizedRole}";

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Create()
    {
        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.UserManagementViewed;
        HttpContext.Items["AuditMessage"] = "Admin kullanıcı oluşturma formunu açtı.";

        return View(new CreateUserViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserCreationFailed;
            HttpContext.Items["AuditMessage"] = "Geçersiz kullanıcı oluşturma formu gönderildi.";
            return View(model);
        }

        var normalizedRole = (model.Role ?? AppRoles.User).Trim();
        if (normalizedRole != AppRoles.Admin && normalizedRole != AppRoles.User)
        {
            ModelState.AddModelError(nameof(model.Role), "Geçersiz rol seçimi.");
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserCreationFailed;
            HttpContext.Items["AuditMessage"] = $"Geçersiz rol seçimi: {model.Role}";
            return View(model);
        }

        var usernameExists = await _dbContext.Users.AnyAsync(x => x.UserName == model.UserName);
        if (usernameExists)
        {
            ModelState.AddModelError(nameof(model.UserName), "Bu kullanıcı adı zaten kullanılıyor.");
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserCreationFailed;
            HttpContext.Items["AuditMessage"] = $"Kullanıcı adı zaten kullanımda: {model.UserName}";
            return View(model);
        }

        var emailExists = await _dbContext.Users.AnyAsync(x => x.Email == model.Email);
        if (emailExists)
        {
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta zaten kayıtlı.");
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserCreationFailed;
            HttpContext.Items["AuditMessage"] = $"E-posta zaten kullanımda: {model.Email}";
            return View(model);
        }

        var user = new AppUser
        {
            UserName = model.UserName,
            Email = model.Email,
            Role = normalizedRole,
            CreatedAtUtc = DateTime.UtcNow
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);

        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.UserCreated;
        HttpContext.Items["AuditMessage"] = $"Yeni kullanıcı oluşturuldu: {user.UserName}, Rol: {normalizedRole}";

        TempData["SuccessMessage"] = $"{user.UserName} kullanıcısı başarıyla oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(x => x.Id == id);
        if (user is null)
        {
            TempData["ErrorMessage"] = "Kullanıcı bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.UserManagementViewed;
        HttpContext.Items["AuditMessage"] = $"Admin kullanıcı düzenleme formunu açtı. Kullanıcı: {user.UserName}";

        var model = new EditUserViewModel
        {
            Id = user.Id,
            UserName = user.UserName,
            Email = user.Email,
            Role = user.Role
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserUpdateFailed;
            HttpContext.Items["AuditMessage"] = "Geçersiz kullanıcı düzenleme formu gönderildi.";
            return View(model);
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(x => x.Id == model.Id);
        if (user is null)
        {
            TempData["ErrorMessage"] = "Kullanıcı bulunamadı.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserUpdateFailed;
            HttpContext.Items["AuditMessage"] = $"Kullanıcı düzenleme başarısız. Kullanıcı bulunamadı (Id: {model.Id}).";
            return RedirectToAction(nameof(Index));
        }

        var currentUserIdRaw = User.FindFirst("UserId")?.Value;
        var currentUserId = int.TryParse(currentUserIdRaw, out var parsedCurrentUserId) ? parsedCurrentUserId : (int?)null;

        // Email değişikliği kontrolü
        if (user.Email != model.Email)
        {
            var emailExists = await _dbContext.Users.AnyAsync(x => x.Email == model.Email && x.Id != model.Id);
            if (emailExists)
            {
                ModelState.AddModelError(nameof(model.Email), "Bu e-posta zaten kullanılıyor.");
                HttpContext.Items["AuditSuccess"] = false;
                HttpContext.Items["AuditEventType"] = AuditEventTypes.UserUpdateFailed;
                HttpContext.Items["AuditMessage"] = $"E-posta zaten kullanımda: {model.Email}";
                return View(model);
            }
        }

        var normalizedRole = (model.Role ?? AppRoles.User).Trim();
        if (normalizedRole != AppRoles.Admin && normalizedRole != AppRoles.User)
        {
            ModelState.AddModelError(nameof(model.Role), "Geçersiz rol seçimi.");
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserUpdateFailed;
            HttpContext.Items["AuditMessage"] = $"Geçersiz rol seçimi: {model.Role}";
            return View(model);
        }

        // Kendi admin yetkisini kaldırma koruması
        if (currentUserId == user.Id && normalizedRole != AppRoles.Admin)
        {
            TempData["ErrorMessage"] = "Kendi admin yetkini kaldıramazsın.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserUpdateFailed;
            HttpContext.Items["AuditMessage"] = $"Rol değişimi engellendi. Admin kendi rolünü düşürmek istedi: {user.UserName}";
            return View(model);
        }

        // Son admin düşürme koruması
        if (user.Role == AppRoles.Admin && normalizedRole == AppRoles.User)
        {
            var adminCount = await _dbContext.Users.CountAsync(x => x.Role == AppRoles.Admin);
            if (adminCount <= 1)
            {
                TempData["ErrorMessage"] = "Sistemde en az bir admin kalmalıdır.";
                HttpContext.Items["AuditSuccess"] = false;
                HttpContext.Items["AuditEventType"] = AuditEventTypes.UserUpdateFailed;
                HttpContext.Items["AuditMessage"] = $"Rol değişimi engellendi. Son admin düşürülemez: {user.UserName}";
                return View(model);
            }
        }

        var previousEmail = user.Email;
        var previousRole = user.Role;

        user.Email = model.Email;
        user.Role = normalizedRole;

        // Şifre değiştirilirse
        if (!string.IsNullOrWhiteSpace(model.NewPassword))
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, model.NewPassword);
        }

        await _dbContext.SaveChangesAsync();

        var auditMessage = $"Kullanıcı güncellendi: {user.UserName}";
        if (previousEmail != model.Email)
            auditMessage += $", E-posta: {previousEmail} -> {model.Email}";
        if (previousRole != normalizedRole)
            auditMessage += $", Rol: {previousRole} -> {normalizedRole}";
        if (!string.IsNullOrWhiteSpace(model.NewPassword))
            auditMessage += ", Şifre değiştirildi";

        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.UserUpdated;
        HttpContext.Items["AuditMessage"] = auditMessage;

        TempData["SuccessMessage"] = $"{user.UserName} kullanıcısı başarıyla güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(x => x.Id == id);
        if (user is null)
        {
            TempData["ErrorMessage"] = "Kullanıcı bulunamadı.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserDeleteFailed;
            HttpContext.Items["AuditMessage"] = $"Kullanıcı silme başarısız. Kullanıcı bulunamadı (Id: {id}).";
            return RedirectToAction(nameof(Index));
        }

        var currentUserIdRaw = User.FindFirst("UserId")?.Value;
        var currentUserId = int.TryParse(currentUserIdRaw, out var parsedCurrentUserId) ? parsedCurrentUserId : (int?)null;

        // Kendini silme koruması
        if (currentUserId == user.Id)
        {
            TempData["ErrorMessage"] = "Kendi hesabını silemezsin.";
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserDeleteFailed;
            HttpContext.Items["AuditMessage"] = $"Silme işlemi engellendi. Kullanıcı kendi hesabını silmeye çalıştı: {user.UserName}";
            return RedirectToAction(nameof(Index));
        }

        // Son admin silme koruması
        if (user.Role == AppRoles.Admin)
        {
            var adminCount = await _dbContext.Users.CountAsync(x => x.Role == AppRoles.Admin);
            if (adminCount <= 1)
            {
                TempData["ErrorMessage"] = "Sistemde en az bir admin kalmalıdır.";
                HttpContext.Items["AuditSuccess"] = false;
                HttpContext.Items["AuditEventType"] = AuditEventTypes.UserDeleteFailed;
                HttpContext.Items["AuditMessage"] = $"Silme işlemi engellendi. Son admin silinemez: {user.UserName}";
                return RedirectToAction(nameof(Index));
            }
        }

        _dbContext.Users.Remove(user);
        await _dbContext.SaveChangesAsync();

        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.UserDeleted;
        HttpContext.Items["AuditMessage"] = $"Kullanıcı silindi: {user.UserName}";

        TempData["SuccessMessage"] = $"{user.UserName} kullanıcısı başarıyla silindi.";
        return RedirectToAction(nameof(Index));
    }
}

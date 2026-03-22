using System.Security.Claims;
using HiandcoMvc.Data;
using HiandcoMvc.Models;
using HiandcoMvc.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HiandcoMvc.Security;

namespace HiandcoMvc.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher<AppUser> _passwordHasher;

    public AccountController(AppDbContext dbContext, IPasswordHasher<AppUser> passwordHasher)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.AuthLoginFailed;
            HttpContext.Items["AuditMessage"] = "Geçersiz login formu gönderildi.";
            return View(model);
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(x => x.UserName == model.UserName || x.Email == model.UserName);

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Kullanıcı adı/e-posta veya şifre hatalı.");
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.AuthLoginFailed;
            HttpContext.Items["AuditMessage"] = $"Başarısız giriş denemesi. Kullanıcı: {model.UserName}";
            return View(model);
        }

        var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "Kullanıcı adı/e-posta veya şifre hatalı.");
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.AuthLoginFailed;
            HttpContext.Items["AuditMessage"] = $"Yanlış şifre denemesi. Kullanıcı: {user.UserName}";
            return View(model);
        }

        var userRole = string.IsNullOrWhiteSpace(user.Role) ? AppRoles.User : user.Role;
        
        var rolePermissions = await _dbContext.RolePermissions
            .Include(x => x.Permission)
            .Where(x => x.Role == userRole)
            .Select(x => x.Permission.Key)
            .ToListAsync();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new("UserId", user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, userRole)
        };

        foreach (var p in rolePermissions)
        {
            claims.Add(new Claim("Permission", p));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties
        {
            IsPersistent = model.RememberMe,
            ExpiresUtc = model.RememberMe ? DateTimeOffset.UtcNow.AddDays(14) : DateTimeOffset.UtcNow.AddHours(8)
        });

        user.LastLoginAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.AuthLoginSuccess;
        HttpContext.Items["AuditMessage"] = $"Başarılı giriş. Kullanıcı: {user.UserName}";

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }


    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new RegisterViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRegisterFailed;
            HttpContext.Items["AuditMessage"] = "Geçersiz kayıt formu gönderildi.";
            return View(model);
        }

        var usernameExists = await _dbContext.Users.AnyAsync(x => x.UserName == model.UserName);
        if (usernameExists)
        {
            ModelState.AddModelError(nameof(model.UserName), "Bu kullanıcı adı zaten kullanılıyor.");
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRegisterFailed;
            HttpContext.Items["AuditMessage"] = $"Kayıt başarısız. Kullanıcı adı zaten mevcut: {model.UserName}";
            return View(model);
        }

        var emailExists = await _dbContext.Users.AnyAsync(x => x.Email == model.Email);
        if (emailExists)
        {
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta adresi zaten kayıtlı.");
            HttpContext.Items["AuditSuccess"] = false;
            HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRegisterFailed;
            HttpContext.Items["AuditMessage"] = $"Kayıt başarısız. E-posta zaten mevcut: {model.Email}";
            return View(model);
        }

        var user = new AppUser
        {
            UserName = model.UserName,
            Email = model.Email,
            Role = AppRoles.User,
            CreatedAtUtc = DateTime.UtcNow
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);

        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.UserRegisterSuccess;
        HttpContext.Items["AuditMessage"] = $"Yeni kullanıcı kaydoldu: {user.UserName}";

        // Kayıt sonrası otomatik giriş
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new("UserId", user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties
        {
            IsPersistent = false,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        });

        return RedirectToAction("Index", "Home");
    }


    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var userName = User.Identity?.Name;
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditEventType"] = AuditEventTypes.AuthLogoutSuccess;
        HttpContext.Items["AuditMessage"] = $"Çıkış yapıldı. Kullanıcı: {userName}";

        return RedirectToAction(nameof(Login));
    }
}

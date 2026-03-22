using HiandcoMvc.Data;
using HiandcoMvc.Filters;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using HiandcoMvc.Services.BrandOperations;
using HiandcoMvc.Services.ProductOperations;
using HiandcoMvc.Services.Security;
using HiandcoMvc.Services.Ticimax;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IAuditLogger, AuditLogger>();
builder.Services.AddScoped<RequestAuditFilter>();
builder.Services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();

// Brand operations / Ticimax
builder.Services.Configure<TicimaxOptions>(
    builder.Configuration.GetSection(TicimaxOptions.SectionName));
builder.Services.AddHttpClient<ITicimaxProvisioningGateway, TicimaxProvisioningGateway>();
builder.Services.AddSingleton<ITemporaryPasswordGenerator, TemporaryPasswordGenerator>();
builder.Services.AddScoped<IBrandProvisioningService, BrandProvisioningService>();

// Product operations
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IImageUploadService, ImageUploadService>();
builder.Services.AddHttpContextAccessor();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.Cookie.Name = "HiandcoMvc.Auth";
        options.Cookie.HttpOnly = true;
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnRedirectToLogin = async context =>
            {
                if (!ShouldIgnoreSecurityAuditPath(context.Request.Path))
                {
                    await WriteSecurityAuditLogAsync(
                        context.HttpContext,
                        AuditEventTypes.SecurityUnauthorized,
                        false,
                        "Kimliği doğrulanmamış erişim denemesi.",
                        401,
                        "Auth",
                        "Unauthorized");
                }

                context.Response.Redirect(context.RedirectUri);
            },
            OnRedirectToAccessDenied = async context =>
            {
                if (!ShouldIgnoreSecurityAuditPath(context.Request.Path))
                {
                    await WriteSecurityAuditLogAsync(
                        context.HttpContext,
                        AuditEventTypes.SecurityForbidden,
                        false,
                        "Yetkisiz rol ile erişim denemesi.",
                        403,
                        "Auth",
                        "Forbidden");
                }

                context.Response.Redirect(context.RedirectUri);
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole(AppRoles.Admin));
    
    options.AddPolicy("Audit.View", policy => policy.RequireAssertion(context => 
        context.User.IsInRole(AppRoles.Admin) || context.User.HasClaim("Permission", "AUDIT.VIEW")));
        
    options.AddPolicy("Users.Manage", policy => policy.RequireAssertion(context => 
        context.User.IsInRole(AppRoles.Admin) || context.User.HasClaim("Permission", "USERS.MANAGE")));
        
    options.AddPolicy("Permissions.Manage", policy => policy.RequireAssertion(context => 
        context.User.IsInRole(AppRoles.Admin) || context.User.HasClaim("Permission", "PERMISSIONS.MANAGE")));
        
    options.AddPolicy("Brands.Manage", policy => policy.RequireAssertion(context => 
        context.User.IsInRole(AppRoles.Admin) || context.User.HasClaim("Permission", "BRANDS.MANAGE")));
        
    options.AddPolicy("Products.Manage", policy => policy.RequireAssertion(context => 
        context.User.IsInRole(AppRoles.Admin) || context.User.HasClaim("Permission", "PRODUCTS.MANAGE")));
});

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<RequestAuditFilter>();
});


var app = builder.Build();

await EnsureDatabaseAndSeedAdminAsync(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseRouting();

app.UseAuthentication();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

static async Task EnsureDatabaseAndSeedAdminAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    await dbContext.Database.EnsureCreatedAsync();
    await EnsureUsersRoleColumnExistsAsync(dbContext);
    await EnsureAuditLogsColumnsAsync(dbContext);
    await EnsurePermissionTablesAndSeedAsync(dbContext);
    await EnsureSupplierOnboardingRecordsTableAsync(dbContext);
    await EnsureProductsTableAsync(dbContext);
    await EnsureHiandcoCollectiveSeedAsync(dbContext, services);

    await dbContext.Database.ExecuteSqlRawAsync(
        "UPDATE \"Users\" SET \"Role\" = {0} WHERE lower(\"UserName\") = 'admin'",
        AppRoles.Admin);

    // Migrate legacy Supplier roles to User
    await dbContext.Database.ExecuteSqlRawAsync(
        "UPDATE \"Users\" SET \"Role\" = 'User' WHERE \"Role\" = 'Supplier'");

    // Clean up any Supplier role-permission mappings
    await dbContext.Database.ExecuteSqlRawAsync(
        "DELETE FROM \"RolePermissions\" WHERE \"Role\" = 'Supplier'");
}

static async Task EnsureUsersRoleColumnExistsAsync(AppDbContext dbContext)
{
    await using var connection = dbContext.Database.GetDbConnection();
    await connection.OpenAsync();

    var hasRoleColumn = false;

    await using (var command = connection.CreateCommand())
    {
        command.CommandText = "PRAGMA table_info('Users');";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (string.Equals(reader[1]?.ToString(), "Role", StringComparison.OrdinalIgnoreCase))
            {
                hasRoleColumn = true;
                break;
            }
        }
    }

    if (!hasRoleColumn)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            "ALTER TABLE \"Users\" ADD COLUMN \"Role\" TEXT NOT NULL DEFAULT 'User';");

        await dbContext.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Users_Role\" ON \"Users\" (\"Role\");");
    }
}

static async Task EnsureAuditLogsColumnsAsync(AppDbContext dbContext)
{
    await using var connection = dbContext.Database.GetDbConnection();
    await connection.OpenAsync();

    var hasEventTypeColumn = false;
    var hasIsSuccessColumn = false;

    await using (var command = connection.CreateCommand())
    {
        command.CommandText = "PRAGMA table_info('AuditLogs');";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var columnName = reader[1]?.ToString();
            if (string.Equals(columnName, "EventType", StringComparison.OrdinalIgnoreCase))
            {
                hasEventTypeColumn = true;
            }

            if (string.Equals(columnName, "IsSuccess", StringComparison.OrdinalIgnoreCase))
            {
                hasIsSuccessColumn = true;
            }
        }
    }

    if (!hasEventTypeColumn)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            "ALTER TABLE \"AuditLogs\" ADD COLUMN \"EventType\" TEXT NULL;");
    }

    if (!hasIsSuccessColumn)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            "ALTER TABLE \"AuditLogs\" ADD COLUMN \"IsSuccess\" INTEGER NOT NULL DEFAULT 0;");
    }

    await dbContext.Database.ExecuteSqlRawAsync(
        "UPDATE \"AuditLogs\" SET \"IsSuccess\" = CASE WHEN \"Result\" = 'Success' THEN 1 ELSE 0 END;");

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_AuditLogs_EventType\" ON \"AuditLogs\" (\"EventType\");");
}

static async Task EnsurePermissionTablesAndSeedAsync(AppDbContext dbContext)
{
    await dbContext.Database.ExecuteSqlRawAsync(
        """
        CREATE TABLE IF NOT EXISTS "Permissions" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_Permissions" PRIMARY KEY AUTOINCREMENT,
            "Key" TEXT NOT NULL,
            "Name" TEXT NOT NULL,
            "Description" TEXT NULL,
            "CreatedAtUtc" TEXT NOT NULL
        );
        """);

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Permissions_Key\" ON \"Permissions\" (\"Key\");");

    await dbContext.Database.ExecuteSqlRawAsync(
        """
        CREATE TABLE IF NOT EXISTS "RolePermissions" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_RolePermissions" PRIMARY KEY AUTOINCREMENT,
            "Role" TEXT NOT NULL,
            "PermissionId" INTEGER NOT NULL,
            CONSTRAINT "FK_RolePermissions_Permissions_PermissionId" FOREIGN KEY ("PermissionId") REFERENCES "Permissions" ("Id") ON DELETE CASCADE
        );
        """);

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_RolePermissions_Role\" ON \"RolePermissions\" (\"Role\");");

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_RolePermissions_Role_PermissionId\" ON \"RolePermissions\" (\"Role\", \"PermissionId\");");

    var basePermissions = new[]
    {
        new { Key = "AUDIT.VIEW", Name = "Audit log görüntüleme", Description = "Sistem log kayıtlarını görüntüleyebilir." },
        new { Key = "USERS.MANAGE", Name = "Kullanıcı yönetimi", Description = "Kullanıcı rolleri üzerinde değişiklik yapabilir." },
        new { Key = "PERMISSIONS.MANAGE", Name = "Yetki yönetimi", Description = "Yetki tanımı ve role-yetki ataması düzenleyebilir." },
        new { Key = "BRANDS.MANAGE", Name = "Marka yönetimi", Description = "Marka işlemleri sayfasını görüntüler ve Ticimax entegrasyonlarını yönetir." },
        new { Key = "PRODUCTS.MANAGE", Name = "Ürün yönetimi", Description = "Ürün ekleme, düzenleme, silme ve listeleme işlemlerini yönetir." }
    };

    foreach (var permission in basePermissions)
    {
        var exists = await dbContext.Permissions.AnyAsync(x => x.Key == permission.Key);
        if (!exists)
        {
            dbContext.Permissions.Add(new Permission
            {
                Key = permission.Key,
                Name = permission.Name,
                Description = permission.Description,
                CreatedAtUtc = DateTime.UtcNow
            });
        }
    }

    await dbContext.SaveChangesAsync();

    // Remove any manually added testing permissions that shouldn't persist
    var invalidPermissions = await dbContext.Permissions
        .Where(x => x.Key == "BRAND.VIEW")
        .ToListAsync();

    if (invalidPermissions.Count > 0)
    {
        dbContext.Permissions.RemoveRange(invalidPermissions);
        await dbContext.SaveChangesAsync();
    }

    var allPermissionIds = await dbContext.Permissions.Select(x => x.Id).ToListAsync();
    var adminAssignedPermissionIds = await dbContext.RolePermissions
        .Where(x => x.Role == AppRoles.Admin)
        .Select(x => x.PermissionId)
        .ToListAsync();

    var missingAdminPermissionIds = allPermissionIds.Except(adminAssignedPermissionIds).ToList();
    foreach (var permissionId in missingAdminPermissionIds)
    {
        dbContext.RolePermissions.Add(new RolePermission
        {
            Role = AppRoles.Admin,
            PermissionId = permissionId
        });
    }

    await dbContext.SaveChangesAsync();
}

static async Task EnsureSupplierOnboardingRecordsTableAsync(AppDbContext dbContext)
{
    await dbContext.Database.ExecuteSqlRawAsync(
        """
        CREATE TABLE IF NOT EXISTS "SupplierOnboardingRecords" (
            "Id"                INTEGER NOT NULL CONSTRAINT "PK_SupplierOnboardingRecords" PRIMARY KEY AUTOINCREMENT,
            "BrandName"         TEXT NOT NULL,
            "ContactEmail"      TEXT NOT NULL,
            "ContactFirstName"  TEXT NOT NULL,
            "ContactLastName"   TEXT NOT NULL,
            "TicimaxBrandId"    INTEGER NULL,
            "TicimaxSupplierId" INTEGER NULL,
            "LocalUserId"       INTEGER NULL,
            "LocalUserName"     TEXT NOT NULL DEFAULT '',
            "Status"            TEXT NOT NULL DEFAULT 'Pending',
            "ErrorMessage"      TEXT NULL,
            "CreatedByUserId"   INTEGER NULL,
            "CreatedByUserName" TEXT NULL,
            "CreatedAtUtc"      TEXT NOT NULL,
            "UpdatedAtUtc"      TEXT NOT NULL
        );
        """);

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_SupplierOnboardingRecords_BrandName\" ON \"SupplierOnboardingRecords\" (\"BrandName\");");

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_SupplierOnboardingRecords_ContactEmail\" ON \"SupplierOnboardingRecords\" (\"ContactEmail\");");

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_SupplierOnboardingRecords_Status\" ON \"SupplierOnboardingRecords\" (\"Status\");");

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_SupplierOnboardingRecords_CreatedAtUtc\" ON \"SupplierOnboardingRecords\" (\"CreatedAtUtc\");");
}

static async Task EnsureProductsTableAsync(AppDbContext dbContext)
{
    await dbContext.Database.ExecuteSqlRawAsync(
        """
        CREATE TABLE IF NOT EXISTS "Products" (
            "Id"                  INTEGER NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY AUTOINCREMENT,
            "UrunAdi"             TEXT NOT NULL,
            "Aciklama"            TEXT NOT NULL DEFAULT '',
            "AnaKategoriID"       INTEGER NOT NULL DEFAULT 0,
            "AnaKategoriAdi"      TEXT NOT NULL DEFAULT '',
            "KategoriIDleri"      TEXT NOT NULL DEFAULT '[]',
            "MarkaID"             INTEGER NOT NULL DEFAULT 0,
            "TedarikciID"         INTEGER NOT NULL DEFAULT 0,
            "Resimler"            TEXT NOT NULL DEFAULT '[]',
            "UrunSayfaAdresi"     TEXT NOT NULL DEFAULT '',
            "VaryasyonlarJson"    TEXT NOT NULL DEFAULT '[]',
            "TicimaxUrunKartiID"  INTEGER NULL,
            "Aktif"               INTEGER NOT NULL DEFAULT 0,
            "Status"              TEXT NOT NULL DEFAULT 'Pending',
            "ErrorMessage"        TEXT NULL,
            "CreatedByUserId"     INTEGER NULL,
            "CreatedByUserName"   TEXT NULL,
            "CreatedAtUtc"        TEXT NOT NULL,
            "UpdatedAtUtc"        TEXT NOT NULL
        );
        """);

    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_Products_UrunAdi\" ON \"Products\" (\"UrunAdi\");");
    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Products_UrunSayfaAdresi\" ON \"Products\" (\"UrunSayfaAdresi\");");
    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_Products_TedarikciID\" ON \"Products\" (\"TedarikciID\");");
    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_Products_Status\" ON \"Products\" (\"Status\");");
    await dbContext.Database.ExecuteSqlRawAsync(
        "CREATE INDEX IF NOT EXISTS \"IX_Products_CreatedAtUtc\" ON \"Products\" (\"CreatedAtUtc\");");
}

static async Task EnsureHiandcoCollectiveSeedAsync(AppDbContext dbContext, IServiceProvider services)
{
    var passwordHasher = services.GetRequiredService<IPasswordHasher<AppUser>>();

    // 1. Ensure User (hiandco / info@hiandco.co)
    var user = await dbContext.Users.FirstOrDefaultAsync(x => x.Email == "info@hiandco.co");
    if (user == null)
    {
        user = new AppUser
        {
            UserName = "hiandco",
            Email = "info@hiandco.co",
            Role = AppRoles.User,
            CreatedAtUtc = DateTime.UtcNow
        };
        // Default password for the main office account
        user.PasswordHash = passwordHasher.HashPassword(user, "Hiandco123!");
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
    }

    // 2. Ensure Onboarding Record (Ticimax ID 107 / 84)
    var hasRecord = await dbContext.SupplierOnboardingRecords
        .AnyAsync(x => x.BrandName == "Hiandco Collective" || x.TicimaxBrandId == 107);
    
    if (!hasRecord)
    {
        dbContext.SupplierOnboardingRecords.Add(new SupplierOnboardingRecord
        {
            BrandName = "Hiandco Collective",
            ContactEmail = "info@hiandco.co",
            ContactFirstName = "Murat",
            ContactLastName = "Güçlü",
            TicimaxBrandId = 107,
            TicimaxSupplierId = 84,
            LocalUserId = user.Id,
            LocalUserName = user.UserName,
            Status = "Success",
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync();
    }
}

static bool ShouldIgnoreSecurityAuditPath(PathString path)
{
    return path.StartsWithSegments("/Account/Login", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/Account/Register", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/Home/Index", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/Home/Privacy", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/css", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/js", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/lib", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/favicon.ico", StringComparison.OrdinalIgnoreCase);
}

static async Task WriteSecurityAuditLogAsync(
    HttpContext httpContext,
    string eventType,
    bool isSuccess,
    string message,
    int statusCode,
    string controllerName,
    string actionName)
{
    var auditLogger = httpContext.RequestServices.GetRequiredService<IAuditLogger>();
    var userIdRaw = httpContext.User.FindFirst("UserId")?.Value;

    var log = new AuditLog
    {
        UserId = int.TryParse(userIdRaw, out var parsedUserId) ? parsedUserId : null,
        UserName = httpContext.User.Identity?.Name,
        EventType = eventType,
        IsSuccess = isSuccess,
        ControllerName = controllerName,
        ActionName = actionName,
        Path = httpContext.Request.Path,
        HttpMethod = httpContext.Request.Method,
        Result = isSuccess ? "Success" : "Failure",
        StatusCode = statusCode,
        Message = message,
        IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
        UserAgent = httpContext.Request.Headers.UserAgent.ToString(),
        DurationMs = 0,
        PerformedAtUtc = DateTime.UtcNow
    };

    await auditLogger.LogAsync(log, httpContext.RequestAborted);
}

using HiandcoMvc.Data;
using HiandcoMvc.Filters;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IAuditLogger, AuditLogger>();
builder.Services.AddScoped<RequestAuditFilter>();
builder.Services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();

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

    await dbContext.Database.ExecuteSqlRawAsync(
        "UPDATE \"Users\" SET \"Role\" = {0} WHERE lower(\"UserName\") = 'admin'",
        AppRoles.Admin);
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

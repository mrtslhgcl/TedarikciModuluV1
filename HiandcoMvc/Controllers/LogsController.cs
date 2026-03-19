using HiandcoMvc.Data;
using HiandcoMvc.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HiandcoMvc.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class LogsController : Controller
{
    private readonly AppDbContext _dbContext;

    public LogsController(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IActionResult> Index()
    {
        HttpContext.Items["AuditEventType"] = AuditEventTypes.AuditLogViewed;
        HttpContext.Items["AuditSuccess"] = true;
        HttpContext.Items["AuditMessage"] = "Admin log kayıtlarını görüntüledi.";

        var logs = await _dbContext.AuditLogs
            .AsNoTracking()
            .OrderByDescending(x => x.PerformedAtUtc)
            .Take(200)
            .ToListAsync();

        return View(logs);
    }
}

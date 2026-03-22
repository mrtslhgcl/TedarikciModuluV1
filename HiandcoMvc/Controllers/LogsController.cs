using HiandcoMvc.Data;
using HiandcoMvc.Security;
using HiandcoMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HiandcoMvc.Controllers;

[Authorize(Policy = "Audit.View")]
public class LogsController : Controller
{
    private readonly AppDbContext _dbContext;

    public LogsController(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IActionResult> Index(
        int page = 1,
        int pageSize = 50,
        string? userName = null,
        string? eventType = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? sortOrder = null)
    {
        // Event Tipi atamaları siliyoruz, filter zaten GET view loglarını ignore edecek

        page = page < 1 ? 1 : page;
        pageSize = pageSize switch
        {
            <= 0 => 50,
            > 200 => 200,
            _ => pageSize
        };

        userName = string.IsNullOrWhiteSpace(userName) ? null : userName.Trim();
        eventType = string.IsNullOrWhiteSpace(eventType) ? null : eventType.Trim();

        var availableEventTypes = await _dbContext.AuditLogs
            .AsNoTracking()
            .Where(x => x.EventType != null && x.EventType != "")
            .Select(x => x.EventType!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync();

        var query = _dbContext.AuditLogs.AsNoTracking().AsQueryable();

        if (userName is not null)
        {
            query = query.Where(x => x.UserName != null && x.UserName.Contains(userName));
        }

        if (eventType is not null)
        {
            query = query.Where(x => x.EventType == eventType);
        }

        if (fromDate.HasValue)
        {
            var fromUtc = fromDate.Value.Date;
            query = query.Where(x => x.PerformedAtUtc >= fromUtc);
        }

        if (toDate.HasValue)
        {
            var toUtcExclusive = toDate.Value.Date.AddDays(1);
            query = query.Where(x => x.PerformedAtUtc < toUtcExclusive);
        }

        switch (sortOrder)
        {
            case "date_asc":
                query = query.OrderBy(x => x.PerformedAtUtc);
                break;
            case "name_asc":
                query = query.OrderBy(x => x.UserName);
                break;
            case "name_desc":
                query = query.OrderByDescending(x => x.UserName);
                break;
            case "event_asc":
                query = query.OrderBy(x => x.EventType);
                break;
            case "event_desc":
                query = query.OrderByDescending(x => x.EventType);
                break;
            case "date_desc":
            default:
                query = query.OrderByDescending(x => x.PerformedAtUtc);
                break;
        }

        var totalCount = await query.CountAsync();
        var totalPages = totalCount <= 0 ? 1 : (int)Math.Ceiling((double)totalCount / pageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var logs = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var model = new LogsIndexViewModel
        {
            Logs = logs,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            UserNameQuery = userName,
            EventType = eventType,
            FromDate = fromDate,
            ToDate = toDate,
            AvailableEventTypes = availableEventTypes,
            CurrentSortOrder = sortOrder
        };

        return View(model);
    }
}

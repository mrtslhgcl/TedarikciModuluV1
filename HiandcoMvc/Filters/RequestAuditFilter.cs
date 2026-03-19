using System.Diagnostics;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.Services;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HiandcoMvc.Filters;

public class RequestAuditFilter : IAsyncActionFilter
{
    private static readonly HashSet<string> LowValueGetEndpoints =
    [
        "Home/Index",
        "Home/Privacy",
        "Account/Login",
        "Account/Register"
    ];

    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<RequestAuditFilter> _logger;

    public RequestAuditFilter(IAuditLogger auditLogger, ILogger<RequestAuditFilter> logger)
    {
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var descriptor = context.ActionDescriptor as ControllerActionDescriptor;
        if (descriptor is null)
        {
            await next();
            return;
        }

        var endpointKey = $"{descriptor.ControllerName}/{descriptor.ActionName}";
        var isGetRequest = HttpMethods.IsGet(context.HttpContext.Request.Method);

        var stopwatch = Stopwatch.StartNew();
        var executedContext = await next();
        stopwatch.Stop();

        var httpContext = context.HttpContext;
        var userIdRaw = httpContext.User.FindFirst("UserId")?.Value;
        var userName = httpContext.User.Identity?.Name;
        var isSuccess = executedContext.Exception is null && httpContext.Response.StatusCode < 400;

        if (httpContext.Items.TryGetValue("AuditSuccess", out var explicitSuccess) && explicitSuccess is bool value)
        {
            isSuccess = value;
        }

        string? message = null;
        if (httpContext.Items.TryGetValue("AuditMessage", out var explicitMessage))
        {
            message = explicitMessage?.ToString();
        }

        var eventType = httpContext.Items.TryGetValue("AuditEventType", out var explicitEventType)
            ? explicitEventType?.ToString()
            : null;

        if (string.IsNullOrWhiteSpace(eventType))
        {
            eventType = isSuccess ? AuditEventTypes.WebRequestSuccess : AuditEventTypes.WebRequestFailed;
        }

        var isLowValueGet = isGetRequest && LowValueGetEndpoints.Contains(endpointKey);
        if (isLowValueGet && isSuccess)
        {
            return;
        }

        var log = new AuditLog
        {
            UserId = int.TryParse(userIdRaw, out var parsedUserId) ? parsedUserId : null,
            UserName = userName,
            EventType = eventType,
            IsSuccess = isSuccess,
            ControllerName = descriptor.ControllerName,
            ActionName = descriptor.ActionName,
            Path = httpContext.Request.Path,
            HttpMethod = httpContext.Request.Method,
            Result = isSuccess ? "Success" : "Failure",
            StatusCode = httpContext.Response.StatusCode,
            Message = message ?? executedContext.Exception?.Message,
            IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = httpContext.Request.Headers.UserAgent.ToString(),
            DurationMs = stopwatch.ElapsedMilliseconds,
            PerformedAtUtc = DateTime.UtcNow
        };

        try
        {
            await _auditLogger.LogAsync(log, httpContext.RequestAborted);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Audit log could not be persisted.");
        }
    }
}

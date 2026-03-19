namespace HiandcoMvc.Models;

public class AuditLog
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string? UserName { get; set; }
    public string? EventType { get; set; }
    public bool IsSuccess { get; set; }
    public string ControllerName { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string HttpMethod { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string? Message { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public long DurationMs { get; set; }
    public DateTime PerformedAtUtc { get; set; } = DateTime.UtcNow;
}

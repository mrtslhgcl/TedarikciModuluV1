using HiandcoMvc.Models;

namespace HiandcoMvc.ViewModels;

public class LogsIndexViewModel
{
    public IReadOnlyList<AuditLog> Logs { get; set; } = [];
    public IReadOnlyList<string> AvailableEventTypes { get; set; } = [];

    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }

    public string? UserNameQuery { get; set; }
    public string? EventType { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    public string? CurrentSortOrder { get; set; }

    public int TotalPages => TotalCount <= 0 ? 1 : (int)Math.Ceiling((double)TotalCount / PageSize);
    public int StartRow => TotalCount == 0 ? 0 : ((Page - 1) * PageSize) + 1;
    public int EndRow => Math.Min(Page * PageSize, TotalCount);
}

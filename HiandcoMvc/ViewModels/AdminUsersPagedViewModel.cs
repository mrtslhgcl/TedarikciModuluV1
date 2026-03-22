using HiandcoMvc.ViewModels;

namespace HiandcoMvc.ViewModels;

public class AdminUsersPagedViewModel
{
    public IReadOnlyList<AdminUserViewModel> Users { get; set; } = [];

    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }

    public int TotalPages => TotalCount <= 0 ? 1 : (int)Math.Ceiling((double)TotalCount / PageSize);
    public int StartRow => TotalCount == 0 ? 0 : ((Page - 1) * PageSize) + 1;
    public int EndRow => Math.Min(Page * PageSize, TotalCount);

    public string? CurrentSortOrder { get; set; }
}

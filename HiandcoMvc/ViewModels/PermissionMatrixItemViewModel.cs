namespace HiandcoMvc.ViewModels;

public class PermissionMatrixItemViewModel
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool AdminAssigned { get; set; }
    public bool UserAssigned { get; set; }
}

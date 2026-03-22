namespace HiandcoMvc.ViewModels;

using HiandcoMvc.Models;

public class ProductIndexViewModel
{
    public List<Product> Products { get; set; } = [];
    public string? CurrentSortOrder { get; set; }
    public string? SearchTerm { get; set; }

    // Pagination
    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; }
    public int TotalItems { get; set; }
    public int PageSize { get; set; } = 10;

    public bool HasPreviousPage => CurrentPage > 1;
    public bool HasNextPage => CurrentPage < TotalPages;
}

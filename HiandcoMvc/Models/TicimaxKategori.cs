namespace HiandcoMvc.Models;

/// <summary>
/// DTO for Ticimax category data returned by SelectKategori.
/// </summary>
public class TicimaxKategori
{
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Tanim { get; set; } = string.Empty;
    public bool Aktif { get; set; }
}

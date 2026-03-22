namespace HiandcoMvc.Models;

/// <summary>
/// DTO for Ticimax variation group data.
/// </summary>
public class TicimaxVaryasyonGrup
{
    public int Id { get; set; }
    public string Tanim { get; set; } = string.Empty;
    public List<TicimaxVaryasyonDeger> Degerler { get; set; } = [];
}

public class TicimaxVaryasyonDeger
{
    public int Id { get; set; }
    public string Deger { get; set; } = string.Empty;
}

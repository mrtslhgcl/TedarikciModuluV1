namespace HiandcoMvc.TicimaxReferences.UrunServis;

/// <summary>
/// Ticimax Marka (Brand) data contract.
/// Replace with WCF-generated proxy once the actual WSDL is connected.
/// </summary>
public class Marka
{
    public bool Aktif { get; set; }
    public int ID { get; set; }
    public string SeoAnahtarKelime { get; set; } = string.Empty;
    public string SeoSayfaAciklama { get; set; } = string.Empty;
    public string SeoSayfaBaslik { get; set; } = string.Empty;
    public string Tanim { get; set; } = string.Empty;
}

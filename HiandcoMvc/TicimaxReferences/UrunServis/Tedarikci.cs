namespace HiandcoMvc.TicimaxReferences.UrunServis;

/// <summary>
/// Ticimax Tedarikci (Supplier) data contract.
/// Replace with WCF-generated proxy once the actual WSDL is connected.
/// </summary>
public class Tedarikci
{
    public bool Aktif { get; set; }
    public int ID { get; set; }
    public string Mail { get; set; } = string.Empty;
    public string Not { get; set; } = string.Empty;
    public string Tanim { get; set; } = string.Empty;
}

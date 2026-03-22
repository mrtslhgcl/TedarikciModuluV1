namespace HiandcoMvc.Services.Ticimax;

public class TicimaxOptions
{
    public const string SectionName = "Ticimax";

    public string UyeKodu { get; set; } = string.Empty;
    public string ServiceUrl { get; set; } = "https://hiandco.tr/Servis/UrunServis.svc";
    public int TimeoutSeconds { get; set; } = 30;
}

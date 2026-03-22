namespace HiandcoMvc.Models;

public class Product
{
    public int Id { get; set; }

    public string UrunAdi { get; set; } = string.Empty;
    public string Aciklama { get; set; } = string.Empty;

    public int AnaKategoriID { get; set; }
    public string AnaKategoriAdi { get; set; } = string.Empty;
    public string KategoriIDleri { get; set; } = "[]"; // JSON array of ints

    public int MarkaID { get; set; }
    public int TedarikciID { get; set; }

    public string Resimler { get; set; } = "[]"; // JSON array of URL strings
    public string UrunSayfaAdresi { get; set; } = string.Empty; // slug
    public string VaryasyonlarJson { get; set; } = "[]"; // JSON array

    public int? TicimaxUrunKartiID { get; set; }

    public bool Aktif { get; set; } = false; // her zaman pasif aktarılır

    public string Status { get; set; } = "Pending"; // Pending, Success, Failed
    public string? ErrorMessage { get; set; }

    public int? CreatedByUserId { get; set; }
    public string? CreatedByUserName { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

namespace HiandcoMvc.ViewModels;

using System.ComponentModel.DataAnnotations;

public class VaryasyonViewModel
{
    public int ID { get; set; } // 0 = yeni

    [Required(ErrorMessage = "Barkod zorunludur.")]
    [StringLength(100)]
    public string Barkod { get; set; } = string.Empty;

    [Required(ErrorMessage = "Stok kodu zorunludur.")]
    [StringLength(100)]
    public string StokKodu { get; set; } = string.Empty;

    [Range(0, int.MaxValue, ErrorMessage = "Stok adedi 0 veya üzeri olmalıdır.")]
    public int StokAdedi { get; set; }

    [Required(ErrorMessage = "Satış fiyatı zorunludur.")]
    [Range(0.01, double.MaxValue, ErrorMessage = "Satış fiyatı 0'dan büyük olmalıdır.")]
    public double SatisFiyati { get; set; }

    [Range(0, double.MaxValue)]
    public double IndirimliFiyati { get; set; }

    [Range(0, 100, ErrorMessage = "KDV oranı 0–100 arasında olmalıdır.")]
    public int KdvOrani { get; set; } = 20;

    [Range(0, double.MaxValue, ErrorMessage = "Desi 0 veya üzeri olmalıdır.")]
    public double Desi { get; set; }

    /// <summary>
    /// Varyasyon özellik tanım-değer çiftleri, JSON olarak tutuluyor.
    /// Ör: [{"GrupId":1,"GrupTanim":"Renk","DegerId":5,"DegerTanim":"Mavi"}]
    /// </summary>
    public string OzelliklerJson { get; set; } = "[]";

    /// <summary>
    /// Varyasyon resimleri — sunucuya yüklenmiş dosyaların URL listesi (JSON array).
    /// </summary>
    public string VaryasyonResimlerJson { get; set; } = "[]";
}

namespace HiandcoMvc.ViewModels;

using System.ComponentModel.DataAnnotations;

public class ProductCreateViewModel
{
    [Required(ErrorMessage = "Ürün adı zorunludur.")]
    [StringLength(500, MinimumLength = 2, ErrorMessage = "Ürün adı 2–500 karakter arasında olmalıdır.")]
    [Display(Name = "Ürün Adı")]
    public string UrunAdi { get; set; } = string.Empty;

    [Required(ErrorMessage = "Açıklama zorunludur.")]
    [Display(Name = "Açıklama")]
    public string Aciklama { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ana kategori seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir ana kategori seçin.")]
    [Display(Name = "Ana Kategori")]
    public int AnaKategoriID { get; set; }

    [Display(Name = "Kategoriler")]
    public List<int> KategoriIDleri { get; set; } = [];

    /// <summary>
    /// Ürün resim URL'leri (sunucuya yüklenmiş). JSON array.
    /// </summary>
    public string ResimLinkleriJson { get; set; } = "[]";

    /// <summary>
    /// Varyasyonlar JSON olarak (en az 1 zorunlu).
    /// </summary>
    [Required(ErrorMessage = "En az bir varyasyon eklemelisiniz.")]
    public string VaryasyonlarJson { get; set; } = "[]";
}

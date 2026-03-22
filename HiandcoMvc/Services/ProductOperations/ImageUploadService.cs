namespace HiandcoMvc.Services.ProductOperations;

public interface IImageUploadService
{
    /// <summary>
    /// Saves the uploaded file and returns the public static URL.
    /// </summary>
    Task<string> SaveImageAsync(Stream fileStream, string fileName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an image by its public URL.
    /// </summary>
    void DeleteImage(string imageUrl);
}

public class ImageUploadService : IImageUploadService
{
    private readonly IWebHostEnvironment _env;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private static readonly HashSet<string> AllowedExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp"];

    public ImageUploadService(IWebHostEnvironment env, IHttpContextAccessor httpContextAccessor)
    {
        _env = env;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<string> SaveImageAsync(Stream fileStream, string fileName, CancellationToken cancellationToken = default)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new InvalidOperationException($"Desteklenmeyen dosya uzantısı: {ext}. İzin verilenler: {string.Join(", ", AllowedExtensions)}");

        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "products");
        Directory.CreateDirectory(uploadsDir);

        var uniqueName = $"{Guid.NewGuid()}{ext}";
        var filePath = Path.Combine(uploadsDir, uniqueName);

        await using var fileOut = new FileStream(filePath, FileMode.Create);
        await fileStream.CopyToAsync(fileOut, cancellationToken);

        var request = _httpContextAccessor.HttpContext?.Request;
        var baseUrl = $"{request?.Scheme}://{request?.Host}";
        return $"{baseUrl}/uploads/products/{uniqueName}";
    }

    public void DeleteImage(string imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return;

        // Extract filename from URL
        var uri = new Uri(imageUrl, UriKind.RelativeOrAbsolute);
        var segments = uri.AbsolutePath.TrimStart('/').Split('/');
        if (segments.Length < 3) return;

        var fileName = segments[^1];
        var filePath = Path.Combine(_env.WebRootPath, "uploads", "products", fileName);

        if (File.Exists(filePath))
            File.Delete(filePath);
    }
}

using System.Xml.Linq;
using HiandcoMvc.Models;
using Microsoft.Extensions.Options;

namespace HiandcoMvc.Services.Ticimax;

public class TicimaxProvisioningGateway : ITicimaxProvisioningGateway
{
    private static readonly XNamespace SoapNamespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace TempuriNamespace = "http://tempuri.org/";
    private static readonly XNamespace DataContractNamespace = "http://schemas.datacontract.org/2004/07/";
    private static readonly XNamespace InstanceNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    private readonly TicimaxOptions _options;
    private readonly HttpClient _httpClient;
    private readonly ILogger<TicimaxProvisioningGateway> _logger;

    public TicimaxProvisioningGateway(
        HttpClient httpClient,
        IOptions<TicimaxOptions> options,
        ILogger<TicimaxProvisioningGateway> logger)
    {
        _options = options.Value;
        _httpClient = httpClient;
        _logger = logger;
        _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds));
    }

    // ───────────────────────── Brand / Supplier ─────────────────────────

    public async Task<int> CreateBrandAsync(string brandName, CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        var body = new XElement(TempuriNamespace + "SaveMarka",
            new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu),
            new XElement(TempuriNamespace + "marka",
                new XElement(DataContractNamespace + "Aktif", true),
                new XElement(DataContractNamespace + "ID", 0),
                new XElement(DataContractNamespace + "SeoAnahtarKelime", string.Empty),
                new XElement(DataContractNamespace + "SeoSayfaAciklama", string.Empty),
                new XElement(DataContractNamespace + "SeoSayfaBaslik", brandName),
                new XElement(DataContractNamespace + "Tanim", brandName)));

        var createdBrandId = await SendSoapRequestAsync(
            action: "SaveMarka",
            body: body,
            resultElementName: "SaveMarkaResult",
            cancellationToken: cancellationToken);

        if (createdBrandId <= 0)
            throw new InvalidOperationException("Ticimax brand create returned an invalid id.");

        return createdBrandId;
    }

    public async Task<int> CreateSupplierAsync(
        string supplierName,
        string? email,
        CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        var body = new XElement(TempuriNamespace + "SaveTedarikci",
            new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu),
            new XElement(TempuriNamespace + "tedarikci",
                new XElement(DataContractNamespace + "Aktif", true),
                new XElement(DataContractNamespace + "ID", 0),
                new XElement(DataContractNamespace + "Mail", email ?? string.Empty),
                new XElement(DataContractNamespace + "Not", string.Empty),
                new XElement(DataContractNamespace + "Tanim", supplierName)));

        var createdSupplierId = await SendSoapRequestAsync(
            action: "SaveTedarikci",
            body: body,
            resultElementName: "SaveTedarikciResult",
            cancellationToken: cancellationToken);

        if (createdSupplierId <= 0)
            throw new InvalidOperationException("Ticimax supplier create returned an invalid id.");

        return createdSupplierId;
    }

    public async Task DeleteBrandAsync(int ticimaxBrandId, CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        var body = new XElement(TempuriNamespace + "DeleteMarka",
            new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu),
            new XElement(TempuriNamespace + "MarkaID", ticimaxBrandId));

        await SendSoapVoidRequestAsync("DeleteMarka", body, cancellationToken);
    }

    public async Task DeleteSupplierAsync(int ticimaxSupplierId, CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        var body = new XElement(TempuriNamespace + "DeleteTedarikci",
            new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu),
            new XElement(TempuriNamespace + "TedarikciID", ticimaxSupplierId));

        await SendSoapVoidRequestAsync("DeleteTedarikci", body, cancellationToken);
    }

    // ───────────────────────── Kategori ─────────────────────────

    public async Task<List<TicimaxKategori>> GetKategoriListAsync(CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        var body = new XElement(TempuriNamespace + "SelectKategori",
            new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu),
            new XElement(TempuriNamespace + "kategoriID", 0),
            new XElement(TempuriNamespace + "Dil", ""));

        var responseXml = await SendSoapRawRequestAsync("SelectKategori", body, cancellationToken);
        var doc = XDocument.Parse(responseXml);
        var result = new List<TicimaxKategori>();

        foreach (var el in doc.Descendants().Where(x => x.Name.LocalName == "Kategori"))
        {
            result.Add(new TicimaxKategori
            {
                Id = ParseInt(el, "ID"),
                ParentId = ParseInt(el, "Pid"),
                Tanim = ParseString(el, "Tanim"),
                Aktif = ParseBool(el, "Aktif")
            });
        }

        _logger.LogInformation("Fetched {Count} categories from Ticimax.", result.Count);
        return result;
    }

    // ───────────────────────── Varyasyon ─────────────────────────

    public async Task<List<TicimaxVaryasyonGrup>> GetVaryasyonGrupListAsync(CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        // 1. Fetch Groups (Color, Size etc)
        var bodyGrup = new XElement(TempuriNamespace + "SelectEkSecenekGrup",
            new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu));

        var respGrupXml = await SendSoapRawRequestAsync("SelectEkSecenekGrup", bodyGrup, cancellationToken);
        var docGrup = XDocument.Parse(respGrupXml);
        var result = new List<TicimaxVaryasyonGrup>();

        var grupElements = docGrup.Descendants().Where(x => x.Name.LocalName == "EkSecenekGrup").ToList();
        
        foreach (var el in grupElements)
        {
            var grupId = ParseInt(el, "ID");
            var grup = new TicimaxVaryasyonGrup
            {
                Id = grupId,
                Tanim = ParseString(el, "Tanim"),
                Degerler = []
            };

            // 2. Fetch Values for this Group
            var bodyDeger = new XElement(TempuriNamespace + "SelectEkSecenekDeger",
                new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu),
                new XElement(TempuriNamespace + "EksecenekGroupID", grupId));

            var respDegerXml = await SendSoapRawRequestAsync("SelectEkSecenekDeger", bodyDeger, cancellationToken);
            var docDeger = XDocument.Parse(respDegerXml);

            foreach (var degerEl in docDeger.Descendants().Where(x => x.Name.LocalName == "EkSecenekDeger"))
            {
                grup.Degerler.Add(new TicimaxVaryasyonDeger
                {
                    Id = ParseInt(degerEl, "ID"),
                    Deger = ParseString(degerEl, "Tanim") // Tanim is the value text (e.g. "Mavi")
                });
            }

            result.Add(grup);
        }

        _logger.LogInformation("Fetched {Count} variation groups from Ticimax.", result.Count);
        return result;
    }

    // ───────────────────────── Product ─────────────────────────

    public async Task<IEnumerable<XElement>> SelectUrunlerAsync(int? targetTedarikciId = null, CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        // Build the UrunFiltre – only fetch products for the given supplier
        var filterElement = new XElement(TempuriNamespace + "f");
        filterElement.Add(new XElement(DataContractNamespace + "Aktif", -1)); // -1 = all active states

        if (targetTedarikciId.HasValue)
        {
            filterElement.Add(new XElement(DataContractNamespace + "TedarikciID", targetTedarikciId.Value));
        }

        var body = new XElement(TempuriNamespace + "SelectUrun",
            new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu),
            filterElement,
            new XElement(TempuriNamespace + "s",
                new XElement(DataContractNamespace + "BaslangicIndex", 0),
                new XElement(DataContractNamespace + "KayitSayisi", 500),
                new XElement(DataContractNamespace + "SiralamaDegeri", "Id"),
                new XElement(DataContractNamespace + "SiralamaYonu", "Desc")
            ));

        var action = "SelectUrun";
        var responseContent = await SendSoapRawRequestAsync(action, body, cancellationToken);
        var doc = XDocument.Parse(responseContent);
        
        // Search for <UrunKarti> elements in the response
        var resultList = doc.Descendants().Where(x => x.Name.LocalName == "UrunKarti").ToList();

        _logger.LogInformation("Fetched {Count} products from Ticimax SelectUrun (TedarikciID filter: {FilterId}).",
            resultList.Count, targetTedarikciId?.ToString() ?? "none");
        return resultList;
    }

    public async Task<int> SaveProductAsync(string productXmlBody, CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        var body = XElement.Parse(productXmlBody);

        return await SendSoapRequestAsync(
            action: "SaveUrun",
            body: body,
            resultElementName: "SaveUrunResult",
            cancellationToken: cancellationToken);
    }

    public async Task DeleteProductAsync(int ticimaxUrunKartiId, CancellationToken cancellationToken = default)
    {
        EnsureUyeKodu();

        var body = new XElement(TempuriNamespace + "DeleteUrunKarti",
            new XElement(TempuriNamespace + "UyeKodu", _options.UyeKodu),
            new XElement(TempuriNamespace + "UrunKartiID", ticimaxUrunKartiId));

        await SendSoapVoidRequestAsync("DeleteUrunKarti", body, cancellationToken);
    }

    // ───────────────────────── Helpers ─────────────────────────

    private void EnsureUyeKodu()
    {
        if (string.IsNullOrWhiteSpace(_options.UyeKodu))
            throw new InvalidOperationException("Ticimax UyeKodu is not configured.");
    }

    private static int ParseInt(XElement parent, string localName)
    {
        var el = parent.Elements().FirstOrDefault(x => x.Name.LocalName == localName);
        return el is not null && int.TryParse(el.Value, out var v) ? v : 0;
    }

    private static string ParseString(XElement parent, string localName)
    {
        var el = parent.Elements().FirstOrDefault(x => x.Name.LocalName == localName);
        return el?.Value ?? string.Empty;
    }

    private static bool ParseBool(XElement parent, string localName)
    {
        var el = parent.Elements().FirstOrDefault(x => x.Name.LocalName == localName);
        return el is not null && bool.TryParse(el.Value, out var v) && v;
    }

    private async Task SendSoapVoidRequestAsync(
        string action,
        XElement body,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ServiceUrl))
            throw new InvalidOperationException("Ticimax ServiceUrl is not configured.");

        var envelope = BuildEnvelope(body);

        using var request = new HttpRequestMessage(HttpMethod.Post, _options.ServiceUrl);
        request.Headers.Add("SOAPAction", $"http://tempuri.org/IUrunServis/{action}");
        request.Content = new StringContent(envelope.ToString(SaveOptions.DisableFormatting));
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/xml")
        {
            CharSet = "utf-8"
        };

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var responseXml = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Ticimax {action} HTTP {(int)response.StatusCode}: {responseXml}");
    }

    private async Task<string> SendSoapRawRequestAsync(
        string action,
        XElement body,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ServiceUrl))
            throw new InvalidOperationException("Ticimax ServiceUrl is not configured.");

        var envelope = BuildEnvelope(body);

        using var request = new HttpRequestMessage(HttpMethod.Post, _options.ServiceUrl);
        request.Headers.Add("SOAPAction", $"http://tempuri.org/IUrunServis/{action}");
        request.Content = new StringContent(envelope.ToString(SaveOptions.DisableFormatting));
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/xml")
        {
            CharSet = "utf-8"
        };

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var responseXml = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Ticimax {action} HTTP {(int)response.StatusCode}: {responseXml}");

        return responseXml;
    }

    private async Task<int> SendSoapRequestAsync(
        string action,
        XElement body,
        string resultElementName,
        CancellationToken cancellationToken)
    {
        var responseXml = await SendSoapRawRequestAsync(action, body, cancellationToken);

        var doc = XDocument.Parse(responseXml);
        var resultElement = doc.Descendants().FirstOrDefault(x => x.Name.LocalName == resultElementName);

        if (resultElement is null)
            throw new InvalidOperationException($"Ticimax {action} response did not include {resultElementName}.");

        if (!int.TryParse(resultElement.Value, out var parsedResult))
            throw new InvalidOperationException($"Ticimax {action} response result is not numeric: '{resultElement.Value}'.");

        return parsedResult;
    }

    private XDocument BuildEnvelope(XElement body)
    {
        return new XDocument(
            new XElement(SoapNamespace + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", SoapNamespace),
                new XAttribute(XNamespace.Xmlns + "tem", TempuriNamespace),
                new XAttribute(XNamespace.Xmlns + "dat", DataContractNamespace),
                new XAttribute(XNamespace.Xmlns + "i", InstanceNamespace),
                new XElement(SoapNamespace + "Body", body)));
    }
}

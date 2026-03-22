using System.Xml.Linq;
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

    public TicimaxProvisioningGateway(IOptions<TicimaxOptions> options)
    {
        _options = options.Value;
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds))
        };
    }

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
        {
            throw new InvalidOperationException("Ticimax brand create returned an invalid id.");
        }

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
        {
            throw new InvalidOperationException("Ticimax supplier create returned an invalid id.");
        }

        return createdSupplierId;
    }

    private void EnsureUyeKodu()
    {
        if (string.IsNullOrWhiteSpace(_options.UyeKodu))
        {
            throw new InvalidOperationException("Ticimax UyeKodu is not configured.");
        }
    }

    private async Task<int> SendSoapRequestAsync(
        string action,
        XElement body,
        string resultElementName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ServiceUrl))
        {
            throw new InvalidOperationException("Ticimax ServiceUrl is not configured.");
        }

        var envelope = new XDocument(
            new XElement(SoapNamespace + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", SoapNamespace),
                new XAttribute(XNamespace.Xmlns + "tem", TempuriNamespace),
                new XAttribute(XNamespace.Xmlns + "dat", DataContractNamespace),
                new XAttribute(XNamespace.Xmlns + "i", InstanceNamespace),
                new XElement(SoapNamespace + "Body", body)));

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
        {
            throw new InvalidOperationException($"Ticimax {action} HTTP {(int)response.StatusCode}: {responseXml}");
        }

        var doc = XDocument.Parse(responseXml);
        var resultElement = doc.Descendants().FirstOrDefault(x => x.Name.LocalName == resultElementName);

        if (resultElement is null)
        {
            throw new InvalidOperationException($"Ticimax {action} response did not include {resultElementName}.");
        }

        if (!int.TryParse(resultElement.Value, out var parsedResult))
        {
            throw new InvalidOperationException($"Ticimax {action} response result is not numeric: '{resultElement.Value}'.");
        }

        return parsedResult;
    }
}

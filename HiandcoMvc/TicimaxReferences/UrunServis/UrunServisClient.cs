using System.ServiceModel;

namespace HiandcoMvc.TicimaxReferences.UrunServis;

///<summary>
/// Manual WCF-style proxy for Ticimax UrunServis.
/// Replace with a proper Connected-Service / svcutil-generated proxy
/// once you have the actual WSDL endpoint URL.
///
/// Current SOAP endpoint placeholder:
///   https://hiandco.tr/Servis/UrunServis.svc
///</summary>
public class UrunServisClient : ICommunicationObject
{
    // ----- Service operations ------------------------------------------------

    /// <summary>
    /// Creates or updates a Marka (brand) on Ticimax.
    /// Returns the newly created brand ID.
    /// </summary>
    public int SaveMarka(string uyeKodu, Marka marka)
    {
        // TODO: Replace with real SOAP call once WSDL proxy is generated.
        throw new NotImplementedException(
            "Ticimax UrunServis proxy is a stub. " +
            "Generate a Connected Service from the WSDL or implement the SOAP call.");
    }

    /// <summary>
    /// Creates or updates a Tedarikci (supplier) on Ticimax.
    /// Returns the newly created supplier ID.
    /// </summary>
    public int SaveTedarikci(string uyeKodu, Tedarikci tedarikci)
    {
        // TODO: Replace with real SOAP call once WSDL proxy is generated.
        throw new NotImplementedException(
            "Ticimax UrunServis proxy is a stub. " +
            "Generate a Connected Service from the WSDL or implement the SOAP call.");
    }

    // ----- ICommunicationObject implementation (minimal) ---------------------

    public CommunicationState State { get; private set; } = CommunicationState.Opened;

    public event EventHandler? Closed;
#pragma warning disable CS0067 // Events never used in stub — will be used by real WCF proxy
    public event EventHandler? Closing;
    public event EventHandler? Faulted;
    public event EventHandler? Opened;
    public event EventHandler? Opening;
#pragma warning restore CS0067

    public void Abort()
    {
        State = CommunicationState.Closed;
    }

    public void Close()
    {
        State = CommunicationState.Closed;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    public void Close(TimeSpan timeout)
    {
        Close();
    }

    public void Open()
    {
        State = CommunicationState.Opened;
        Opened?.Invoke(this, EventArgs.Empty);
    }

    public void Open(TimeSpan timeout)
    {
        Open();
    }

    public IAsyncResult BeginClose(AsyncCallback? callback, object? state) =>
        Task.CompletedTask;

    public IAsyncResult BeginClose(TimeSpan timeout, AsyncCallback? callback, object? state) =>
        Task.CompletedTask;

    public IAsyncResult BeginOpen(AsyncCallback? callback, object? state) =>
        Task.CompletedTask;

    public IAsyncResult BeginOpen(TimeSpan timeout, AsyncCallback? callback, object? state) =>
        Task.CompletedTask;

    public void EndClose(IAsyncResult result) { }
    public void EndOpen(IAsyncResult result) { }
}

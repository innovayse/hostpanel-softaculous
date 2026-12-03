using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Softaculous.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a stub NOC server
/// behind a fake transport, a recording logger and a clock the test controls. It also builds the contexts the tests send.
/// The host name is the real one of the API, as the plugin sends nothing anywhere else; the stub answers in its place.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The host name of the saved server: the API's own, which the stub answers.
    /// </summary>
    public const string Host = "www.softaculous.com";

    /// <summary>
    /// The product every sample order is for.
    /// </summary>
    public const string ProductId = "vps";

    /// <summary>
    /// The server type of <see cref="ProductId"/>.
    /// </summary>
    public const string ServerType = "2";

    /// <summary>
    /// The address every sample licence is for; a public address that stands for no real server.
    /// </summary>
    public const string SampleIp = "11.44.22.11";

    /// <summary>
    /// A second address, for a move.
    /// </summary>
    public const string OtherIp = "11.44.22.12";

    /// <summary>
    /// The host's reference of the sample service.
    /// </summary>
    public const string Reference = "service-42";

    /// <summary>
    /// The moment the clock starts at.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Initializes the harness with an empty account.
    /// </summary>
    public ProviderHarness()
    {
        Stub = new StubSoftaculousServer();
        Transport = new FakePanelTransport(Stub);
        Log = new RecordingLogger<SoftaculousProvisioningProvider>();
        Clock = new FakeTimeProvider(Now);
        Provider = new SoftaculousProvisioningProvider(new ConfigurationBuilder().Build(), Log, Transport, Clock);
    }

    /// <summary>
    /// Gets the stub NOC server.
    /// </summary>
    public StubSoftaculousServer Stub { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<SoftaculousProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the clock.
    /// </summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public SoftaculousProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the saved server of the stub, reached over HTTPS on the default port.
    /// </summary>
    /// <param name="user">The NOC user name.</param>
    /// <param name="password">The NOC password.</param>
    /// <param name="useSsl">The server's SSL setting.</param>
    /// <param name="host">The host name of the server record.</param>
    /// <param name="port">The port of the server record, or <see langword="null"/> for the default.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(
        string? user = StubSoftaculousServer.User,
        string? password = StubSoftaculousServer.Password,
        bool useSsl = true,
        string host = Host,
        int? port = null)
    {
        return new PanelServerConnection(7, "reseller-one", host, null, port, useSsl, user, null, null, null, password);
    }

    /// <summary>
    /// Builds the service of a reference.
    /// </summary>
    /// <param name="reference">The licence's reference, or <see langword="null"/> for an order.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? reference)
    {
        return new PanelService(42, reference);
    }

    /// <summary>
    /// Reads an address as the host does.
    /// </summary>
    /// <param name="text">The address or host name.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="InvalidOperationException">The text is not an acceptable address.</exception>
    public static LicenceBinding Binding(string text)
    {
        return LicenceBinding.TryParse(text, out var binding)
            ? binding
            : throw new InvalidOperationException("The sample address is not acceptable.");
    }

    /// <summary>
    /// Builds an order for the sample client.
    /// </summary>
    /// <param name="address">The address or host name to bind to.</param>
    /// <param name="product">The product id.</param>
    /// <param name="reference">The host's reference of the service.</param>
    /// <param name="server">The saved server, or <see langword="null"/> for the sample one.</param>
    /// <returns>The context.</returns>
    public static LicenceIssueContext Issue(
        string address = SampleIp,
        string product = ProductId,
        string reference = Reference,
        PanelServerConnection? server = null)
    {
        return new LicenceIssueContext(
            server ?? Server(),
            Service(null),
            new PanelClientRef("client-1", "owner@example.test", "Sample Client"),
            product,
            Binding(address),
            reference);
    }

    /// <summary>
    /// Builds the context of a licence the host holds a reference for.
    /// </summary>
    /// <param name="licenceId">The licence id, or <see langword="null"/> when the host has none.</param>
    /// <param name="server">The saved server, or <see langword="null"/> for the sample one.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext On(string? licenceId, PanelServerConnection? server = null)
    {
        return new PanelAccountContext(server ?? Server(), Service(licenceId));
    }

    /// <summary>
    /// Builds a move of a licence to an address.
    /// </summary>
    /// <param name="licenceId">The licence id, or <see langword="null"/> when the host has none.</param>
    /// <param name="address">The address or host name to move to.</param>
    /// <returns>The context.</returns>
    public static LicenceRebindContext Rebind(string? licenceId, string address)
    {
        return new LicenceRebindContext(Server(), Service(licenceId), ProductId, Binding(address), Reference);
    }

    /// <summary>
    /// Builds the cancel of a licence.
    /// </summary>
    /// <param name="licenceId">The licence id, or <see langword="null"/> when the host has none.</param>
    /// <returns>The context.</returns>
    public static PanelTerminateContext Cancel(string? licenceId)
    {
        return new PanelTerminateContext(Server(), Service(licenceId), "client typed words that must not reach the vendor");
    }

    /// <summary>
    /// Builds the suspend of a licence.
    /// </summary>
    /// <param name="licenceId">The licence id.</param>
    /// <returns>The context.</returns>
    public static PanelSuspendContext Suspend(string? licenceId)
    {
        return new PanelSuspendContext(Server(), Service(licenceId), "overdue");
    }
}

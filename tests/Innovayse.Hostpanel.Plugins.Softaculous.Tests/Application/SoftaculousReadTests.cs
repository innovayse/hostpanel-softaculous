using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Application;

/// <summary>
/// Reading licences and products, and the contract checks for an unknown licence.
/// </summary>
public sealed class SoftaculousReadTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A licence the account holds is read well formed, with its status and term.
    /// </summary>
    [Fact]
    public async Task Get_KnownLicence_IsWellFormed()
    {
        var held = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);

        var licence = await LicenceContract.AssertLicenceIsWellFormedAsync(Harness.Provider, ProviderHarness.On(held.Id), CancellationToken.None);

        Assert.Equal(held.Id, licence.ProvisioningRef);
        Assert.Equal(ProviderHarness.ProductId, licence.ProductId);
        Assert.Equal(LicenceStatus.Active, licence.Status);
        Assert.Equal(new DateTimeOffset(2027, 1, 2, 0, 0, 0, TimeSpan.Zero), licence.ExpiresAt);
    }

    /// <summary>
    /// A cancelled licence reads as cancelled, and one whose term ended reads as expired.
    /// </summary>
    [Fact]
    public async Task Get_InactiveOrPastTerm_ReadsCancelledOrExpired()
    {
        var cancelled = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, null, active: false);
        var expired = Harness.Stub.AddLicence(ProviderHarness.OtherIp, "1", null);
        expired.Expires = "20261101";

        var first = await Harness.Provider.GetLicenceAsync(ProviderHarness.On(cancelled.Id), CancellationToken.None);
        var second = await Harness.Provider.GetLicenceAsync(ProviderHarness.On(expired.Id), CancellationToken.None);

        Assert.Equal(LicenceStatus.Cancelled, first.Value?.Status);
        Assert.Equal(LicenceStatus.Expired, second.Value?.Status);
        Assert.Equal("dedicated", second.Value?.ProductId);
    }

    /// <summary>
    /// A licence beyond the first page of the listing is found by paging.
    /// </summary>
    [Fact]
    public async Task Get_LicenceOnALaterPage_IsFound()
    {
        StubLicence? last = null;
        for (var i = 1; i <= 150; i++)
        {
            last = Harness.Stub.AddLicence("11.44.23." + i, ProviderHarness.ServerType, null);
        }

        var result = await Harness.Provider.GetLicenceAsync(ProviderHarness.On(last?.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(last?.Id, result.Value?.ProvisioningRef);
        Assert.Equal(2, Harness.Stub.Count("softaculous"));
    }

    /// <summary>
    /// A licence the account does not hold is not found by the reads, and a cancel of it is already done.
    /// </summary>
    [Fact]
    public async Task UnknownLicence_KeepsThePromiseOfTheContract()
    {
        await LicenceContract.AssertUnknownLicenceIsNotFoundAsync(
            Harness.Provider,
            ProviderHarness.On("99999"),
            ProviderHarness.ProductId,
            ProviderHarness.Binding(ProviderHarness.OtherIp),
            CancellationToken.None);
    }

    /// <summary>
    /// The products are the two documented server types, each bound to an IP address only.
    /// </summary>
    [Fact]
    public async Task ListProducts_ListsDedicatedAndVps()
    {
        var products = await LicenceContract.AssertProductsAreWellFormedAsync(
            Harness.Provider,
            new LicenceCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(new[] { "dedicated", "vps" }, products.Select(product => product.Id).ToArray());
        Assert.All(products, product => Assert.Equal(new[] { LicenceBindingKind.IpAddress }, product.Bindings.ToArray()));
    }

    /// <summary>
    /// A server record that names another host gets nothing sent: the credentials never leave for a stranger.
    /// </summary>
    [Fact]
    public async Task Get_ServerNamingAnotherHost_SendsNothing()
    {
        var server = ProviderHarness.Server(host: "noc.example.com");

        var result = await Harness.Provider.GetLicenceAsync(ProviderHarness.On("50001", server), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }
}

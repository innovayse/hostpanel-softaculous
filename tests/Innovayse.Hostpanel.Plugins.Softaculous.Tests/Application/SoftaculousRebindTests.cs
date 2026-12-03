using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Application;

/// <summary>
/// Changing the IP address of a licence.
/// </summary>
public sealed class SoftaculousRebindTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A move changes the address in place, keeps the licence id, and sends the documented fields.
    /// </summary>
    [Fact]
    public async Task Rebind_FreeAddress_MovesInPlace()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(licence.Id, result.Value?.ProvisioningRef);
        Assert.Equal(ProviderHarness.OtherIp, result.Value?.Binding.Value);
        Assert.Equal(ProviderHarness.OtherIp, licence.Ip);
        var edit = Assert.Single(Harness.Stub.Requests, request => request.Action == "softaculous_showlicense");
        Assert.Equal("1", edit.Form["editlicense"]);
        Assert.Equal(licence.Id, edit.Form["lid"]);
        Assert.Equal(ProviderHarness.OtherIp, edit.Form["ips[]"]);
    }

    /// <summary>
    /// A repeated move ends with the licence on the new address and answers a fitting outcome every time.
    /// </summary>
    [Fact]
    public async Task Rebind_Repeated_KeepsThePromiseOfTheContract()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);

        await LicenceContract.AssertRebindIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp),
            3,
            CancellationToken.None);

        Assert.Equal(1, Harness.Stub.Count("softaculous_showlicense"));
    }

    /// <summary>
    /// A move to an address that holds another active licence is refused and changes nothing.
    /// </summary>
    [Fact]
    public async Task Rebind_TargetTaken_IsRefusedAsTaken()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);
        Harness.Stub.AddLicence(ProviderHarness.OtherIp, ProviderHarness.ServerType, "another-service");

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AddressTaken, result.Reason);
        Assert.Equal(ProviderHarness.SampleIp, licence.Ip);
        Assert.Equal(0, Harness.Stub.Count("softaculous_showlicense"));
    }

    /// <summary>
    /// A move the vendor rejects is refused with <c>Other</c>.
    /// </summary>
    [Fact]
    public async Task Rebind_VendorError_IsRefused()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);
        Harness.Stub.RejectEdit = true;

        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(licence.Id, ProviderHarness.OtherIp), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>
    /// A host name is refused before anything is sent.
    /// </summary>
    [Fact]
    public async Task Rebind_Hostname_IsRefusedAsAddressInvalid()
    {
        var result = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind("50001", "server.example.com"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AddressInvalid, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }
}

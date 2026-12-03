using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Application;

/// <summary>
/// Cancelling a licence, and the suspend and unsuspend the NOC API does not have.
/// </summary>
public sealed class SoftaculousCancelTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A cancel uses the documented cancel action for the licence's address, without a refund claim.
    /// </summary>
    [Fact]
    public async Task Cancel_ActiveLicence_CancelsItWithForce()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);

        var result = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.False(licence.Active);
        var cancel = Assert.Single(Harness.Stub.Requests, request => request.Action == "softaculous_cancel");
        Assert.Equal("1", cancel.Form["cancel_license"]);
        Assert.Equal(ProviderHarness.SampleIp, cancel.Form["licip"]);
        Assert.Equal("1", cancel.Form["force"]);
        Assert.DoesNotContain(cancel.Form.Values, value => value.Contains("client typed words", StringComparison.Ordinal));
    }

    /// <summary>
    /// A cancel is safe to repeat: every call answers a fitting outcome and the vendor is asked once.
    /// </summary>
    [Fact]
    public async Task Cancel_Repeated_IsSafe()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);

        await LicenceContract.AssertCancelIsIdempotentAsync(Harness.Provider, ProviderHarness.Cancel(licence.Id), 3, CancellationToken.None);

        Assert.Equal(1, Harness.Stub.Count("softaculous_cancel"));
    }

    /// <summary>
    /// A cancel that removes the licence from the listing is a success as well.
    /// </summary>
    [Fact]
    public async Task Cancel_VendorRemovesTheLicence_Succeeds()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);
        Harness.Stub.CancelRemovesLicence = true;

        var result = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Stub.Licences);
    }

    /// <summary>
    /// A cancel the vendor rejects while the licence stays active is refused.
    /// </summary>
    [Fact]
    public async Task Cancel_VendorError_IsRefused()
    {
        var licence = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);
        Harness.Stub.RejectCancel = true;

        var result = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(licence.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.True(licence.Active);
    }

    /// <summary>
    /// A cancel without a reference is already done and sends nothing.
    /// </summary>
    [Fact]
    public async Task Cancel_WithoutReference_IsAlreadyApplied()
    {
        var result = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// Suspend and unsuspend answer <c>NotSupported</c> and send nothing: the NOC API has no such action.
    /// </summary>
    [Fact]
    public async Task SuspendAndUnsuspend_AreNotSupported()
    {
        var suspend = await Harness.Provider.SuspendLicenceAsync(ProviderHarness.Suspend("50001"), CancellationToken.None);
        var unsuspend = await Harness.Provider.UnsuspendLicenceAsync(ProviderHarness.On("50001"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, suspend.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, unsuspend.Outcome);
        Assert.Empty(Harness.Stub.Requests);
    }
}

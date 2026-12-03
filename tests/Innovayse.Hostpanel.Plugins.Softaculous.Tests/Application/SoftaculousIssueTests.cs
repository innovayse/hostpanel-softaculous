using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Application;

/// <summary>
/// Ordering a licence: a new order, a duplicate order, refusals, and a vendor that fails or cannot be reached.
/// </summary>
public sealed class SoftaculousIssueTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// An order for a free address buys one licence for a month with auto renewal, bound to the address, carrying the
    /// host's reference as its notes, and sends the credentials only in the form body of a POST.
    /// </summary>
    [Fact]
    public async Task Issue_FreeAddress_BuysOneLicence()
    {
        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var licence = Assert.Single(Harness.Stub.Licences);
        Assert.NotNull(result.Value);
        Assert.Equal(licence.Id, result.Value.ProvisioningRef);
        Assert.Equal(ProviderHarness.ProductId, result.Value.ProductId);
        Assert.Equal(LicenceStatus.Active, result.Value.Status);
        Assert.Equal(new LicenceBinding(LicenceBindingKind.IpAddress, ProviderHarness.SampleIp), result.Value.Binding);
        Assert.Null(result.Value.LicenceKey);
        Assert.Equal(ProviderHarness.Reference, licence.Notes);
        Assert.Equal(ProviderHarness.ServerType, licence.Type);

        var buy = Assert.Single(Harness.Stub.Requests, request => request.Action == "softaculous_buy");
        Assert.Equal(HttpMethod.Post, buy.Method);
        Assert.Equal("https", buy.Scheme);
        Assert.Equal("www.softaculous.com", buy.Host);
        Assert.Equal(443, buy.Port);
        Assert.Equal("/clients", buy.Path);
        Assert.Equal("?ca=softaculous_buy", buy.RawQuery);
        Assert.Equal(StubSoftaculousServer.User, buy.Form["nocname"]);
        Assert.Equal(StubSoftaculousServer.Password, buy.Form["nocpass"]);
        Assert.Equal("1", buy.Form["json"]);
        Assert.Equal("1", buy.Form["purchase"]);
        Assert.Equal(ProviderHarness.SampleIp, buy.Form["ips"]);
        Assert.Equal("1M", buy.Form["toadd"]);
        Assert.Equal(ProviderHarness.ServerType, buy.Form["servertype"]);
        Assert.Equal("1", buy.Form["autorenew"]);
        Assert.Equal(ProviderHarness.Reference, buy.Form["notes"]);
    }

    /// <summary>
    /// A repeated order buys one licence and answers the same reference every time, as the SDK contract demands.
    /// </summary>
    [Fact]
    public async Task Issue_Repeated_BuysOnceAndKeepsTheReference()
    {
        var first = await LicenceContract.AssertIssueIsIdempotentAsync(Harness.Provider, ProviderHarness.Issue(), 3, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Single(Harness.Stub.Licences);
        Assert.Equal(1, Harness.Stub.Count("softaculous_buy"));
    }

    /// <summary>
    /// An order whose licence an earlier, lost attempt already bought answers <c>AlreadyApplied</c> and buys nothing.
    /// </summary>
    [Fact]
    public async Task Issue_DuplicateOfAnEarlierAttempt_AnswersAlreadyApplied()
    {
        var earlier = Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(earlier.Id, result.Value?.ProvisioningRef);
        Assert.Equal(0, Harness.Stub.Count("softaculous_buy"));
    }

    /// <summary>
    /// An address that holds another service's licence is refused with <c>AddressTaken</c> and nothing is bought.
    /// </summary>
    [Fact]
    public async Task Issue_AddressHeldByAnotherService_IsRefusedAsTaken()
    {
        Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, "another-service");

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressTaken, result.Reason);
        Assert.Equal(0, Harness.Stub.Count("softaculous_buy"));
    }

    /// <summary>
    /// A licence in force on the address with no notes carries no marker of this host, so it may be another customer's of
    /// the same reseller account: it is refused with <c>AddressTaken</c>, never answered <c>AlreadyApplied</c>.
    /// </summary>
    [Fact]
    public async Task Issue_AddressHeldByLicenceWithoutNotes_IsRefusedAsTaken()
    {
        Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, notes: null);

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressTaken, result.Reason);
        Assert.Equal(0, Harness.Stub.Count("softaculous_buy"));
    }

    /// <summary>
    /// An empty note is no marker either: the licence is refused with <c>AddressTaken</c>.
    /// </summary>
    [Fact]
    public async Task Issue_AddressHeldByLicenceWithEmptyNotes_IsRefusedAsTaken()
    {
        Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, string.Empty);

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AddressTaken, result.Reason);
        Assert.Equal(0, Harness.Stub.Count("softaculous_buy"));
    }

    /// <summary>
    /// A cancelled licence on the address does not block a new order.
    /// </summary>
    [Fact]
    public async Task Issue_AddressWithOnlyACancelledLicence_Buys()
    {
        Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference, active: false);

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, Harness.Stub.Count("softaculous_buy"));
    }

    /// <summary>
    /// A host name is refused before anything is sent: a Softaculous licence is bound to an IP address.
    /// </summary>
    [Fact]
    public async Task Issue_Hostname_IsRefusedAsAddressInvalid()
    {
        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(address: "server.example.com"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AddressInvalid, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// Softaculous licenses IPv4 addresses only, so an IPv6 address is refused before anything is sent.
    /// </summary>
    [Fact]
    public async Task Issue_Ipv6Address_IsRefusedAsAddressInvalid()
    {
        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(address: "2606:4700:4700::1111"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AddressInvalid, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// A binding built with the public constructor instead of the shared parser is checked again: a private or malformed
    /// value marked as an IP address is refused before anything is sent.
    /// </summary>
    /// <param name="value">The forged value.</param>
    [Theory]
    [InlineData("10.0.0.5")]
    [InlineData("127.0.0.1")]
    [InlineData("1.2.3.4&force=1")]
    [InlineData("")]
    public async Task Issue_BindingThatSkippedTheSharedRule_IsRefusedAsAddressInvalid(string value)
    {
        var context = ProviderHarness.Issue() with { Binding = new LicenceBinding(LicenceBindingKind.IpAddress, value) };

        var result = await Harness.Provider.IssueLicenceAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AddressInvalid, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// The vendor's ips filter is a search, so a licence on a neighbouring address (11.44.22.110 for 11.44.22.11) is listed
    /// too; it neither makes the address look taken nor stops the order.
    /// </summary>
    [Fact]
    public async Task Issue_NeighbourAddressListedBySearch_IsIgnored()
    {
        Harness.Stub.IpFilterIsSearch = true;
        Harness.Stub.AddLicence(ProviderHarness.SampleIp + "0", ProviderHarness.ServerType, "another-service");

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, Harness.Stub.Count("softaculous_buy"));
    }

    /// <summary>
    /// A product the plugin does not sell is refused before anything is sent.
    /// </summary>
    [Fact]
    public async Task Issue_UnknownProduct_IsRefusedAsPackageUnknown()
    {
        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(product: "webuzo"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Stub.Requests);
    }

    /// <summary>
    /// A purchase the vendor answers with an error is refused with <c>Other</c>, without the vendor's sentence anywhere.
    /// </summary>
    [Fact]
    public async Task Issue_VendorError_IsRefusedWithoutTheVendorText()
    {
        Harness.Stub.RejectBuy = true;

        var result = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Stub.Licences);
        Assert.DoesNotContain(SoftaculousReplies.VendorSentence, result.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Harness.Log.Lines, line => line.Contains(SoftaculousReplies.VendorSentence, StringComparison.Ordinal));
    }

    /// <summary>
    /// A purchase the vendor accepted but does not list yet is an unknown outcome: it is thrown so the service stays
    /// pending, and the retry finds the licence instead of buying again.
    /// </summary>
    [Fact]
    public async Task Issue_AcceptedButNotListed_ThrowsAndTheRetryDoesNotBuyAgain()
    {
        Harness.Stub.BuyNotListedYet = true;

        var thrown = await Assert.ThrowsAsync<SoftaculousApiException>(
            () => Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None));
        Assert.Equal(SoftaculousFailureKind.Unexpected, thrown.Kind);

        Harness.Stub.AddLicence(ProviderHarness.SampleIp, ProviderHarness.ServerType, ProviderHarness.Reference);
        var retry = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(1, Harness.Stub.Count("softaculous_buy"));
    }

    /// <summary>
    /// A vendor that cannot be reached is thrown, never reported as issued, and the exception hides the transport's text.
    /// </summary>
    [Fact]
    public async Task Issue_VendorUnreachable_ThrowsSoTheServiceStaysPending()
    {
        Harness.Stub.Unreachable = true;

        var thrown = await Assert.ThrowsAsync<SoftaculousApiException>(
            () => Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None));

        Assert.Equal(SoftaculousFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("sample-host-that-must-not-leak", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A server error is thrown with its kind, so the host retries.
    /// </summary>
    [Fact]
    public async Task Issue_ServerError_IsThrown()
    {
        Harness.Stub.FailAction("softaculous", HttpStatusCode.BadGateway);

        var thrown = await Assert.ThrowsAsync<SoftaculousApiException>(
            () => Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None));

        Assert.Equal(SoftaculousFailureKind.ServerError, thrown.Kind);
        Assert.Equal(0, Harness.Stub.Count("softaculous_buy"));
    }
}

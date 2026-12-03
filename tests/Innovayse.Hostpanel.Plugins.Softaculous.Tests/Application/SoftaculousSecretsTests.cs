using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Application;

/// <summary>
/// The credentials and the licence key never reach an address, a result, an exception message or a log line.
/// </summary>
public sealed class SoftaculousSecretsTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A full life cycle keeps the password out of every address, result and log line, and the licence key out of every
    /// result.
    /// </summary>
    [Fact]
    public async Task LifeCycle_NeverExposesTheCredentialsOrTheKey()
    {
        Harness.Stub.RejectCancel = true;
        var issued = await Harness.Provider.IssueLicenceAsync(ProviderHarness.Issue(), CancellationToken.None);
        var reference = issued.Value?.ProvisioningRef;
        var read = await Harness.Provider.GetLicenceAsync(ProviderHarness.On(reference), CancellationToken.None);
        var moved = await Harness.Provider.RebindLicenceAsync(ProviderHarness.Rebind(reference, ProviderHarness.OtherIp), CancellationToken.None);
        var cancelled = await Harness.Provider.CancelLicenceAsync(ProviderHarness.Cancel(reference), CancellationToken.None);
        var key = Assert.Single(Harness.Stub.Licences).Key;

        foreach (var result in new object[] { issued, read, moved, cancelled })
        {
            LicenceContract.AssertHidesSecrets(result, StubSoftaculousServer.Password, key);
        }

        Assert.All(Harness.Stub.Requests, request => Assert.DoesNotContain(StubSoftaculousServer.Password, request.RawQuery, StringComparison.Ordinal));
        Assert.All(Harness.Stub.Requests, request => Assert.DoesNotContain("nocpass", request.RawQuery, StringComparison.Ordinal));
        Assert.DoesNotContain(Harness.Log.Lines, line => line.Contains(StubSoftaculousServer.Password, StringComparison.Ordinal));
        Assert.DoesNotContain(Harness.Log.Lines, line => line.Contains(key, StringComparison.Ordinal));
        Assert.DoesNotContain(Harness.Log.Lines, line => line.Contains(SoftaculousReplies.VendorSentence, StringComparison.Ordinal));
    }

    /// <summary>
    /// An exception of the plugin carries no credential and no vendor text.
    /// </summary>
    [Fact]
    public async Task Exception_CarriesNoSecret()
    {
        Harness.Stub.FailAction("softaculous", System.Net.HttpStatusCode.InternalServerError);

        var thrown = await Assert.ThrowsAsync<SoftaculousApiException>(
            () => Harness.Provider.GetLicenceAsync(ProviderHarness.On("50001"), CancellationToken.None));

        Assert.DoesNotContain(StubSoftaculousServer.Password, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(StubSoftaculousServer.User, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(SoftaculousReplies.VendorSentence, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The endpoint prints no credential.
    /// </summary>
    [Fact]
    public void Endpoint_ToString_HidesTheCredentials()
    {
        var endpoint = SoftaculousEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.DoesNotContain(StubSoftaculousServer.Password, endpoint.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(StubSoftaculousServer.User, endpoint.ToString(), StringComparison.Ordinal);
    }
}

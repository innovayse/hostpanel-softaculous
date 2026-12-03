using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Application;

/// <summary>
/// The connection test with the saved reseller credentials.
/// </summary>
public sealed class SoftaculousConnectionTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Working credentials connect, with a listing that changes nothing.
    /// </summary>
    [Fact]
    public async Task Test_WorkingCredentials_Connects()
    {
        var result = await LicenceContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        var probe = Assert.Single(Harness.Stub.Requests);
        Assert.Equal("softaculous", probe.Action);
    }

    /// <summary>
    /// Wrong credentials, answered with an error body or with HTTP 401, fail authentication.
    /// </summary>
    /// <param name="withHttp">Whether the stub refuses with HTTP 401.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Test_WrongPassword_FailsAuthentication(bool withHttp)
    {
        Harness.Stub.RefuseCredentialsWithHttp = withHttp;

        var result = await Harness.Provider.TestLicenceConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(password: "wrong-password")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A vendor that cannot be reached is an answer, not an exception.
    /// </summary>
    [Fact]
    public async Task Test_Unreachable_AnswersUnreachable()
    {
        Harness.Stub.Unreachable = true;

        var result = await LicenceContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A server record without SSL, without credentials or on another port is not configured, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Test_UnusableRecord_IsNotConfigured()
    {
        PanelServerConnection[] servers =
        [
            ProviderHarness.Server(useSsl: false),
            ProviderHarness.Server(password: null),
            ProviderHarness.Server(user: " "),
            ProviderHarness.Server(port: 8443),
        ];

        foreach (var server in servers)
        {
            var result = await Harness.Provider.TestLicenceConnectionAsync(new PanelTestConnectionContext(server), CancellationToken.None);
            Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        }

        Assert.Empty(Harness.Stub.Requests);
    }
}

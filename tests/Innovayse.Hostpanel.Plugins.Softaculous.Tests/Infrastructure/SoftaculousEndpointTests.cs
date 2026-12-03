using Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Infrastructure;

/// <summary>
/// Where the credentials may go and how they are sent.
/// </summary>
public sealed class SoftaculousEndpointTests
{
    /// <summary>
    /// Only the API's own host over SSL on the standard port gets an endpoint.
    /// </summary>
    /// <param name="host">The host name of the record.</param>
    /// <param name="port">The port of the record.</param>
    /// <param name="useSsl">The SSL setting of the record.</param>
    /// <param name="expected">Whether an endpoint is built.</param>
    [Theory]
    [InlineData("www.softaculous.com", null, true, true)]
    [InlineData("WWW.Softaculous.com", 443, true, true)]
    [InlineData("www.softaculous.com", null, false, false)]
    [InlineData("www.softaculous.com", 80, true, false)]
    [InlineData("softaculous.com", null, true, false)]
    [InlineData("noc.example.com", null, true, false)]
    public void TryCreate_OnlyTheApiHost(string host, int? port, bool useSsl, bool expected)
    {
        var endpoint = SoftaculousEndpoint.TryCreate(ProviderHarness.Server(host: host, port: port, useSsl: useSsl));

        Assert.Equal(expected, endpoint is not null);
    }

    /// <summary>
    /// The address carries the action only; the credentials are form fields.
    /// </summary>
    [Fact]
    public void Resolve_CarriesOnlyTheAction()
    {
        var endpoint = SoftaculousEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.Equal("https://www.softaculous.com/clients?ca=softaculous_buy", endpoint.Resolve("softaculous_buy").AbsoluteUri);
        Assert.Equal(
            new[] { "nocname", "nocpass" },
            endpoint.CredentialFields().Select(pair => pair.Key).ToArray());
    }

    /// <summary>
    /// A credential with a control character is refused.
    /// </summary>
    [Fact]
    public void TryCreate_ControlCharacterInPassword_IsRefused()
    {
        Assert.Null(SoftaculousEndpoint.TryCreate(ProviderHarness.Server(password: "pass\nword")));
    }
}

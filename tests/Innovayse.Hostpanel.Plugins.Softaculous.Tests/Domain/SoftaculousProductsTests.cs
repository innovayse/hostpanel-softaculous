using Innovayse.Hostpanel.Plugins.Softaculous.Domain;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Domain;

/// <summary>
/// The fixed products and the server types the documentation defines.
/// </summary>
public sealed class SoftaculousProductsTests
{
    /// <summary>
    /// The dedicated product is server type 1 and the VPS product is server type 2.
    /// </summary>
    [Fact]
    public void Products_MapToTheDocumentedServerTypes()
    {
        Assert.Equal("1", SoftaculousProducts.ById("dedicated")?.ServerType);
        Assert.Equal("2", SoftaculousProducts.ById("VPS")?.ServerType);
        Assert.Equal("vps", SoftaculousProducts.ByServerType("2")?.Id);
    }

    /// <summary>
    /// An id or a type the plugin does not know finds nothing.
    /// </summary>
    [Fact]
    public void Products_UnknownIdOrType_FindsNothing()
    {
        Assert.Null(SoftaculousProducts.ById("webuzo"));
        Assert.Null(SoftaculousProducts.ById(null));
        Assert.Null(SoftaculousProducts.ByServerType("3"));
    }

    /// <summary>
    /// A licence is live while it is active and its term has not ended.
    /// </summary>
    [Fact]
    public void Licence_IsLive_FollowsActiveAndTerm()
    {
        var today = new DateOnly(2026, 12, 2);
        var licence = new SoftaculousLicence("1", "11.44.22.11", "2", true, today, null);

        Assert.True(licence.IsLive(today));
        Assert.False(licence.IsLive(today.AddDays(1)));
        Assert.False((licence with { Active = false }).IsLive(today));
        Assert.True((licence with { ExpiresOn = null }).IsLive(today));
    }
}

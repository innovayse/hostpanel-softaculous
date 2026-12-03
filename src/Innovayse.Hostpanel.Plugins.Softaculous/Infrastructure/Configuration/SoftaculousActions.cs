namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;

/// <summary>
/// The values of the <c>ca</c> argument that select a NOC API action, as the "NOC API" page of the Softaculous
/// documentation lists them.
/// </summary>
internal static class SoftaculousActions
{
    /// <summary>
    /// List the licences of the account.
    /// </summary>
    public const string List = "softaculous";

    /// <summary>
    /// Purchase or renew a licence.
    /// </summary>
    public const string Buy = "softaculous_buy";

    /// <summary>
    /// Show a licence; with <c>editlicense</c>, change its IP address.
    /// </summary>
    public const string EditIp = "softaculous_showlicense";

    /// <summary>
    /// Cancel a licence.
    /// </summary>
    public const string Cancel = "softaculous_cancel";
}

namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain;

/// <summary>
/// Where the Softaculous NOC API answers. The API has one address; the plugin sends the reseller credentials nowhere else.
/// </summary>
public static class SoftaculousConnectionDefaults
{
    /// <summary>
    /// The host name of the NOC API.
    /// </summary>
    public const string Host = "www.softaculous.com";

    /// <summary>
    /// The HTTPS port of the NOC API.
    /// </summary>
    public const int Port = 443;

    /// <summary>
    /// The path every NOC API call is posted to; the action is chosen by the <c>ca</c> argument.
    /// </summary>
    public const string Path = "clients";
}

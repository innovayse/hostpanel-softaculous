namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls, used in log lines and exception messages. They are fixed words, never platform text.
/// </summary>
internal static class SoftaculousOperations
{
    /// <summary>
    /// Listing licences.
    /// </summary>
    public const string ListLicences = "list licences";

    /// <summary>
    /// Buying a licence.
    /// </summary>
    public const string BuyLicence = "buy licence";

    /// <summary>
    /// Changing the IP address of a licence.
    /// </summary>
    public const string EditIp = "change licence ip";

    /// <summary>
    /// Cancelling a licence.
    /// </summary>
    public const string CancelLicence = "cancel licence";
}

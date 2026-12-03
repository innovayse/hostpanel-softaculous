namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;

/// <summary>
/// The argument names and fixed values of the NOC API actions the plugin uses, as the "NOC API" page of the Softaculous
/// documentation names them.
/// </summary>
internal static class SoftaculousFields
{
    /// <summary>
    /// The query argument that selects the action.
    /// </summary>
    public const string Action = "ca";

    /// <summary>
    /// The NOC user name; sent in the form body only.
    /// </summary>
    public const string NocName = "nocname";

    /// <summary>
    /// The NOC password. Secret: sent in the form body only.
    /// </summary>
    public const string NocPass = "nocpass";

    /// <summary>
    /// The flag that asks for a JSON answer.
    /// </summary>
    public const string Json = "json";

    /// <summary>
    /// The IP address of a purchase, of a listing filter, and (as <c>ips[]</c>) of an IP change.
    /// </summary>
    public const string Ips = "ips";

    /// <summary>
    /// The new IP address of an IP change.
    /// </summary>
    public const string IpsArray = "ips[]";

    /// <summary>
    /// The trigger of a purchase.
    /// </summary>
    public const string Purchase = "purchase";

    /// <summary>
    /// The period a purchase adds, such as <c>1M</c>.
    /// </summary>
    public const string ToAdd = "toadd";

    /// <summary>
    /// The server type of a purchase: <c>1</c> dedicated, <c>2</c> VPS.
    /// </summary>
    public const string ServerType = "servertype";

    /// <summary>
    /// Whether the vendor renews the licence by itself: <c>1</c> on, <c>0</c> off.
    /// </summary>
    public const string AutoRenew = "autorenew";

    /// <summary>
    /// The notes of a purchase.
    /// </summary>
    public const string Notes = "notes";

    /// <summary>
    /// The licence id of an IP change.
    /// </summary>
    public const string LicenceId = "lid";

    /// <summary>
    /// The trigger of an IP change.
    /// </summary>
    public const string EditLicence = "editlicense";

    /// <summary>
    /// The IP address that names the licence of a cancel.
    /// </summary>
    public const string LicenceIp = "licip";

    /// <summary>
    /// The trigger of a cancel.
    /// </summary>
    public const string CancelLicence = "cancel_license";

    /// <summary>
    /// Cancel without claiming a refund.
    /// </summary>
    public const string Force = "force";

    /// <summary>
    /// The offset of the first licence a listing returns, from 0.
    /// </summary>
    public const string Start = "start";

    /// <summary>
    /// How many licences a listing returns.
    /// </summary>
    public const string Length = "len";

    /// <summary>
    /// The value that switches a flag on.
    /// </summary>
    public const string On = "1";

    /// <summary>
    /// The period every purchase adds: one month. The vendor's auto renewal extends it month by month while the service
    /// lives, and a cancel ends it.
    /// </summary>
    public const string OneMonth = "1M";
}

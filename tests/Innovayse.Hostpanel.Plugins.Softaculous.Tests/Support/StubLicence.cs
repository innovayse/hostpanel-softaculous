namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

/// <summary>
/// A licence the stub NOC server holds. Synthetic: no real address, id, key or note.
/// </summary>
internal sealed class StubLicence
{
    /// <summary>
    /// Gets or sets the licence id (<c>lid</c>).
    /// </summary>
    public required string Id { get; set; }

    /// <summary>
    /// Gets or sets the licence key; the plugin must never return or log it.
    /// </summary>
    public required string Key { get; set; }

    /// <summary>
    /// Gets or sets the IP address the licence is bound to.
    /// </summary>
    public required string Ip { get; set; }

    /// <summary>
    /// Gets or sets the server type, <c>1</c> dedicated or <c>2</c> VPS.
    /// </summary>
    public required string Type { get; set; }

    /// <summary>
    /// Gets or sets the notes, or <see langword="null"/> for none.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether the licence is active.
    /// </summary>
    public bool Active { get; set; } = true;

    /// <summary>
    /// Gets or sets the end of the paid term, as <c>YYYYMMDD</c>.
    /// </summary>
    public string Expires { get; set; } = "20270102";
}

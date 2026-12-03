namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain;

/// <summary>
/// A licence of the reseller account as the NOC API lists it. The licence key is deliberately not read: a Softaculous
/// licence is checked by its IP address and the plugin never needs the key, so nothing here is a secret.
/// </summary>
/// <param name="LicenceId">The licence id the NOC API assigned (<c>lid</c>). Not empty.</param>
/// <param name="Ip">The IP address the licence is bound to. Not empty.</param>
/// <param name="ServerType">The server type of the licence (<c>1</c> dedicated, <c>2</c> VPS), or <see langword="null"/> when the answer has none.</param>
/// <param name="Active">Whether the NOC API reports the licence as active.</param>
/// <param name="ExpiresOn">The day the paid term ends, when the answer has one; otherwise <see langword="null"/>.</param>
/// <param name="Notes">The notes stored on the licence, or <see langword="null"/> when the answer has none.</param>
public sealed record SoftaculousLicence(
    string LicenceId,
    string Ip,
    string? ServerType,
    bool Active,
    DateOnly? ExpiresOn,
    string? Notes)
{
    /// <summary>
    /// Tells whether the licence is in force on a day: reported active and its term not ended before that day.
    /// </summary>
    /// <param name="today">The current day, in UTC.</param>
    /// <returns><see langword="true"/> when the licence is in force.</returns>
    public bool IsLive(DateOnly today)
    {
        return Active && !IsExpired(today);
    }

    /// <summary>
    /// Tells whether the paid term of the licence ended before a day.
    /// </summary>
    /// <param name="today">The current day, in UTC.</param>
    /// <returns><see langword="true"/> when the term has ended.</returns>
    public bool IsExpired(DateOnly today)
    {
        return ExpiresOn is { } end && end < today;
    }
}

using Innovayse.Hostpanel.Plugins.Softaculous.Domain;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one Softaculous NOC reseller account. Every method returns the value, or a clear, final
/// failure as a <see cref="SoftaculousResult"/>; an answer that leaves the outcome unknown (a rate limit, a server error,
/// any other client error, an answer that is too large, too slow or not a JSON object, a platform that cannot be reached)
/// is thrown as a <see cref="Domain.Exceptions.SoftaculousApiException"/>. A change answers only whether the vendor
/// reported an error: the public documentation shows no reply body for a change, so the caller reads the state afterwards.
/// </summary>
public interface ISoftaculousApi
{
    /// <summary>
    /// Lists the licences of an IP address, in whatever state the vendor lists them.
    /// </summary>
    /// <param name="ip">The IP address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licences; empty when the address has none.</returns>
    Task<SoftaculousResult<IReadOnlyList<SoftaculousLicence>>> FindByIpAsync(string ip, CancellationToken ct);

    /// <summary>
    /// Finds a licence of the account by its id. The NOC API cannot filter a listing by id, so the account's listing is
    /// read page by page until the licence is found or the listing ends.
    /// </summary>
    /// <param name="licenceId">The licence id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A list with the licence, or an empty list when the account holds no such licence.</returns>
    Task<SoftaculousResult<IReadOnlyList<SoftaculousLicence>>> FindByIdAsync(string licenceId, CancellationToken ct);

    /// <summary>
    /// Reads the first licence of the account, to prove the credentials work. Changes nothing.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a failure.</returns>
    Task<SoftaculousResult> ProbeAsync(CancellationToken ct);

    /// <summary>
    /// Buys a licence for one month with auto renewal on.
    /// </summary>
    /// <param name="ip">The IP address.</param>
    /// <param name="serverType">The server type, <c>1</c> dedicated or <c>2</c> VPS.</param>
    /// <param name="notes">The notes to store on the licence.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Rejected</c> when the vendor answered an error.</returns>
    Task<SoftaculousResult> BuyAsync(string ip, string serverType, string notes, CancellationToken ct);

    /// <summary>
    /// Changes the IP address of a licence.
    /// </summary>
    /// <param name="licenceId">The licence id.</param>
    /// <param name="newIp">The new IP address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Rejected</c> when the vendor answered an error.</returns>
    Task<SoftaculousResult> EditIpAsync(string licenceId, string newIp, CancellationToken ct);

    /// <summary>
    /// Cancels the licence of an IP address without claiming a refund.
    /// </summary>
    /// <param name="ip">The IP address of the licence.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Rejected</c> when the vendor answered an error.</returns>
    Task<SoftaculousResult> CancelAsync(string ip, CancellationToken ct);
}

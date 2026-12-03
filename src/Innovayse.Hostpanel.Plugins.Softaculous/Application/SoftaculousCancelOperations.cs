using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Softaculous.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Application;

/// <summary>
/// Cancels a licence through the NOC API's cancel action, with <c>force</c> so the vendor cancels without asking for a
/// refund claim first. It is safe to repeat: it reads the licence first, and a licence that is cancelled, expired or not
/// listed any more is already cancelled. The reply is checked against the state, because the documentation shows none.
/// </summary>
internal sealed class SoftaculousCancelOperations
{
    /// <summary>
    /// Structured logger; it never receives the credentials or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public SoftaculousCancelOperations(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Cancels a licence.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="licenceId">The licence id the host keeps, or <see langword="null"/> when it has none.</param>
    /// <param name="today">The current day, in UTC.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c> or, when the licence is still in force, <c>Refused</c>.</returns>
    public async Task<PanelActionResult> CancelAsync(ISoftaculousApi api, string? licenceId, DateOnly today, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(licenceId))
        {
            return PanelActionResult.AlreadyDone();
        }

        var held = await api.FindByIdAsync(licenceId, ct);
        if (held.Value is not { } licences)
        {
            return PanelActionResult.Refused(SoftaculousLicenceMapper.ReasonOf(held.Failure));
        }

        if (licences.Count == 0 || !licences[0].IsLive(today))
        {
            return PanelActionResult.AlreadyDone();
        }

        var cancelled = await api.CancelAsync(licences[0].Ip, ct);
        if (cancelled.Failure == SoftaculousFailure.AccessDenied)
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var again = await api.FindByIdAsync(licenceId, ct);
        if (again.Value is { } after && (after.Count == 0 || !after[0].IsLive(today)))
        {
            return PanelActionResult.Done();
        }

        _logger.LogWarning("The licence was not cancelled by Softaculous and is still active.");
        return PanelActionResult.Refused(PanelRefusalReason.Other);
    }
}

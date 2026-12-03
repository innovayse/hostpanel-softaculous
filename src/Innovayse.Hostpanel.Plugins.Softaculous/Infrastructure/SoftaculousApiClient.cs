using System.Globalization;
using Innovayse.Hostpanel.Plugins.Softaculous.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure;

/// <summary>
/// Calls one Softaculous NOC reseller account over the client the host's transport provides. Every call is a POST with a
/// form body (see <see cref="SoftaculousSender"/>). A clear refusal of the credentials is a failed result, a reply with an
/// <c>error</c> member is <c>Rejected</c>, and any other unexpected answer is thrown.
/// </summary>
internal sealed class SoftaculousApiClient : ISoftaculousApi
{
    /// <summary>
    /// Sends the calls.
    /// </summary>
    private readonly SoftaculousSender _sender;

    /// <summary>
    /// The page size and the page limit of a lookup by id.
    /// </summary>
    private readonly SoftaculousLimits _limits;

    /// <summary>
    /// Structured logger; it never receives the credentials or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the credentials to send.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read, for how long, and how a lookup pages.</param>
    public SoftaculousApiClient(HttpClient http, SoftaculousEndpoint endpoint, TimeProvider time, ILogger logger, SoftaculousLimits limits)
    {
        _sender = new SoftaculousSender(http, endpoint, logger, limits, time);
        _limits = limits;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<SoftaculousResult<IReadOnlyList<SoftaculousLicence>>> FindByIpAsync(string ip, CancellationToken ct)
    {
        var listed = await ListAsync([Pair(SoftaculousFields.Ips, ip)], ct);
        if (listed.Value is not { } licences)
        {
            return listed;
        }

        // The vendor's ips filter is a search, not an equality: 1.2.3.4 also lists 1.2.3.45. Only the licences on exactly
        // this address are answered, so a neighbour's licence never makes an address look taken or owned.
        IReadOnlyList<SoftaculousLicence> exact = licences
            .Where(licence => string.Equals(licence.Ip, ip, StringComparison.Ordinal))
            .ToList();
        return SoftaculousResult<IReadOnlyList<SoftaculousLicence>>.Accept(exact);
    }

    /// <inheritdoc/>
    public async Task<SoftaculousResult<IReadOnlyList<SoftaculousLicence>>> FindByIdAsync(string licenceId, CancellationToken ct)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var page = 0; page < _limits.MaxPages; page++)
        {
            var listed = await ListAsync(
                [
                    Pair(SoftaculousFields.Start, (page * _limits.PageSize).ToString(CultureInfo.InvariantCulture)),
                    Pair(SoftaculousFields.Length, _limits.PageSize.ToString(CultureInfo.InvariantCulture)),
                ],
                ct);
            if (listed.Value is not { } licences)
            {
                return listed;
            }

            var match = licences.FirstOrDefault(licence => string.Equals(licence.LicenceId, licenceId, StringComparison.Ordinal));
            if (match is not null)
            {
                return SoftaculousResult<IReadOnlyList<SoftaculousLicence>>.Accept([match]);
            }

            // A short page is the last one; a page with nothing new means the vendor ignores the offset.
            var fresh = licences.Count(licence => seen.Add(licence.LicenceId));
            if (licences.Count < _limits.PageSize || fresh == 0)
            {
                return SoftaculousResult<IReadOnlyList<SoftaculousLicence>>.Accept(Array.Empty<SoftaculousLicence>());
            }
        }

        throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, SoftaculousOperations.ListLicences, "the licence listing is longer than the plugin reads");
    }

    /// <inheritdoc/>
    public async Task<SoftaculousResult> ProbeAsync(CancellationToken ct)
    {
        var listed = await ListAsync([Pair(SoftaculousFields.Start, "0"), Pair(SoftaculousFields.Length, SoftaculousFields.On)], ct);
        return listed.Failure is { } failure ? SoftaculousResult.Fail(failure) : SoftaculousResult.Accept();
    }

    /// <inheritdoc/>
    public Task<SoftaculousResult> BuyAsync(string ip, string serverType, string notes, CancellationToken ct)
    {
        return ChangeAsync(
            new SoftaculousCall(
                SoftaculousOperations.BuyLicence,
                SoftaculousActions.Buy,
                [
                    Pair(SoftaculousFields.Purchase, SoftaculousFields.On),
                    Pair(SoftaculousFields.Ips, ip),
                    Pair(SoftaculousFields.ToAdd, SoftaculousFields.OneMonth),
                    Pair(SoftaculousFields.ServerType, serverType),
                    Pair(SoftaculousFields.AutoRenew, SoftaculousFields.On),
                    Pair(SoftaculousFields.Notes, notes),
                ]),
            ct);
    }

    /// <inheritdoc/>
    public Task<SoftaculousResult> EditIpAsync(string licenceId, string newIp, CancellationToken ct)
    {
        return ChangeAsync(
            new SoftaculousCall(
                SoftaculousOperations.EditIp,
                SoftaculousActions.EditIp,
                [
                    Pair(SoftaculousFields.EditLicence, SoftaculousFields.On),
                    Pair(SoftaculousFields.LicenceId, licenceId),
                    Pair(SoftaculousFields.IpsArray, newIp),
                ]),
            ct);
    }

    /// <inheritdoc/>
    public Task<SoftaculousResult> CancelAsync(string ip, CancellationToken ct)
    {
        return ChangeAsync(
            new SoftaculousCall(
                SoftaculousOperations.CancelLicence,
                SoftaculousActions.Cancel,
                [
                    Pair(SoftaculousFields.CancelLicence, SoftaculousFields.On),
                    Pair(SoftaculousFields.LicenceIp, ip),
                    Pair(SoftaculousFields.Force, SoftaculousFields.On),
                ]),
            ct);
    }

    /// <summary>
    /// Builds one argument.
    /// </summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The argument value.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// Lists licences with filters.
    /// </summary>
    /// <param name="filters">The listing arguments.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licences, or a failure.</returns>
    private async Task<SoftaculousResult<IReadOnlyList<SoftaculousLicence>>> ListAsync(
        IReadOnlyList<KeyValuePair<string, string>> filters,
        CancellationToken ct)
    {
        var call = new SoftaculousCall(SoftaculousOperations.ListLicences, SoftaculousActions.List, filters);
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return SoftaculousResult<IReadOnlyList<SoftaculousLicence>>.Fail(reply.Failure ?? SoftaculousFailure.Rejected);
        }

        if (SoftaculousWireReader.HasError(ok.Root))
        {
            _logger.LogWarning("Softaculous {Operation} was not carried out.", call.Operation);
            return SoftaculousResult<IReadOnlyList<SoftaculousLicence>>.Fail(SoftaculousFailure.Rejected);
        }

        return SoftaculousResult<IReadOnlyList<SoftaculousLicence>>.Accept(SoftaculousWireReader.ReadLicences(call.Operation, ok.Root));
    }

    /// <summary>
    /// Sends a change and answers whether the vendor reported an error. No other member of the reply is read.
    /// </summary>
    /// <param name="call">The change.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a failure.</returns>
    private async Task<SoftaculousResult> ChangeAsync(SoftaculousCall call, CancellationToken ct)
    {
        var reply = await _sender.SendAsync(call, ct);
        if (reply.Value is not { } ok)
        {
            return SoftaculousResult.Fail(reply.Failure ?? SoftaculousFailure.Rejected);
        }

        if (SoftaculousWireReader.HasError(ok.Root))
        {
            _logger.LogWarning("Softaculous {Operation} was not carried out.", call.Operation);
            return SoftaculousResult.Fail(SoftaculousFailure.Rejected);
        }

        return SoftaculousResult.Accept();
    }
}

using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Softaculous.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Application;

/// <summary>
/// Orders a licence and moves it to another IP address. An order first looks at the address, so a retry never buys a licence
/// twice: a licence in force of this service (same product, same notes) is the answer of an earlier attempt, and any other
/// licence in force on the address refuses the order with <c>AddressTaken</c>. Softaculous licences are bound to an IP
/// address only, so a host name is refused with <c>AddressInvalid</c> before anything is sent. The NOC API documentation
/// shows no reply body for a purchase or an IP change, so after each the address is read and the answer is what is there.
/// </summary>
internal sealed class SoftaculousIssueOperations
{
    /// <summary>
    /// The label used in the exception for a change the vendor accepted that does not show yet.
    /// </summary>
    private const string Operation = "issue licence";

    /// <summary>
    /// Structured logger; it never receives the credentials or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public SoftaculousIssueOperations(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Orders a licence for an IP address, or finds the one an earlier attempt ordered.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The order.</param>
    /// <param name="today">The current day, in UTC.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence, <c>AlreadyApplied</c> for the licence of an earlier attempt, or a refusal.</returns>
    /// <exception cref="SoftaculousApiException">The vendor accepted the purchase and the licence does not show yet, or the outcome is unknown.</exception>
    public async Task<ValueResult<LicenceDetails, PanelRefusalReason>> IssueAsync(
        ISoftaculousApi api,
        LicenceIssueContext context,
        DateOnly today,
        CancellationToken ct)
    {
        if (!TryReadIpv4(context.Binding, out var ip))
        {
            return Refuse(PanelRefusalReason.AddressInvalid);
        }

        if (SoftaculousProducts.ById(context.ProductId) is not { } product)
        {
            return Refuse(PanelRefusalReason.PackageUnknown);
        }

        var notes = SoftaculousNotes.For(context.Reference);
        var onAddress = await api.FindByIpAsync(ip, ct);
        if (onAddress.Value is not { } held)
        {
            return Refuse(SoftaculousLicenceMapper.ReasonOf(onAddress.Failure));
        }

        var live = held.Where(licence => licence.IsLive(today)).ToList();
        if (live.Count > 0)
        {
            return Resolve(live, product, notes, today);
        }

        var bought = await api.BuyAsync(ip, product.ServerType, notes, ct);
        if (bought.Failure == SoftaculousFailure.AccessDenied)
        {
            return Refuse(PanelRefusalReason.AccessDenied);
        }

        var after = await api.FindByIpAsync(ip, ct);
        var own = after.Value?.FirstOrDefault(licence => licence.IsLive(today) && SoftaculousLicenceMapper.BelongsTo(licence, product, notes));
        if (own is not null)
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.Done(SoftaculousLicenceMapper.ToDetails(own, today, product.Id));
        }

        if (bought.Succeeded)
        {
            // The vendor took the order but the licence is not listed yet: the outcome is unknown, so the host keeps the
            // service pending and retries, and the retry finds the licence instead of buying again.
            throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, Operation, "the purchase was accepted and the licence is not listed yet");
        }

        _logger.LogWarning("The licence purchase was not carried out by Softaculous.");
        return after.Value?.Any(licence => licence.IsLive(today)) == true
            ? Refuse(PanelRefusalReason.AddressTaken)
            : Refuse(PanelRefusalReason.Other);
    }

    /// <summary>
    /// Moves a licence to another IP address in place. The licence keeps its id, so the reference the host holds stays.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The licence and the new address.</param>
    /// <param name="today">The current day, in UTC.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence as it is now, <c>AlreadyApplied</c>, <c>NotFound</c> or a refusal.</returns>
    /// <exception cref="SoftaculousApiException">The vendor accepted the change and the licence does not show it, or the outcome is unknown.</exception>
    public async Task<ValueResult<LicenceDetails, PanelRefusalReason>> RebindAsync(
        ISoftaculousApi api,
        LicenceRebindContext context,
        DateOnly today,
        CancellationToken ct)
    {
        if (!TryReadIpv4(context.Binding, out _))
        {
            return Refuse(PanelRefusalReason.AddressInvalid);
        }

        var licenceId = context.Service.ProvisioningRef;
        if (string.IsNullOrWhiteSpace(licenceId))
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.NotFound();
        }

        var found = await api.FindByIdAsync(licenceId, ct);
        if (found.Value is not { } licences)
        {
            return Refuse(SoftaculousLicenceMapper.ReasonOf(found.Failure));
        }

        if (licences.Count == 0)
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.NotFound();
        }

        var licence = licences[0];
        if (SoftaculousLicenceMapper.IsBoundTo(licence, context.Binding))
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.AlreadyDone(SoftaculousLicenceMapper.ToDetails(licence, today, context.ProductId));
        }

        if (!licence.IsLive(today))
        {
            // A cancelled or expired licence cannot be moved; the vendor would only refuse.
            return Refuse(PanelRefusalReason.Other);
        }

        return await MoveAsync(api, context, licence, today, ct);
    }

    /// <summary>
    /// Reads the address a licence may be bound to. <see cref="LicenceBinding"/> has a public constructor, so its kind and
    /// value are checked again with the shared rule (<see cref="LicenceBinding.TryParse"/>) rather than trusted: the value
    /// must be a public unicast address in canonical form. Softaculous licenses IPv4 addresses only, so an IPv6 address is
    /// refused here too, before anything is sent.
    /// </summary>
    /// <param name="binding">The binding the host sent.</param>
    /// <param name="ip">The canonical IPv4 address when the binding is usable.</param>
    /// <returns><see langword="true"/> when the binding is a public IPv4 address.</returns>
    internal static bool TryReadIpv4(LicenceBinding binding, out string ip)
    {
        ip = string.Empty;
        if (binding.Kind != LicenceBindingKind.IpAddress
            || !LicenceBinding.TryParse(binding.Value, out var parsed)
            || parsed != binding
            || !System.Net.IPAddress.TryParse(parsed.Value, out var address)
            || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return false;
        }

        ip = parsed.Value;
        return true;
    }

    /// <summary>
    /// Builds a refusal.
    /// </summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<LicenceDetails, PanelRefusalReason> Refuse(PanelRefusalReason reason)
    {
        return ValueResult<LicenceDetails, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Decides what the licences in force on an address mean for an order: the licence of this service is the answer of an
    /// earlier attempt, anything else is somebody else's licence.
    /// </summary>
    /// <param name="live">The licences in force on the address; at least one.</param>
    /// <param name="product">The product the host ordered.</param>
    /// <param name="notes">The notes of this service.</param>
    /// <param name="today">The current day, in UTC.</param>
    /// <returns><c>AlreadyApplied</c> with the licence of this service, or <c>AddressTaken</c>.</returns>
    private static ValueResult<LicenceDetails, PanelRefusalReason> Resolve(
        IReadOnlyList<SoftaculousLicence> live,
        SoftaculousProduct product,
        string notes,
        DateOnly today)
    {
        var own = live.FirstOrDefault(licence => SoftaculousLicenceMapper.BelongsTo(licence, product, notes));
        return own is null
            ? Refuse(PanelRefusalReason.AddressTaken)
            : ValueResult<LicenceDetails, PanelRefusalReason>.AlreadyDone(SoftaculousLicenceMapper.ToDetails(own, today, product.Id));
    }

    /// <summary>
    /// Moves a licence in force to a new address, after checking the address is free.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The licence and the new address.</param>
    /// <param name="licence">The licence as the account holds it.</param>
    /// <param name="today">The current day, in UTC.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence as it is now, or a refusal.</returns>
    /// <exception cref="SoftaculousApiException">The vendor accepted the change and the licence does not show it.</exception>
    private async Task<ValueResult<LicenceDetails, PanelRefusalReason>> MoveAsync(
        ISoftaculousApi api,
        LicenceRebindContext context,
        SoftaculousLicence licence,
        DateOnly today,
        CancellationToken ct)
    {
        var atTarget = await api.FindByIpAsync(context.Binding.Value, ct);
        if (atTarget.Value is not { } target)
        {
            return Refuse(SoftaculousLicenceMapper.ReasonOf(atTarget.Failure));
        }

        if (target.Any(other => other.IsLive(today) && other.LicenceId != licence.LicenceId))
        {
            return Refuse(PanelRefusalReason.AddressTaken);
        }

        var edited = await api.EditIpAsync(licence.LicenceId, context.Binding.Value, ct);
        if (edited.Failure == SoftaculousFailure.AccessDenied)
        {
            return Refuse(PanelRefusalReason.AccessDenied);
        }

        var after = await api.FindByIdAsync(licence.LicenceId, ct);
        var moved = after.Value?.FirstOrDefault(current => SoftaculousLicenceMapper.IsBoundTo(current, context.Binding));
        if (moved is not null)
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.Done(SoftaculousLicenceMapper.ToDetails(moved, today, context.ProductId));
        }

        if (edited.Succeeded)
        {
            throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, Operation, "the address change was accepted and does not show yet");
        }

        _logger.LogWarning("The licence address change was not carried out by Softaculous.");
        return Refuse(PanelRefusalReason.Other);
    }
}

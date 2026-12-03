using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Application;

/// <summary>
/// Turns a licence of the NOC API into the licence the SDK contract answers, and a failure into a refusal.
/// </summary>
internal static class SoftaculousLicenceMapper
{
    /// <summary>
    /// The label used in the exception for a licence the contract cannot describe.
    /// </summary>
    private const string Operation = "read licence";

    /// <summary>
    /// Builds the licence the contract answers. Its status is <see cref="LicenceStatus.Expired"/> when the paid term ended,
    /// <see cref="LicenceStatus.Active"/> when the vendor reports it active, and <see cref="LicenceStatus.Cancelled"/>
    /// otherwise; the NOC API has no suspended or pending state. There is no licence key: a Softaculous licence is checked
    /// by its IP address, so the plugin never reads or returns the key.
    /// </summary>
    /// <param name="licence">The licence of the NOC API.</param>
    /// <param name="today">The current day, in UTC.</param>
    /// <param name="fallbackProductId">The product the host ordered, used when the licence reports no known server type.</param>
    /// <returns>The licence details, bound to the normalised address.</returns>
    /// <exception cref="SoftaculousApiException">The address is not a public IP address, or the product cannot be told.</exception>
    public static LicenceDetails ToDetails(SoftaculousLicence licence, DateOnly today, string? fallbackProductId)
    {
        ArgumentNullException.ThrowIfNull(licence);

        if (!LicenceBinding.TryParse(licence.Ip, out var binding) || binding.Kind != LicenceBindingKind.IpAddress)
        {
            throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, Operation, "the licence is bound to an address that is not a public IP address");
        }

        var productId = SoftaculousProducts.ByServerType(licence.ServerType)?.Id
            ?? SoftaculousProducts.ById(fallbackProductId)?.Id
            ?? throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, Operation, "the licence has no known server type");

        return new LicenceDetails(licence.LicenceId, productId, binding, StatusOf(licence, today))
        {
            ExpiresAt = licence.ExpiresOn is { } day
                ? new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
                : null,
        };
    }

    /// <summary>
    /// Tells whether a licence of the NOC API is bound to an address.
    /// </summary>
    /// <param name="licence">The licence.</param>
    /// <param name="binding">The address.</param>
    /// <returns><see langword="true"/> when the licence's address is the same address as the binding.</returns>
    public static bool IsBoundTo(SoftaculousLicence licence, LicenceBinding binding)
    {
        ArgumentNullException.ThrowIfNull(licence);
        ArgumentNullException.ThrowIfNull(binding);

        return LicenceBinding.TryParse(licence.Ip, out var current) && current == binding;
    }

    /// <summary>
    /// Tells whether a licence is the one a service ordered: the notes carry the service's reference and, when the licence
    /// reports a server type, it is the product's. Only the host's own marker in the notes proves ownership: a licence the
    /// vendor lists without notes may belong to another customer of the same reseller account, so it never counts as ours.
    /// </summary>
    /// <param name="licence">The licence.</param>
    /// <param name="product">The product the service ordered.</param>
    /// <param name="notes">The notes of the service.</param>
    /// <returns><see langword="true"/> when the licence belongs to the service.</returns>
    public static bool BelongsTo(SoftaculousLicence licence, SoftaculousProduct product, string notes)
    {
        ArgumentNullException.ThrowIfNull(licence);
        ArgumentNullException.ThrowIfNull(product);

        var sameProduct = licence.ServerType is null || string.Equals(licence.ServerType, product.ServerType, StringComparison.Ordinal);
        var sameNotes = licence.Notes is not null && string.Equals(licence.Notes, notes, StringComparison.Ordinal);
        return sameProduct && sameNotes;
    }

    /// <summary>
    /// Maps a failure to the reason of a refusal. The NOC API gives no reason that can be read without its prose, so a
    /// refused credential is <c>AccessDenied</c> and every other failure is <c>Other</c>.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The refusal reason.</returns>
    public static PanelRefusalReason ReasonOf(SoftaculousFailure? failure)
    {
        return failure == SoftaculousFailure.AccessDenied ? PanelRefusalReason.AccessDenied : PanelRefusalReason.Other;
    }

    /// <summary>
    /// Reads the status of a licence.
    /// </summary>
    /// <param name="licence">The licence.</param>
    /// <param name="today">The current day, in UTC.</param>
    /// <returns>The status.</returns>
    private static LicenceStatus StatusOf(SoftaculousLicence licence, DateOnly today)
    {
        if (licence.IsExpired(today))
        {
            return LicenceStatus.Expired;
        }

        return licence.Active ? LicenceStatus.Active : LicenceStatus.Cancelled;
    }
}

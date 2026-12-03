using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Softaculous.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Application;

/// <summary>
/// The reads: the products, the status of a licence, and the connection test. None of them changes anything at the vendor.
/// </summary>
internal sealed class SoftaculousReadOperations
{
    /// <summary>
    /// Lists the products, each bound to an IP address only. The NOC API has no product listing, so the products are the
    /// two documented server types.
    /// </summary>
    /// <returns>The products, each once.</returns>
    public ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason> ListProducts()
    {
        IReadOnlyList<LicenceBindingKind> bindings = [LicenceBindingKind.IpAddress];
        IReadOnlyList<LicenceProduct> products = SoftaculousProducts.All
            .Select(product => new LicenceProduct(product.Id, product.Name, bindings))
            .ToList();
        return ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>.Done(products);
    }

    /// <summary>
    /// Reads a licence by its id. A licence the account does not list is not found.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="licenceId">The licence id the host keeps, or <see langword="null"/> when it has none.</param>
    /// <param name="today">The current day, in UTC.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence, <c>NotFound</c> or a refusal.</returns>
    public async Task<ValueResult<LicenceDetails, PanelRefusalReason>> GetAsync(
        ISoftaculousApi api,
        string? licenceId,
        DateOnly today,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(licenceId))
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.NotFound();
        }

        var found = await api.FindByIdAsync(licenceId, ct);
        if (found.Value is not { } licences)
        {
            return ValueResult<LicenceDetails, PanelRefusalReason>.Refused(SoftaculousLicenceMapper.ReasonOf(found.Failure));
        }

        return licences.Count == 0
            ? ValueResult<LicenceDetails, PanelRefusalReason>.NotFound()
            : ValueResult<LicenceDetails, PanelRefusalReason>.Done(SoftaculousLicenceMapper.ToDetails(licences[0], today, null));
    }

    /// <summary>
    /// Tests the credentials with a listing of one licence, which changes nothing and needs no argument. A listing the
    /// vendor refuses means the credentials do not work, since nothing else can make it fail.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome; it never throws for a platform that cannot be reached.</returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(ISoftaculousApi api, CancellationToken ct)
    {
        try
        {
            var probe = await api.ProbeAsync(ct);
            return probe.Succeeded
                ? PanelConnectionTestResult.Connected(null, null)
                : PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (SoftaculousApiException)
        {
            // Every transport fault, deadline and unusable answer is a SoftaculousApiException: it is the answer asked for.
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }
}

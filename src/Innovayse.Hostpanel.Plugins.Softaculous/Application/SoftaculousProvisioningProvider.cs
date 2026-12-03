using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Softaculous.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure;
using Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Application;

/// <summary>
/// Softaculous licences sold through a Softaculous NOC reseller account, as a Hostpanel licence plugin
/// (<see cref="ILicenceProviderPlugin"/>). One instance serves every reseller account: each call carries its server
/// record, whose user name and password are the NOC credentials, and the plugin keeps no state between calls. The
/// provisioning reference of a licence is its NOC licence id (<c>lid</c>).
/// </summary>
/// <remarks>
/// A Softaculous licence is bound to an IP address, so a host name is refused with
/// <see cref="PanelRefusalReason.AddressInvalid"/> and every product lists only <see cref="LicenceBindingKind.IpAddress"/>.
/// An order is keyed on the host's reference, which the plugin stores as the notes of the licence, so a repeated order finds
/// its licence and answers <see cref="PanelOperationOutcome.AlreadyApplied"/>. A licence is bought for one month with the
/// vendor's auto renewal on, so it lives as long as the service and a cancel ends it. A move changes the address in place.
/// A cancel uses the NOC cancel action without a refund claim. The NOC API has no way to suspend a licence, so a suspend and
/// an unsuspend answer <see cref="PanelOperationOutcome.NotSupported"/>. An answer that is not a clear outcome is thrown, so
/// the host keeps the service pending and retries; a licence is never reported issued unless the vendor lists it. The
/// vendor's own sentences are never read, returned or logged, and the credentials never leave the form body of a request.
/// </remarks>
public sealed class SoftaculousProvisioningProvider : ProvisioningProviderBase, ILicenceProviderPlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "softaculous";

    /// <summary>
    /// The host's transport, the only way the plugin reaches the platform.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// The clock the deadline of a call and the current day are measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Order and move.
    /// </summary>
    private readonly SoftaculousIssueOperations _issue;

    /// <summary>
    /// Products, status and connection test.
    /// </summary>
    private readonly SoftaculousReadOperations _reads;

    /// <summary>
    /// Cancel.
    /// </summary>
    private readonly SoftaculousCancelOperations _cancel;

    /// <summary>
    /// Initializes the provider; called by the plugin activator through its one public constructor.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin; it holds no server data.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every request is sent on.</param>
    public SoftaculousProvisioningProvider(
        IConfiguration configuration,
        ILogger<SoftaculousProvisioningProvider> logger,
        IPanelTransport transport)
        : this(configuration, logger, transport, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport.</param>
    /// <param name="time">The clock the deadline of a call and the current day are measured on.</param>
    internal SoftaculousProvisioningProvider(
        IConfiguration configuration,
        ILogger<SoftaculousProvisioningProvider> logger,
        IPanelTransport transport,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
        _issue = new SoftaculousIssueOperations(logger);
        _reads = new SoftaculousReadOperations();
        _cancel = new SoftaculousCancelOperations(logger);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>> ListLicenceProductsAsync(
        LicenceCatalogContext context,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_reads.ListProducts());
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> IssueLicenceAsync(
        LicenceIssueContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedLicence(), api => _issue.IssueAsync(api, context, Today(), ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> GetLicenceAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedLicence(), api => _reads.GetAsync(api, context.Service.ProvisioningRef, Today(), ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> RebindLicenceAsync(
        LicenceRebindContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedLicence(), api => _issue.RebindAsync(api, context, Today(), ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendLicenceAsync(PanelSuspendContext context, CancellationToken ct)
    {
        // The NOC API has no action that suspends a licence, so there is nothing to call.
        return Task.FromResult(PanelActionResult.NotSupported());
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendLicenceAsync(PanelAccountContext context, CancellationToken ct)
    {
        // Nothing can be suspended, so nothing can be lifted.
        return Task.FromResult(PanelActionResult.NotSupported());
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> CancelLicenceAsync(PanelTerminateContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            PanelActionResult.Refused(PanelRefusalReason.AccessDenied),
            api => _cancel.CancelAsync(api, context.Service.ProvisioningRef, Today(), ct));
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestLicenceConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured),
            api => _reads.TestConnectionAsync(api, ct));
    }

    /// <summary>
    /// Builds the answer of an operation that returns a licence when the saved server cannot be called.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static ValueResult<LicenceDetails, PanelRefusalReason> DeniedLicence()
    {
        return ValueResult<LicenceDetails, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Reads the current day in UTC from the clock.
    /// </summary>
    /// <returns>The day.</returns>
    private DateOnly Today()
    {
        return DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
    }

    /// <summary>
    /// Runs an operation against the account a saved server points to.
    /// </summary>
    /// <typeparam name="TResult">The kind of answer the operation gives.</typeparam>
    /// <param name="server">The server record the host saved.</param>
    /// <param name="unusable">
    /// The answer when the record cannot be called: no credentials, no SSL, or a host name or port other than the API's.
    /// Nothing is sent then.
    /// </param>
    /// <param name="run">The operation, given the account.</param>
    /// <returns>The answer of the operation, or <paramref name="unusable"/>.</returns>
    private Task<TResult> OnAccountAsync<TResult>(
        PanelServerConnection server,
        TResult unusable,
        Func<ISoftaculousApi, Task<TResult>> run)
    {
        var endpoint = SoftaculousEndpoint.TryCreate(server);
        return endpoint is null
            ? Task.FromResult(unusable)
            : run(new SoftaculousApiClient(_transport.CreateClient(), endpoint, _time, Logger, SoftaculousLimits.Default));
    }
}

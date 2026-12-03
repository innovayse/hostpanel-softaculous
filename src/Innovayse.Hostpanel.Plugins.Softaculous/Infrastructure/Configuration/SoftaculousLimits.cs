namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;

/// <summary>
/// How much of an answer is read and for how long, and how a licence is looked up by id, so a slow or endless answer
/// cannot hold a worker.
/// </summary>
/// <param name="Deadline">The time one call has for its headers, and again for its body.</param>
/// <param name="MaxBodyBytes">The most bytes of a body that are read.</param>
/// <param name="PageSize">How many licences one listing page asks for.</param>
/// <param name="MaxPages">The most pages a lookup by id reads before it gives up.</param>
internal sealed record SoftaculousLimits(TimeSpan Deadline, int MaxBodyBytes, int PageSize, int MaxPages)
{
    /// <summary>
    /// The deadline of one call, in seconds.
    /// </summary>
    private const int DeadlineSeconds = 30;

    /// <summary>
    /// The size of the largest body read, in bytes: 8 MiB.
    /// </summary>
    private const int BodyBytes = 8 * 1024 * 1024;

    /// <summary>
    /// The licences of one page.
    /// </summary>
    private const int DefaultPageSize = 100;

    /// <summary>
    /// The pages a lookup reads at most: 50 000 licences.
    /// </summary>
    private const int DefaultMaxPages = 500;

    /// <summary>
    /// Gets the limits the plugin works with.
    /// </summary>
    public static SoftaculousLimits Default { get; } =
        new(TimeSpan.FromSeconds(DeadlineSeconds), BodyBytes, DefaultPageSize, DefaultMaxPages);
}

using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain;

/// <summary>
/// The answer of a call that returns nothing: a success, or a clear, final failure.
/// </summary>
/// <param name="Failure">The failure, or <see langword="null"/> for a success.</param>
public sealed record SoftaculousResult(SoftaculousFailure? Failure)
{
    /// <summary>
    /// Gets a value telling whether the call succeeded.
    /// </summary>
    public bool Succeeded => Failure is null;

    /// <summary>
    /// Builds the answer of a success.
    /// </summary>
    /// <returns>The success.</returns>
    public static SoftaculousResult Accept()
    {
        return new SoftaculousResult((SoftaculousFailure?)null);
    }

    /// <summary>
    /// Builds the answer of a failure.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The failure.</returns>
    public static SoftaculousResult Fail(SoftaculousFailure failure)
    {
        return new SoftaculousResult(failure);
    }
}

using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain;

/// <summary>
/// The answer of a call that returns a value: the value, or a clear, final failure.
/// </summary>
/// <typeparam name="TValue">The kind of value.</typeparam>
/// <param name="Value">The value of a success, otherwise <see langword="null"/>.</param>
/// <param name="Failure">The failure, or <see langword="null"/> for a success.</param>
public sealed record SoftaculousResult<TValue>(TValue? Value, SoftaculousFailure? Failure)
    where TValue : class
{
    /// <summary>
    /// Builds the answer of a success.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The success.</returns>
    public static SoftaculousResult<TValue> Accept(TValue value)
    {
        return new SoftaculousResult<TValue>(value, null);
    }

    /// <summary>
    /// Builds the answer of a failure.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The failure.</returns>
    public static SoftaculousResult<TValue> Fail(SoftaculousFailure failure)
    {
        return new SoftaculousResult<TValue>(null, failure);
    }
}

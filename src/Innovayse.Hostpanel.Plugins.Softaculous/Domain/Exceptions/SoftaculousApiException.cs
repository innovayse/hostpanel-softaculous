using System.Net;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;

/// <summary>
/// An answer of the NOC API that leaves the outcome of an operation unknown. The host keeps the service pending and
/// retries. The <see cref="Kind"/> says why. The message names the operation, the HTTP status and a short problem, and
/// nothing else: no response body, no address, no credential and no name. The exception never carries an inner
/// exception, because the message of a transport fault holds the host and the port.
/// </summary>
public sealed class SoftaculousApiException : Exception
{
    /// <summary>
    /// Initializes the exception for a problem with one call that has no single HTTP status.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>buy licence</c>.</param>
    /// <param name="problem">What was wrong, in words that carry no platform text and no caller value.</param>
    public SoftaculousApiException(SoftaculousFailureKind kind, string operation, string problem)
        : base($"Softaculous {operation}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Initializes the exception for an answer of the platform.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>buy licence</c>.</param>
    /// <param name="httpStatus">The HTTP status the platform answered.</param>
    /// <param name="problem">What was wrong with the answer, in words that carry no platform text and no caller value.</param>
    public SoftaculousApiException(SoftaculousFailureKind kind, string operation, HttpStatusCode httpStatus, string problem)
        : base($"Softaculous {operation} failed with HTTP {(int)httpStatus}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Gets why the outcome is unknown.
    /// </summary>
    public SoftaculousFailureKind Kind { get; }
}

namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;

/// <summary>
/// A clear, final answer of the NOC API that is not a success. Nothing else is decided from an answer: the vendor's own
/// sentences are never read. The values start at 1 and are never renumbered.
/// </summary>
public enum SoftaculousFailure
{
    /// <summary>
    /// The credentials were refused with HTTP 401 or 403.
    /// </summary>
    AccessDenied = 1,

    /// <summary>
    /// The call was understood and not carried out: the reply holds a non-empty <c>error</c> member. The reason is not
    /// read, so the caller finds out what happened by reading the state it can see.
    /// </summary>
    Rejected = 2,
}

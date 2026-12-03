using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain;

/// <summary>
/// Writes the host's reference of a service as the notes of a licence, the one field of a Softaculous licence the reseller
/// sets at purchase (<c>notes</c>). It is how the plugin tells its own earlier attempt from a licence somebody else holds.
/// </summary>
public static class SoftaculousNotes
{
    /// <summary>
    /// The longest notes the plugin writes, in characters. The NOC API documents no limit, so the plugin stays short.
    /// </summary>
    public const int MaxLength = 64;

    /// <summary>
    /// Writes a reference as notes: the reference itself when it fits and is made of ASCII letters, digits, hyphens,
    /// underscores and dots, otherwise the lower case hexadecimal SHA-256 of it, which is exactly <see cref="MaxLength"/>
    /// characters. The same reference always gives the same notes.
    /// </summary>
    /// <param name="reference">The host's reference of the service.</param>
    /// <returns>The notes to write and to compare with.</returns>
    /// <exception cref="ArgumentException"><paramref name="reference"/> is empty or white space.</exception>
    public static string For(string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);

        var plain = reference.Length <= MaxLength
            && reference.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
        return plain
            ? reference
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(reference))).ToLowerInvariant();
    }
}

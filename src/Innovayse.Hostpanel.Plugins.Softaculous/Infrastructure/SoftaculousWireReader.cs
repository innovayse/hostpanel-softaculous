using System.Globalization;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure;

/// <summary>
/// Reads the JSON the NOC API answers into Domain types. The public "NOC API" page documents the requests but shows no
/// reply body, so this is the one place that knows the reply shape, and it reads it leniently: an <c>error</c> member that
/// is not empty means the call was not carried out, and a listing holds its licences in <c>licenses</c>, an object keyed
/// by licence id (an array is accepted too), each with <c>lid</c>, <c>ip</c> (an array or a string), <c>type</c>,
/// <c>active</c>, <c>expires</c> (<c>YYYYMMDD</c>) and <c>notes</c>. A value is read as text from a string or a number,
/// and a member that is missing or null is absent. The licence key (<c>license</c>) and the vendor's error sentences are
/// never read. The shape has to be confirmed against the NOC API SDK before release; see <c>docs/operator.md</c>.
/// </summary>
internal static class SoftaculousWireReader
{
    /// <summary>
    /// The member that holds the errors of a call that was not carried out.
    /// </summary>
    private const string ErrorMember = "error";

    /// <summary>
    /// The member of a listing that holds the licences.
    /// </summary>
    private const string LicencesMember = "licenses";

    /// <summary>
    /// The member that holds the licence id.
    /// </summary>
    private const string LicenceIdMember = "lid";

    /// <summary>
    /// The date format of <c>expires</c>.
    /// </summary>
    private const string ExpiryFormat = "yyyyMMdd";

    /// <summary>
    /// Tells whether an answer reports an error: its <c>error</c> member is a non-empty array, object or string, or
    /// <see langword="true"/>. The content of the error is not read.
    /// </summary>
    /// <param name="root">The root of the answer.</param>
    /// <returns><see langword="true"/> when the call was not carried out.</returns>
    public static bool HasError(JsonElement root)
    {
        if (!root.TryGetProperty(ErrorMember, out var error))
        {
            return false;
        }

        return error.ValueKind switch
        {
            JsonValueKind.Array => error.GetArrayLength() > 0,
            JsonValueKind.Object => error.EnumerateObject().Any(),
            JsonValueKind.String => !string.IsNullOrWhiteSpace(error.GetString()),
            JsonValueKind.True => true,
            _ => false,
        };
    }

    /// <summary>
    /// Reads the licences of a listing.
    /// </summary>
    /// <param name="operation">The label of the call, for a failure.</param>
    /// <param name="root">The root of the answer.</param>
    /// <returns>The licences; empty when the answer holds none.</returns>
    /// <exception cref="SoftaculousApiException">A licence has no id or no IP address.</exception>
    public static IReadOnlyList<SoftaculousLicence> ReadLicences(string operation, JsonElement root)
    {
        if (!root.TryGetProperty(LicencesMember, out var licences))
        {
            return Array.Empty<SoftaculousLicence>();
        }

        return licences.ValueKind switch
        {
            JsonValueKind.Object => licences
                .EnumerateObject()
                .Where(property => property.Value.ValueKind == JsonValueKind.Object)
                .Select(property => ReadLicence(operation, property.Value, property.Name))
                .ToList(),
            JsonValueKind.Array => licences
                .EnumerateArray()
                .Where(element => element.ValueKind == JsonValueKind.Object)
                .Select(element => ReadLicence(operation, element, null))
                .ToList(),
            _ => Array.Empty<SoftaculousLicence>(),
        };
    }

    /// <summary>
    /// Reads one licence.
    /// </summary>
    /// <param name="operation">The label of the call, for a failure.</param>
    /// <param name="item">The licence object.</param>
    /// <param name="key">The member name the licence was listed under, used as its id when it has no <c>lid</c>.</param>
    /// <returns>The licence.</returns>
    /// <exception cref="SoftaculousApiException">The licence has no id or no IP address.</exception>
    private static SoftaculousLicence ReadLicence(string operation, JsonElement item, string? key)
    {
        var id = Text(item, LicenceIdMember) ?? NonEmpty(key);
        var ip = FirstIp(item);
        if (id is null || ip is null)
        {
            throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, operation, "a licence in the answer is incomplete");
        }

        return new SoftaculousLicence(
            id,
            ip,
            Text(item, "type"),
            IsOne(item, "active"),
            Expiry(item),
            Text(item, "notes"));
    }

    /// <summary>
    /// Reads the IP address of a licence: the first of the <c>ip</c> array, or the <c>ip</c> string.
    /// </summary>
    /// <param name="item">The licence object.</param>
    /// <returns>The address, or <see langword="null"/> when there is none.</returns>
    private static string? FirstIp(JsonElement item)
    {
        if (item.TryGetProperty("ip", out var ip) && ip.ValueKind == JsonValueKind.Array)
        {
            return ip.EnumerateArray()
                .Where(element => element.ValueKind == JsonValueKind.String)
                .Select(element => NonEmpty(element.GetString()?.Trim()))
                .FirstOrDefault(value => value is not null);
        }

        return Text(item, "ip");
    }

    /// <summary>
    /// Reads the end of the paid term, written as <c>YYYYMMDD</c>.
    /// </summary>
    /// <param name="item">The licence object.</param>
    /// <returns>The day, or <see langword="null"/> when there is none or it is not a date.</returns>
    private static DateOnly? Expiry(JsonElement item)
    {
        return DateOnly.TryParseExact(Text(item, "expires"), ExpiryFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;
    }

    /// <summary>
    /// Reads a member as text, from a string or a number.
    /// </summary>
    /// <param name="parent">The object that holds the member.</param>
    /// <param name="member">The member name.</param>
    /// <returns>The trimmed text, or <see langword="null"/> when the member is missing, null, empty or another kind.</returns>
    private static string? Text(JsonElement parent, string member)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(member, out var value))
        {
            return null;
        }

        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString()?.Trim(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
        return NonEmpty(text);
    }

    /// <summary>
    /// Tells whether a member is the flag 1: the number 1, the text <c>1</c> or <see langword="true"/>.
    /// </summary>
    /// <param name="parent">The object that holds the member.</param>
    /// <param name="member">The member name.</param>
    /// <returns><see langword="true"/> for 1.</returns>
    private static bool IsOne(JsonElement parent, string member)
    {
        if (!parent.TryGetProperty(member, out var value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt32(out var number) && number == 1,
            JsonValueKind.String => string.Equals(value.GetString()?.Trim(), "1", StringComparison.Ordinal),
            JsonValueKind.True => true,
            _ => false,
        };
    }

    /// <summary>
    /// Turns empty text into <see langword="null"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, or <see langword="null"/> when it is empty.</returns>
    private static string? NonEmpty(string? text)
    {
        return string.IsNullOrEmpty(text) ? null : text;
    }
}

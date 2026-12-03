using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

/// <summary>
/// The bodies the stub NOC server answers. The public "NOC API" page of the Softaculous documentation shows no reply body,
/// so these follow the shape described in <c>docs/operator.md</c>: an <c>error</c> array for a call that was not carried
/// out, and a <c>licenses</c> object keyed by licence id for a listing. They must be checked against the NOC API SDK (and a
/// sandbox call) before the plugin is released. Values are synthetic.
/// </summary>
internal static class SoftaculousReplies
{
    /// <summary>
    /// A vendor sentence that must never reach a result, an exception or a log line.
    /// </summary>
    public const string VendorSentence = "Vendor sentence that must not leak 9137";

    /// <summary>
    /// The answer of a call that was not carried out.
    /// </summary>
    /// <returns>The body.</returns>
    public static string Failed()
    {
        return JsonSerializer.Serialize(new Dictionary<string, object> { ["error"] = new[] { VendorSentence } });
    }

    /// <summary>
    /// The answer of a change that was carried out: no <c>error</c> member.
    /// </summary>
    /// <returns>The body.</returns>
    public static string Done()
    {
        return JsonSerializer.Serialize(new Dictionary<string, object> { ["done"] = 1 });
    }

    /// <summary>
    /// The answer of a listing.
    /// </summary>
    /// <param name="licences">The licences of the page.</param>
    /// <param name="total">The number of licences that match, on every page.</param>
    /// <returns>The body.</returns>
    public static string Listing(IEnumerable<StubLicence> licences, int total)
    {
        var map = licences.ToDictionary(
            licence => licence.Id,
            licence => (object)new Dictionary<string, object?>
            {
                ["lid"] = licence.Id,
                ["license"] = licence.Key,
                ["ip"] = new[] { licence.Ip },
                ["type"] = licence.Type,
                ["active"] = licence.Active ? "1" : "0",
                ["expires"] = licence.Expires,
                ["notes"] = licence.Notes,
            });
        return JsonSerializer.Serialize(new Dictionary<string, object> { ["licenses"] = map, ["num_results"] = total });
    }
}

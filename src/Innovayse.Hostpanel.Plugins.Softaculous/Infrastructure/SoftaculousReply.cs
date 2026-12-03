using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure;

/// <summary>
/// The successful HTTP answer to a call, read completely within the limits and parsed as a JSON object.
/// </summary>
/// <param name="Root">The root of the JSON document; a detached copy, safe to keep.</param>
internal sealed record SoftaculousReply(JsonElement Root);

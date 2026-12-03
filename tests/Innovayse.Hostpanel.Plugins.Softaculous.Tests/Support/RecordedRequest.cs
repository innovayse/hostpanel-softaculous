namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

/// <summary>
/// One request the plugin sent to the stub NOC server, captured for assertions.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Scheme">The scheme of the address, <c>https</c> or <c>http</c>.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="Port">The port the request was addressed to.</param>
/// <param name="Path">The absolute path, <c>/clients</c>.</param>
/// <param name="RawQuery">The query exactly as sent.</param>
/// <param name="Action">The value of <c>ca</c> in the query.</param>
/// <param name="Form">The form fields of the body, names and values decoded.</param>
/// <param name="Body">The body as sent; empty when there was none.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Scheme,
    string Host,
    int Port,
    string Path,
    string RawQuery,
    string Action,
    IReadOnlyDictionary<string, string> Form,
    string Body);

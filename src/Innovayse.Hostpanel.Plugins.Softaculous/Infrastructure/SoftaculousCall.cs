namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure;

/// <summary>
/// One call to the NOC API, described before it is sent. Every call is a POST to the one API path with the action in the
/// address and every other argument, the credentials included, in a form body.
/// </summary>
/// <param name="Operation">The label of the call, one of <c>SoftaculousOperations</c>, used in log lines and exception messages.</param>
/// <param name="Action">The value of the <c>ca</c> argument.</param>
/// <param name="Parameters">The arguments in clear text; the credentials and the output format are added by the sender.</param>
internal sealed record SoftaculousCall(
    string Operation,
    string Action,
    IReadOnlyList<KeyValuePair<string, string>> Parameters);

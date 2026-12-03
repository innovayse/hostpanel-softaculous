using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;

/// <summary>
/// Where the NOC API answers and the reseller credentials the plugin sends. The API has one address,
/// <see cref="SoftaculousConnectionDefaults.Host"/> over HTTPS on port <see cref="SoftaculousConnectionDefaults.Port"/>,
/// and the plugin sends the credentials nowhere else: a server record that names another host or port gets no endpoint,
/// so a saved record can never steer the credentials to a stranger. A server saved without SSL gets no endpoint either.
/// The credentials are the NOC user name and password; the API takes them as the form fields <c>nocname</c> and
/// <c>nocpass</c>, so they
/// go only in the body of a POST, never in an address, and never appear in <see cref="ToString"/>.
/// </summary>
public sealed class SoftaculousEndpoint
{
    /// <summary>
    /// The address of the API: the one host, HTTPS, the standard port.
    /// </summary>
    private static readonly Uri ApiAddress =
        new UriBuilder(Uri.UriSchemeHttps, SoftaculousConnectionDefaults.Host, SoftaculousConnectionDefaults.Port).Uri;

    /// <summary>
    /// The NOC user name.
    /// </summary>
    private readonly string _user;

    /// <summary>
    /// The NOC password; secret.
    /// </summary>
    private readonly string _password;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="user">The NOC user name.</param>
    /// <param name="password">The NOC password.</param>
    private SoftaculousEndpoint(string user, string password)
    {
        _user = user;
        _password = password;
    }

    /// <summary>
    /// Gets the address of the API, ending at its root.
    /// </summary>
    public Uri BaseAddress => ApiAddress;

    /// <summary>
    /// Builds the endpoint of a server the host saved.
    /// </summary>
    /// <param name="server">The server: host name, optional port, the SSL setting, the NOC user name and password.</param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when a credential is missing or holds a control character, the server is
    /// not saved with SSL, or the host name or the port is not the API's.
    /// </returns>
    public static SoftaculousEndpoint? TryCreate(PanelServerConnection server)
    {
        ArgumentNullException.ThrowIfNull(server);

        if (!server.UseSsl || !IsApiServer(server))
        {
            return null;
        }

        var user = server.Username?.Trim();
        var password = server.Password;
        if (string.IsNullOrEmpty(user) || user.Any(char.IsControl))
        {
            return null;
        }

        if (string.IsNullOrEmpty(password) || password.Any(char.IsControl))
        {
            return null;
        }

        return new SoftaculousEndpoint(user, password);
    }

    /// <summary>
    /// Builds the address of a call: the API path with the action as its only query argument.
    /// </summary>
    /// <param name="action">The value of <c>ca</c>; never a secret.</param>
    /// <returns>The absolute address.</returns>
    public Uri Resolve(string action)
    {
        return new UriBuilder(BaseAddress)
        {
            Path = "/" + SoftaculousConnectionDefaults.Path,
            Query = Encode([new KeyValuePair<string, string>(SoftaculousFields.Action, action)]),
        }.Uri;
    }

    /// <summary>
    /// Gives the credential fields of a form body. Their values are secrets; the caller puts them only in a request body.
    /// </summary>
    /// <returns>The <c>nocname</c> and <c>nocpass</c> fields.</returns>
    public IReadOnlyList<KeyValuePair<string, string>> CredentialFields()
    {
        return
        [
            new KeyValuePair<string, string>(SoftaculousFields.NocName, _user),
            new KeyValuePair<string, string>(SoftaculousFields.NocPass, _password),
        ];
    }

    /// <summary>
    /// Writes arguments as the text of a query string or of a form body.
    /// </summary>
    /// <param name="arguments">The arguments in clear text.</param>
    /// <returns>The escaped text, without a leading question mark.</returns>
    public static string Encode(IEnumerable<KeyValuePair<string, string>> arguments)
    {
        return string.Join(
            "&",
            arguments.Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
    }

    /// <summary>
    /// Describes the endpoint without its credentials, so a log line or a failed assertion cannot leak them.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"SoftaculousEndpoint {{ BaseAddress = {BaseAddress}, Credentials = *** }}";
    }

    /// <summary>
    /// Tells whether a saved server names the API: its host name, and no port or the standard one.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns><see langword="true"/> when requests to the server would reach the API and nothing else.</returns>
    private static bool IsApiServer(PanelServerConnection server)
    {
        var isApiHost = string.Equals(server.Hostname?.Trim(), SoftaculousConnectionDefaults.Host, StringComparison.OrdinalIgnoreCase);
        return isApiHost && (server.Port is null || server.Port == SoftaculousConnectionDefaults.Port);
    }
}

using System.Globalization;
using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Support;

/// <summary>
/// An in-process stand-in for the Softaculous NOC API: a handler the fake transport hands to the plugin's client, so no
/// test touches a network. It keeps the licences of a reseller account, answers the four actions the plugin calls with the
/// bodies of <see cref="SoftaculousReplies"/>, checks the <c>nocname</c> and <c>nocpass</c> form fields, and records every
/// request. The SDK ships no stub HTTP server for plugin tests, so this is the repository's own.
/// </summary>
internal sealed class StubSoftaculousServer : HttpMessageHandler
{
    /// <summary>
    /// The NOC user name the stub accepts; synthetic.
    /// </summary>
    public const string User = "sample-noc";

    /// <summary>
    /// The NOC password the stub accepts; synthetic.
    /// </summary>
    public const string Password = "Sample-noc-pass-5520";

    /// <summary>
    /// The licences, in the order they were added.
    /// </summary>
    private readonly List<StubLicence> _licences = [];

    /// <summary>
    /// The requests received, in order.
    /// </summary>
    private readonly List<RecordedRequest> _requests = [];

    /// <summary>
    /// The HTTP status to answer for an action instead of the normal answer.
    /// </summary>
    private readonly Dictionary<string, HttpStatusCode> _statusByAction = new(StringComparer.Ordinal);

    /// <summary>
    /// The number the next licence id is built from.
    /// </summary>
    private int _nextId = 50001;

    /// <summary>
    /// Gets or sets a value telling whether the stub behaves as if it could not be reached.
    /// </summary>
    public bool Unreachable { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether wrong credentials are answered with HTTP 401 instead of an <c>error</c> body.
    /// </summary>
    public bool RefuseCredentialsWithHttp { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether a purchase is answered with an error and changes nothing.
    /// </summary>
    public bool RejectBuy { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether a purchase is answered as done but the licence is not listed yet.
    /// </summary>
    public bool BuyNotListedYet { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether an IP change is answered with an error and changes nothing.
    /// </summary>
    public bool RejectEdit { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether a cancel is answered with an error and changes nothing.
    /// </summary>
    public bool RejectCancel { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether a cancelled licence disappears from the listing instead of staying inactive.
    /// </summary>
    public bool CancelRemovesLicence { get; set; }

    /// <summary>
    /// Gets the licences the stub holds.
    /// </summary>
    public IReadOnlyList<StubLicence> Licences => _licences;

    /// <summary>
    /// Gets the requests the stub received, in order.
    /// </summary>
    public IReadOnlyList<RecordedRequest> Requests => _requests;

    /// <summary>
    /// Gets or sets whether the ips filter of a listing is a prefix search rather than an equality, so 1.2.3.4 also lists
    /// 1.2.3.45.
    /// </summary>
    public bool IpFilterIsSearch { get; set; }

    /// <summary>
    /// Adds a licence the account already holds, as if it had been bought earlier.
    /// </summary>
    /// <param name="ip">The address.</param>
    /// <param name="type">The server type.</param>
    /// <param name="notes">The notes, or <see langword="null"/>.</param>
    /// <param name="active">Whether the licence is active.</param>
    /// <returns>The licence.</returns>
    public StubLicence AddLicence(string ip, string type, string? notes, bool active = true)
    {
        var id = (_nextId++).ToString(CultureInfo.InvariantCulture);
        var licence = new StubLicence
        {
            Id = id,
            Key = "SOFT-SAMPLE-KEY-" + id,
            Ip = ip,
            Type = type,
            Notes = notes,
            Active = active,
        };
        _licences.Add(licence);
        return licence;
    }

    /// <summary>
    /// Makes the stub answer an action with an HTTP status instead of its normal answer.
    /// </summary>
    /// <param name="action">The value of <c>ca</c>.</param>
    /// <param name="status">The status.</param>
    public void FailAction(string action, HttpStatusCode status)
    {
        _statusByAction[action] = status;
    }

    /// <summary>
    /// Counts the requests sent for an action.
    /// </summary>
    /// <param name="action">The value of <c>ca</c>.</param>
    /// <returns>The number of requests.</returns>
    public int Count(string action)
    {
        return _requests.Count(request => request.Action == action);
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Unreachable)
        {
            throw new HttpRequestException("connection refused by sample-host-that-must-not-leak:443");
        }

        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var query = Parse(uri.Query.TrimStart('?')).ToDictionary(pair => pair.Key, pair => pair.Value);
        var form = Parse(body).ToDictionary(pair => pair.Key, pair => pair.Value);
        var action = query.GetValueOrDefault("ca", string.Empty);
        _requests.Add(new RecordedRequest(request.Method, uri.Scheme, uri.Host, uri.Port, uri.AbsolutePath, uri.Query, action, form, body));

        var signedIn = form.GetValueOrDefault("nocname") == User && form.GetValueOrDefault("nocpass") == Password;
        if (!signedIn)
        {
            return RefuseCredentialsWithHttp
                ? Answer(request, HttpStatusCode.Unauthorized, "unauthorised")
                : Answer(request, HttpStatusCode.OK, SoftaculousReplies.Failed());
        }

        if (_statusByAction.TryGetValue(action, out var status))
        {
            return Answer(request, status, SoftaculousReplies.VendorSentence);
        }

        return Answer(request, HttpStatusCode.OK, Route(action, form));
    }

    /// <summary>
    /// Builds an answer that came from the request's own address.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Answer(HttpRequestMessage request, HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
            RequestMessage = request,
        };
    }

    /// <summary>
    /// Reads the arguments of a query string or a form body.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The names and values, decoded.</returns>
    private static IEnumerable<KeyValuePair<string, string>> Parse(string text)
    {
        foreach (var part in text.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = part.IndexOf('=', StringComparison.Ordinal);
            var name = at < 0 ? part : part[..at];
            var value = at < 0 ? string.Empty : part[(at + 1)..];
            yield return new KeyValuePair<string, string>(
                Uri.UnescapeDataString(name.Replace('+', ' ')),
                Uri.UnescapeDataString(value.Replace('+', ' ')));
        }
    }

    /// <summary>
    /// Answers the action a request names.
    /// </summary>
    /// <param name="action">The value of <c>ca</c>.</param>
    /// <param name="form">The form fields.</param>
    /// <returns>The body.</returns>
    private string Route(string action, IReadOnlyDictionary<string, string> form)
    {
        return action switch
        {
            "softaculous" => List(form),
            "softaculous_buy" => Buy(form),
            "softaculous_showlicense" => Edit(form),
            "softaculous_cancel" => Cancel(form),
            _ => SoftaculousReplies.Failed(),
        };
    }

    /// <summary>
    /// Lists the licences, filtered by address and paged.
    /// </summary>
    /// <param name="form">The form fields.</param>
    /// <returns>The body.</returns>
    private string List(IReadOnlyDictionary<string, string> form)
    {
        var ip = form.GetValueOrDefault("ips");
        var matching = _licences
            .Where(licence => ip is null || (IpFilterIsSearch ? licence.Ip.StartsWith(ip, StringComparison.Ordinal) : licence.Ip == ip))
            .ToList();
        var start = int.Parse(form.GetValueOrDefault("start", "0"), CultureInfo.InvariantCulture);
        var length = int.Parse(form.GetValueOrDefault("len", "1000"), CultureInfo.InvariantCulture);
        return SoftaculousReplies.Listing(matching.Skip(start).Take(length), matching.Count);
    }

    /// <summary>
    /// Buys a licence unless the address holds an active one or the stub is told to reject it.
    /// </summary>
    /// <param name="form">The form fields.</param>
    /// <returns>The body.</returns>
    private string Buy(IReadOnlyDictionary<string, string> form)
    {
        var ip = form.GetValueOrDefault("ips", string.Empty);
        if (RejectBuy || _licences.Any(licence => licence.Ip == ip && licence.Active))
        {
            return SoftaculousReplies.Failed();
        }

        if (!BuyNotListedYet)
        {
            AddLicence(ip, form.GetValueOrDefault("servertype", string.Empty), form.GetValueOrDefault("notes"));
        }

        return SoftaculousReplies.Done();
    }

    /// <summary>
    /// Changes the address of a licence unless the target holds an active licence or the stub is told to reject it.
    /// </summary>
    /// <param name="form">The form fields.</param>
    /// <returns>The body.</returns>
    private string Edit(IReadOnlyDictionary<string, string> form)
    {
        var id = form.GetValueOrDefault("lid", string.Empty);
        var ip = form.GetValueOrDefault("ips[]", string.Empty);
        var licence = _licences.FirstOrDefault(candidate => candidate.Id == id);
        var taken = _licences.Any(candidate => candidate.Ip == ip && candidate.Active && candidate.Id != id);
        if (RejectEdit || licence is null || taken || form.GetValueOrDefault("editlicense") != "1")
        {
            return SoftaculousReplies.Failed();
        }

        licence.Ip = ip;
        return SoftaculousReplies.Done();
    }

    /// <summary>
    /// Cancels the active licence of an address.
    /// </summary>
    /// <param name="form">The form fields.</param>
    /// <returns>The body.</returns>
    private string Cancel(IReadOnlyDictionary<string, string> form)
    {
        var ip = form.GetValueOrDefault("licip", string.Empty);
        var licence = _licences.FirstOrDefault(candidate => candidate.Ip == ip && candidate.Active);
        if (RejectCancel || licence is null)
        {
            return SoftaculousReplies.Failed();
        }

        if (CancelRemovesLicence)
        {
            _licences.Remove(licence);
        }
        else
        {
            licence.Active = false;
        }

        return SoftaculousReplies.Done();
    }
}

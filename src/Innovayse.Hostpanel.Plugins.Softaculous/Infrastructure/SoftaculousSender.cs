using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport provides and reads its answer, within the limits of
/// <see cref="SoftaculousLimits"/>, which <see cref="PluginHttp"/> keeps. A success is a JSON object. The only error
/// answers that are outcomes are HTTP 401 and 403, a refusal of the credentials; everything else (a rate limit, a server
/// error, any other client error, a redirect, an answer from another address, a body that is not a JSON object, an
/// answer that is too large or too slow, a platform that cannot be reached) is thrown as a
/// <see cref="SoftaculousApiException"/> that has a kind and no inner exception. It logs the label of the call and the
/// HTTP status, and nothing the platform said; the credentials travel only in the form body and are never logged.
/// </summary>
internal sealed class SoftaculousSender
{
    /// <summary>
    /// The media type the plugin asks the platform to answer in.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The media type of the form body.
    /// </summary>
    private const string FormMediaType = "application/x-www-form-urlencoded";

    /// <summary>
    /// The client from the host's transport; the host owns its connection pool.
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Sends a request under a deadline and reads a body up to a limit.
    /// </summary>
    private readonly PluginHttp _http;

    /// <summary>
    /// Where the API answers and the credentials the requests carry.
    /// </summary>
    private readonly SoftaculousEndpoint _endpoint;

    /// <summary>
    /// Structured logger; it never receives the credentials, a body or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// How much of an answer is read and for how long.
    /// </summary>
    private readonly SoftaculousLimits _limits;

    /// <summary>
    /// Initializes the sender.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the credentials to send.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    public SoftaculousSender(HttpClient http, SoftaculousEndpoint endpoint, ILogger logger, SoftaculousLimits limits, TimeProvider time)
    {
        _client = http;
        _http = new PluginHttp(time);
        _endpoint = endpoint;
        _logger = logger;
        _limits = limits;
    }

    /// <summary>
    /// Sends a call and reads the JSON object it answers.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or the refusal of the credentials.</returns>
    /// <exception cref="SoftaculousApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<SoftaculousResult<SoftaculousReply>> SendAsync(SoftaculousCall call, CancellationToken ct)
    {
        using var message = BuildMessage(call);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(_client, message, _limits.Deadline, ct);
        }
        catch (PluginHttpException exception)
        {
            throw Translate(call, null, exception);
        }

        using (response)
        {
            try
            {
                RequireApiAnswer(call, response);
                var bytes = await _http.ReadBoundedAsync(response, _limits.MaxBodyBytes, _limits.Deadline, ct);
                return Classify(call, response, Encoding.UTF8.GetString(bytes));
            }
            catch (PluginHttpException exception)
            {
                throw Translate(call, response.StatusCode, exception);
            }
        }
    }

    /// <summary>
    /// Names the kind of an HTTP error status that is not a refusal of the credentials.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns>The kind.</returns>
    private static SoftaculousFailureKind KindOf(HttpStatusCode status)
    {
        if (status == HttpStatusCode.TooManyRequests)
        {
            return SoftaculousFailureKind.RateLimited;
        }

        return (int)status >= (int)HttpStatusCode.InternalServerError
            ? SoftaculousFailureKind.ServerError
            : SoftaculousFailureKind.Unexpected;
    }

    /// <summary>
    /// Parses the JSON of a successful answer.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The body.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="SoftaculousApiException">The body is not a JSON object.</exception>
    private static SoftaculousReply Parse(SoftaculousCall call, HttpStatusCode status, string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, call.Operation, status, "the answer is not a JSON object");
            }

            return new SoftaculousReply(document.RootElement.Clone());
        }
        catch (JsonException)
        {
            throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, call.Operation, status, "the answer is not JSON");
        }
    }

    /// <summary>
    /// Turns a fault of the HTTP helper into the plugin's own exception. This is the one place the faults are mapped.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when no answer had arrived.</param>
    /// <param name="exception">The fault; it holds no address, and nothing of it is logged.</param>
    /// <returns>The exception to throw.</returns>
    private static SoftaculousApiException Translate(SoftaculousCall call, HttpStatusCode? status, PluginHttpException exception)
    {
        switch (exception.Fault)
        {
            case PluginHttpFault.TooLarge:
                return Refuse(call, status, "the answer is larger than the plugin reads");
            case PluginHttpFault.UnexpectedHost:
                return Refuse(call, status, "the answer did not come from the platform's address");
            case PluginHttpFault.TimedOut:
                return new SoftaculousApiException(SoftaculousFailureKind.TimedOut, call.Operation, "the platform did not answer within the deadline");
            case PluginHttpFault.Transport:
                return new SoftaculousApiException(SoftaculousFailureKind.Unreachable, call.Operation, "the platform could not be reached");
            default:
                throw new InvalidOperationException("Unknown HTTP fault.");
        }
    }

    /// <summary>
    /// Builds the exception for a fault that concerns an answer, naming its HTTP status when there is one.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="problem">The short problem.</param>
    /// <returns>The exception.</returns>
    private static SoftaculousApiException Refuse(SoftaculousCall call, HttpStatusCode? status, string problem)
    {
        return status is { } code
            ? new SoftaculousApiException(SoftaculousFailureKind.Unexpected, call.Operation, code, problem)
            : new SoftaculousApiException(SoftaculousFailureKind.Unexpected, call.Operation, problem);
    }

    /// <summary>
    /// Makes sure an answer is not a redirect and came from the API's own address. A redirect is never followed with the
    /// credentials, and one that was not followed leaves the outcome unknown.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <exception cref="SoftaculousApiException">The answer is a redirect.</exception>
    /// <exception cref="PluginHttpException">The answer came from another address.</exception>
    private void RequireApiAnswer(SoftaculousCall call, HttpResponseMessage response)
    {
        if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
        {
            throw new SoftaculousApiException(SoftaculousFailureKind.Unexpected, call.Operation, response.StatusCode, "the platform answered with a redirect");
        }

        PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
    }

    /// <summary>
    /// Classifies an answer that came from the API: a success, a refusal of the credentials, or an unknown outcome.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="text">The body.</param>
    /// <returns>The reply of a success, or the refusal of the credentials.</returns>
    /// <exception cref="SoftaculousApiException">The answer is neither.</exception>
    private SoftaculousResult<SoftaculousReply> Classify(SoftaculousCall call, HttpResponseMessage response, string text)
    {
        if (response.IsSuccessStatusCode)
        {
            return SoftaculousResult<SoftaculousReply>.Accept(Parse(call, response.StatusCode, text));
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            _logger.LogWarning("Softaculous {Operation} was refused (HTTP {Status}).", call.Operation, (int)response.StatusCode);
            return SoftaculousResult<SoftaculousReply>.Fail(SoftaculousFailure.AccessDenied);
        }

        throw new SoftaculousApiException(KindOf(response.StatusCode), call.Operation, response.StatusCode, "unexpected answer");
    }

    /// <summary>
    /// Builds the request of a call: a POST to the action's address with the credentials, the JSON flag and the arguments
    /// in a form body.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <returns>The request.</returns>
    private HttpRequestMessage BuildMessage(SoftaculousCall call)
    {
        var fields = _endpoint.CredentialFields()
            .Append(new KeyValuePair<string, string>(SoftaculousFields.Json, SoftaculousFields.On))
            .Concat(call.Parameters);
        var message = new HttpRequestMessage(HttpMethod.Post, _endpoint.Resolve(call.Action))
        {
            Content = new StringContent(SoftaculousEndpoint.Encode(fields), Encoding.UTF8, FormMediaType),
        };
        message.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue(JsonMediaType));
        return message;
    }
}

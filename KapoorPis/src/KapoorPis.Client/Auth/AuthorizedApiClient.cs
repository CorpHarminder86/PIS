using System.Net.Http.Headers;

namespace KapoorPis.Client.Auth;

/// <summary>
/// Base class for typed API clients that require the JWT bearer token.
///
/// The token is attached here — in the typed client, which is constructed in
/// the consumer's DI scope — and NOT via a DelegatingHandler registered with
/// AddHttpMessageHandler. HttpClientFactory builds handler pipelines in its
/// own root scope and caches them, so a handler can never see circuit-scoped
/// state (the Blazor Server protected-browser-storage token store). Every
/// generated client inherits this class.
/// </summary>
public abstract class AuthorizedApiClient(HttpClient http, IAuthTokenProvider tokens)
{
    private readonly HttpClient _http = http;
    private readonly IAuthTokenProvider _tokens = tokens;

    /// <summary>Returns the HttpClient with a fresh Authorization header.</summary>
    protected async Task<HttpClient> ClientAsync(CancellationToken ct = default)
    {
        var token = await _tokens.GetTokenAsync();
        _http.DefaultRequestHeaders.Authorization =
            string.IsNullOrEmpty(token) ? null : new AuthenticationHeaderValue("Bearer", token);
        return _http;
    }
}

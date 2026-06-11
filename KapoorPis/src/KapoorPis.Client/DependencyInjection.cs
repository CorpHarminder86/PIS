using KapoorPis.Client.Auth;
using KapoorPis.Client.Masters;
using Microsoft.Extensions.DependencyInjection;

namespace KapoorPis.Client;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the typed API clients pointing at <paramref name="apiBaseUrl"/>.
    /// Data clients inherit <see cref="Auth.AuthorizedApiClient"/> which attaches
    /// the JWT per request from the host-provided <see cref="IAuthTokenProvider"/>.
    /// (Deliberately NOT AddHttpMessageHandler: factory-built handlers live in the
    /// root scope and cannot read the circuit-scoped token store.)
    /// </summary>
    public static IServiceCollection AddApiClients(this IServiceCollection services, string apiBaseUrl)
    {
        var baseUri = new Uri(apiBaseUrl);

        // Login endpoint — no bearer token required.
        services.AddHttpClient<IAuthApi, AuthApiClient>(c => c.BaseAddress = baseUri);

        // Data endpoints — bearer token attached by AuthorizedApiClient.
        services.AddHttpClient<ICountryApi, CountryApiClient>(c => c.BaseAddress = baseUri);

        // Generated master API clients (KapoorPis.CodeGen).
        services.AddGeneratedMasterApiClients(baseUri);

        // Reports (Phase 5).
        services.AddHttpClient<Reports.IReportsApi, Reports.ReportsApiClient>(c => c.BaseAddress = baseUri);

        return services;
    }
}

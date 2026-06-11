using KapoorPis.Data.Abstractions;
using KapoorPis.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KapoorPis.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddData(
        this IServiceCollection services,
        string connectionString,
        int commandTimeoutSeconds = 300)
    {
        services.AddSingleton(new DatabaseOptions
        {
            ConnectionString = connectionString,
            CommandTimeoutSeconds = commandTimeoutSeconds
        });

        services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<ISpExecutor, DapperSpExecutor>();

        // Hand-written repositories.
        services.AddScoped<ICountryRepository, CountryRepository>();
        services.AddScoped<IAuthRepository, AuthRepository>();

        // Generated master repositories (KapoorPis.CodeGen).
        services.AddGeneratedMasterRepositories();

        return services;
    }
}

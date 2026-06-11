using FluentValidation;
using KapoorPis.Application.Auth;
using KapoorPis.Application.Masters;
using KapoorPis.Application.Payroll;
using KapoorPis.Application.Validation;
using KapoorPis.Calc;
using Microsoft.Extensions.DependencyInjection;

namespace KapoorPis.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Validators
        services.AddValidatorsFromAssemblyContaining<CountryRequestValidator>();

        // Hand-written services.
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICountryService, CountryService>();

        // Generated master services (KapoorPis.CodeGen).
        services.AddGeneratedMasterServices();

        // Statutory calculators (Phase 4) — frozen-SP gateway + ported math.
        services.AddScoped<ICalcSpGateway, CalcSpGateway>();
        services.AddScoped<IStatutoryCalculator, StatutoryCalculator>();

        // Integration seams (Phase 7) — mocks until contracts/network confirmed.
        services.AddSingleton<Integrations.IFrsClient, Integrations.MockFrsClient>();
        services.AddSingleton<Integrations.IBiometricDeviceClient, Integrations.MockBiometricDeviceClient>();
        services.AddSingleton<Integrations.IWhatsAppClient, Integrations.MockWhatsAppClient>();
        services.AddSingleton<Integrations.ICrpServiceClient, Integrations.MockCrpServiceClient>();

        return services;
    }
}

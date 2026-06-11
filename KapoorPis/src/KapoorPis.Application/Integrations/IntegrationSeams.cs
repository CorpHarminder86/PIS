namespace KapoorPis.Application.Integrations;

// Phase 7 integration seams. The legacy Web.config bound four external systems
// with hardcoded secrets; the new solution talks to them only through these
// interfaces. Mock implementations are registered until network access and
// contracts are confirmed (plan risk #4) — then live HTTP clients replace the
// mocks without touching callers, and secrets come from user-secrets/Key Vault.

/// <summary>FRS facial-recognition service (legacy: FRS-* appSettings, JWT auth).</summary>
public interface IFrsClient
{
    Task<bool> PingAsync(CancellationToken ct = default);
    Task<string?> EnrollFaceAsync(int empId, byte[] image, CancellationToken ct = default);
}

/// <summary>IDMS / TimeWatch biometric attendance devices (legacy: IDMS-* appSettings).</summary>
public interface IBiometricDeviceClient
{
    Task<bool> PingAsync(CancellationToken ct = default);
    Task<IReadOnlyList<(string EmpCode, DateTime PunchTime)>> FetchPunchesAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
}

/// <summary>WhatsApp notification senders (legacy: own gateway + chakrahq).</summary>
public interface IWhatsAppClient
{
    Task<bool> SendTemplateAsync(string phoneE164, string templateName,
        IReadOnlyDictionary<string, string> variables, CancellationToken ct = default);
}

/// <summary>External CRPService.asmx (10.20.33.5:7000 — not in repo; contract unconfirmed).</summary>
public interface ICrpServiceClient
{
    Task<bool> PingAsync(CancellationToken ct = default);
}

// ---- Mocks (Phase 7 default registrations) ----

public sealed class MockFrsClient : IFrsClient
{
    public Task<bool> PingAsync(CancellationToken ct = default) => Task.FromResult(false);
    public Task<string?> EnrollFaceAsync(int empId, byte[] image, CancellationToken ct = default) =>
        Task.FromResult<string?>(null);
}

public sealed class MockBiometricDeviceClient : IBiometricDeviceClient
{
    public Task<bool> PingAsync(CancellationToken ct = default) => Task.FromResult(false);
    public Task<IReadOnlyList<(string, DateTime)>> FetchPunchesAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<(string, DateTime)>>([]);
}

public sealed class MockWhatsAppClient : IWhatsAppClient
{
    public Task<bool> SendTemplateAsync(string phoneE164, string templateName,
        IReadOnlyDictionary<string, string> variables, CancellationToken ct = default) =>
        Task.FromResult(true); // pretend-send; swap for the gateway client in Phase 7
}

public sealed class MockCrpServiceClient : ICrpServiceClient
{
    public Task<bool> PingAsync(CancellationToken ct = default) => Task.FromResult(false);
}

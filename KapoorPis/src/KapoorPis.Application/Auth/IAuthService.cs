using KapoorPis.Domain.Auth;

namespace KapoorPis.Application.Auth;

public interface IAuthService
{
    /// <summary>Validates credentials; returns the user context or null.</summary>
    Task<UserContextModel?> ValidateAsync(LoginRequest request, CancellationToken ct = default);
}

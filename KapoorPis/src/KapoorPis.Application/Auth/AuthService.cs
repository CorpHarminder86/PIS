using KapoorPis.Data.Repositories;
using KapoorPis.Domain.Auth;

namespace KapoorPis.Application.Auth;

public sealed class AuthService(IAuthRepository authRepository) : IAuthService
{
    private readonly IAuthRepository _authRepository = authRepository;

    public Task<UserContextModel?> ValidateAsync(LoginRequest request, CancellationToken ct = default) =>
        _authRepository.ValidateUserAsync(request.Username, request.Password, ct);
}

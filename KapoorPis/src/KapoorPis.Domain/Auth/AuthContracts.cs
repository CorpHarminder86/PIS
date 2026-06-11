namespace KapoorPis.Domain.Auth;

/// <summary>Credentials posted to <c>/api/auth/login</c>.</summary>
public sealed record LoginRequest(string Username, string Password);

/// <summary>Token + identity returned on successful login.</summary>
public sealed record LoginResponse(
    string Token,
    DateTime ExpiresAtUtc,
    UserContextModel User);

/// <summary>
/// The logged-in user's working context. Replaces the legacy Session keys
/// (LoginCompID, RoleName, UserID, EmpID, PageAccess, SubPageAccess) with a
/// single typed object carried in JWT claims and an injected IUserContext.
/// </summary>
public sealed record UserContextModel
{
    public required int UserId { get; init; }
    public int EmpId { get; init; }
    public int LoginCompId { get; init; }
    public string UserName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string RoleName { get; init; } = string.Empty;

    /// <summary>Top-level modules the user may see (drives menu trimming).</summary>
    public IReadOnlyList<string> PageAccess { get; init; } = [];

    /// <summary>Sub-pages/actions the user may use (drives button/route gating).</summary>
    public IReadOnlyList<string> SubPageAccess { get; init; } = [];
}

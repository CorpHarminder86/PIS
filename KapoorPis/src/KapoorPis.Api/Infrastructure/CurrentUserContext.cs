using System.Security.Claims;
using KapoorPis.Api.Auth;
using KapoorPis.Application.Abstractions;
using KapoorPis.Domain.Auth;

namespace KapoorPis.Api.Infrastructure;

/// <summary>Resolves <see cref="IUserContext"/> from the current request's JWT claims.</summary>
public sealed class CurrentUserContext(IHttpContextAccessor accessor) : IUserContext
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;
    public int UserId => GetInt(ClaimTypes.NameIdentifier);
    public int EmpId => GetInt(PisClaims.EmpId);
    public int LoginCompId => GetInt(PisClaims.CompId);
    public string UserName => User?.FindFirstValue(ClaimTypes.Name) ?? string.Empty;
    public string RoleName => User?.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
    public string AuditUser => string.IsNullOrEmpty(UserName) ? UserId.ToString() : UserName;

    public bool HasPageAccess(string page) =>
        User?.FindAll(PisClaims.Page).Any(c => string.Equals(c.Value, page, StringComparison.OrdinalIgnoreCase)) ?? false;

    public bool HasSubPageAccess(string subPage) =>
        User?.FindAll(PisClaims.SubPage).Any(c => string.Equals(c.Value, subPage, StringComparison.OrdinalIgnoreCase)) ?? false;

    public UserContextModel ToModel() => new()
    {
        UserId = UserId,
        EmpId = EmpId,
        LoginCompId = LoginCompId,
        UserName = UserName,
        DisplayName = User?.FindFirstValue(PisClaims.DisplayName) ?? UserName,
        RoleName = RoleName,
        PageAccess = User?.FindAll(PisClaims.Page).Select(c => c.Value).ToList() ?? [],
        SubPageAccess = User?.FindAll(PisClaims.SubPage).Select(c => c.Value).ToList() ?? []
    };

    private int GetInt(string claimType) =>
        int.TryParse(User?.FindFirstValue(claimType), out var v) ? v : 0;
}

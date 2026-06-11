using KapoorPis.Domain.Auth;

namespace KapoorPis.Application.Abstractions;

/// <summary>
/// Ambient information about the caller, resolved per request from JWT claims
/// (implemented in the API as CurrentUserContext). Replaces the legacy
/// Session["LoginCompID"/"UserID"/"RoleName"/...] lookups.
/// </summary>
public interface IUserContext
{
    bool IsAuthenticated { get; }
    int UserId { get; }
    int EmpId { get; }
    int LoginCompId { get; }
    string UserName { get; }
    string RoleName { get; }

    /// <summary>Value passed as @CreatedBy/@addedby to the stored procedures.</summary>
    string AuditUser { get; }

    bool HasPageAccess(string page);
    bool HasSubPageAccess(string subPage);

    UserContextModel ToModel();
}

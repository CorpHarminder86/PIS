using KapoorPis.Domain.Auth;

namespace KapoorPis.Data.Repositories;

public interface IAuthRepository
{
    /// <summary>
    /// Validates credentials and returns the user's context, or null if invalid.
    /// Real implementation must call the existing (frozen) login stored
    /// procedure and the RoleWiseModule / UserWiseModule permission SPs.
    /// </summary>
    Task<UserContextModel?> ValidateUserAsync(string username, string password, CancellationToken ct = default);
}

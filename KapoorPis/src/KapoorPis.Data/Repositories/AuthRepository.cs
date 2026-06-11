using KapoorPis.Data.Abstractions;
using KapoorPis.Data.Auth;
using KapoorPis.Domain.Auth;

namespace KapoorPis.Data.Repositories;

/// <summary>
/// Real login against the frozen stored procedures:
///   ED_System_Login_WithoutPassword (@EmailId, @Password — both legacy-AES
///     encrypted Base64, exactly as Default.aspx.cs sent them),
///   ED_System_UserWiseModule_All    (QryType='BindModule' — allowed modules
///     replace Session["SubPageAccess"]),
///   ED_System_ModuleGroup_All       (group names replace Session["PageAccess"]).
/// SuperAdmin bypasses module filtering, mirroring InnerSite.master.cs.
/// </summary>
public sealed class AuthRepository(ISpExecutor sp) : IAuthRepository
{
    private readonly ISpExecutor _sp = sp;

    public async Task<UserContextModel?> ValidateUserAsync(string username, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return null;

        var row = await _sp.QuerySingleOrDefaultAsync<LoginRow>(
            "ED_System_Login_WithoutPassword",
            new
            {
                EmailId = LegacyCrypto.EncryptData(username.Trim()),
                Password = LegacyCrypto.EncryptData(password)
            }, ct);

        // No row = bad credentials; IsActive 0 = deactivated; no company = no access.
        if (row is null || row.IsActive == 0 || row.CompID is null)
            return null;

        var (pageAccess, subPageAccess) = await LoadAccessAsync(row.UserID, row.RoleName, ct);

        return new UserContextModel
        {
            UserId = row.UserID,
            EmpId = row.EmpID ?? 0,
            LoginCompId = row.CompID.Value,
            UserName = LegacyCrypto.TryDecryptData(row.UserName ?? string.Empty),
            DisplayName = string.IsNullOrWhiteSpace(row.DisplayName) ? row.Name ?? string.Empty : row.DisplayName!,
            RoleName = row.RoleName ?? string.Empty,
            PageAccess = pageAccess,
            SubPageAccess = subPageAccess
        };
    }

    private async Task<(IReadOnlyList<string> Pages, IReadOnlyList<string> SubPages)> LoadAccessAsync(
        int userId, string? roleName, CancellationToken ct)
    {
        var groups = await _sp.QueryAsync<ModuleGroupRow>("ED_System_ModuleGroup_All", null, ct);

        // Legacy: SuperAdmin sees everything without consulting UserWiseModule.
        if (string.Equals(roleName, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
        {
            var modules = await _sp.QueryAsync<SystemModuleRow>(
                "ED_System_Module_All", new { ModGrpID = 0 }, ct);
            return (
                groups.Where(g => g.Isdeleted == 0).Select(g => g.ModGrpName!).Distinct().ToList(),
                modules.Where(m => m.ModuleName is not null).Select(m => m.ModuleName!).Distinct().ToList());
        }

        var rows = await _sp.QueryAsync<UserModuleRow>(
            "ED_System_UserWiseModule_All", ModuleParams(userId), ct);

        var allowed = rows.Where(r => r.IsAllow == 1 && r.ModuleName is not null).ToList();
        var allowedGroupIds = allowed.Select(r => r.ModGrpID).ToHashSet();

        var pages = groups
            .Where(g => g.Isdeleted == 0 && allowedGroupIds.Contains(g.ModGrpID))
            .Select(g => g.ModGrpName!)
            .Distinct()
            .ToList();

        var subPages = allowed.Select(r => r.ModuleName!).Distinct().ToList();
        return (pages, subPages);
    }

    private static object ModuleParams(int userId) => new
    {
        UserModID = 0,
        LogUserId = 0,
        UserID = userId,
        ModuleID = 0,
        ModFeaID = 0,
        IsByRole = false,
        ModGrpID = 0,
        QryType = "BindModule",
        CreatedBy = ""
    };

    /// <summary>Result row of ED_System_Login_WithoutPassword (verified against UAT).</summary>
    private sealed class LoginRow
    {
        public int UserID { get; set; }
        public string? UserName { get; set; }
        public string? Name { get; set; }
        public string? DisplayName { get; set; }
        public int? RoleID { get; set; }
        public string? RoleName { get; set; }
        public int? IsActive { get; set; }
        public int? CompID { get; set; }
        public int? EmpID { get; set; }
        public string? LoginComapny { get; set; }
        public string? LoginLocation { get; set; }
        public string? LangCode { get; set; }
    }

    /// <summary>Result row of ED_System_UserWiseModule_All QryType='BindModule'.</summary>
    private sealed class UserModuleRow
    {
        public int UserID { get; set; }
        public int ModGrpID { get; set; }
        public int ModuleID { get; set; }
        public string? ModuleName { get; set; }
        public int? RoleID { get; set; }
        public string? RoleName { get; set; }
        public int? IsAllow { get; set; }
    }

    /// <summary>Result row of ED_System_ModuleGroup_All.</summary>
    private sealed class ModuleGroupRow
    {
        public int ModGrpID { get; set; }
        public string? ModGrpName { get; set; }
        public int Isdeleted { get; set; }
    }

    /// <summary>Result row of ED_System_Module_All (@ModGrpID=0 returns all).</summary>
    private sealed class SystemModuleRow
    {
        public int ModuleID { get; set; }
        public string? ModuleName { get; set; }
    }
}

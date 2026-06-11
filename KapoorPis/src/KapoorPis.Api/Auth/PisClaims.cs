namespace KapoorPis.Api.Auth;

/// <summary>Custom JWT claim types carrying the legacy session context.</summary>
public static class PisClaims
{
    public const string EmpId = "pis:empId";
    public const string CompId = "pis:compId";
    public const string DisplayName = "pis:displayName";
    public const string Page = "pis:page";
    public const string SubPage = "pis:subpage";
}

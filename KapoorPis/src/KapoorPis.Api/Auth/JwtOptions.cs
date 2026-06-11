namespace KapoorPis.Api.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = "KapoorPis";
    public string Audience { get; init; } = "KapoorPis.Clients";
    public string Key { get; init; } = string.Empty;
    public int ExpiryMinutes { get; init; } = 480;
}

namespace KapoorPis.Domain.Masters;

/// <summary>
/// Country master row. Backed by the frozen stored procedure
/// <c>ED_Master_Country_All</c> (QryType = BindGrid/Search).
/// Property names match the SP's verified result columns
/// (CountryID, CountryCode, CountryName, Nationality) for Dapper mapping.
/// </summary>
public sealed class CountryDto
{
    public int CountryId { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public string CountryName { get; set; } = string.Empty;
    public string? Nationality { get; set; }
}

/// <summary>Payload for create/update (QryType = Insert/Update).</summary>
public sealed class CountryRequest
{
    public int Id { get; set; }
    public string CounCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Nationality { get; set; } = string.Empty;
}

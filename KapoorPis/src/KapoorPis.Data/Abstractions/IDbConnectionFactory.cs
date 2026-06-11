using System.Data.Common;

namespace KapoorPis.Data.Abstractions;

/// <summary>Creates open ADO.NET connections to the PIS database.</summary>
public interface IDbConnectionFactory
{
    Task<DbConnection> CreateOpenConnectionAsync(CancellationToken ct = default);
}

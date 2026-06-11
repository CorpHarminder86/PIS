using System.Data.Common;
using KapoorPis.Data.Abstractions;
using Microsoft.Data.SqlClient;

namespace KapoorPis.Data;

public sealed class SqlConnectionFactory(DatabaseOptions options) : IDbConnectionFactory
{
    private readonly DatabaseOptions _options = options;

    public async Task<DbConnection> CreateOpenConnectionAsync(CancellationToken ct = default)
    {
        var connection = new SqlConnection(_options.ConnectionString);
        await connection.OpenAsync(ct);
        return connection;
    }
}

using System.Data;
using Dapper;
using KapoorPis.Data.Abstractions;

namespace KapoorPis.Data;

/// <summary>
/// Dapper implementation of <see cref="ISpExecutor"/>. All commands run with
/// <see cref="CommandType.StoredProcedure"/> against the existing SPs.
/// </summary>
public sealed class DapperSpExecutor(IDbConnectionFactory connectionFactory, DatabaseOptions options)
    : ISpExecutor
{
    private readonly IDbConnectionFactory _connectionFactory = connectionFactory;
    private readonly DatabaseOptions _options = options;

    private CommandDefinition Command(string sproc, object? param, CancellationToken ct) =>
        new(sproc, param,
            commandTimeout: _options.CommandTimeoutSeconds,
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct);

    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sproc, object? param = null, CancellationToken ct = default)
    {
        await using var conn = await _connectionFactory.CreateOpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<T>(Command(sproc, param, ct));
        return rows.ToList();
    }

    public async Task<T?> QuerySingleOrDefaultAsync<T>(string sproc, object? param = null, CancellationToken ct = default)
    {
        await using var conn = await _connectionFactory.CreateOpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<T>(Command(sproc, param, ct));
    }

    public async Task<int> ExecuteAsync(string sproc, object? param = null, CancellationToken ct = default)
    {
        await using var conn = await _connectionFactory.CreateOpenConnectionAsync(ct);
        return await conn.ExecuteAsync(Command(sproc, param, ct));
    }

    public async Task<T?> ExecuteScalarAsync<T>(string sproc, object? param = null, CancellationToken ct = default)
    {
        await using var conn = await _connectionFactory.CreateOpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<T>(Command(sproc, param, ct));
    }

    public async Task<TResult> QueryMultipleAsync<TResult>(
        string sproc,
        object? param,
        Func<SqlMapper.GridReader, Task<TResult>> read,
        CancellationToken ct = default)
    {
        await using var conn = await _connectionFactory.CreateOpenConnectionAsync(ct);
        using var grid = await conn.QueryMultipleAsync(Command(sproc, param, ct));
        return await read(grid);
    }

    public async Task<DataTable> QueryDataTableAsync(string sproc, object? param = null, CancellationToken ct = default)
    {
        await using var conn = await _connectionFactory.CreateOpenConnectionAsync(ct);
        await using var reader = await conn.ExecuteReaderAsync(Command(sproc, param, ct));
        var table = new DataTable();
        table.Load(reader);
        return table;
    }
}

using Dapper;

namespace KapoorPis.Data.Abstractions;

/// <summary>
/// Single choke-point for calling the (frozen) stored procedures. Every
/// repository goes through this so connection handling, command timeout and
/// (later) retry/logging are uniform. Generated repositories call these
/// methods passing the SP name, the parameter object and the @QryType.
/// </summary>
public interface ISpExecutor
{
    Task<IReadOnlyList<T>> QueryAsync<T>(string sproc, object? param = null, CancellationToken ct = default);

    Task<T?> QuerySingleOrDefaultAsync<T>(string sproc, object? param = null, CancellationToken ct = default);

    /// <summary>For Insert/Update/Delete SPs — returns affected rows.</summary>
    Task<int> ExecuteAsync(string sproc, object? param = null, CancellationToken ct = default);

    Task<T?> ExecuteScalarAsync<T>(string sproc, object? param = null, CancellationToken ct = default);

    /// <summary>For SPs that return multiple result sets (legacy DataSet returns).</summary>
    Task<TResult> QueryMultipleAsync<TResult>(
        string sproc,
        object? param,
        Func<SqlMapper.GridReader, Task<TResult>> read,
        CancellationToken ct = default);

    /// <summary>
    /// Loads the first result set into a DataTable — used by the RDLC report
    /// pipeline, which binds DataTables exactly like the legacy viewers did.
    /// </summary>
    Task<System.Data.DataTable> QueryDataTableAsync(string sproc, object? param = null, CancellationToken ct = default);
}

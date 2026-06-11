using Microsoft.Data.SqlClient;

namespace KapoorPis.CodeGen;

/// <summary>
/// Read-only DB introspection of the frozen stored procedures.
///   1. sys.parameters → authoritative parameter list/types.
///   2. sys.dm_exec_describe_first_result_set per (SP, QryType) → result shape.
///   3. Fallback for dynamic SQL/#temp shapes: execute the read call once with
///      safe parameters (@id=0, strings '', @QryType='BindGrid') inside a
///      rolled-back transaction and capture the reader's column schema.
/// Nothing here modifies the SPs or data.
/// </summary>
public sealed class SchemaHarvester(string connectionString)
{
    public async Task<SpSchema?> HarvestAsync(string spName, IReadOnlyCollection<string> readQryTypes)
    {
        await using var con = new SqlConnection(connectionString);
        await con.OpenAsync();

        var schema = new SpSchema { SpName = spName };

        // -- parameters --
        const string paramSql = """
            SELECT p.name, TYPE_NAME(p.user_type_id) AS type_name, p.max_length, p.is_output
            FROM sys.parameters p
            WHERE p.object_id = OBJECT_ID(@sp)
            ORDER BY p.parameter_id;
            """;
        await using (var cmd = new SqlCommand(paramSql, con))
        {
            cmd.Parameters.AddWithValue("@sp", spName);
            await using var r = await cmd.ExecuteReaderAsync();
            var any = false;
            while (await r.ReadAsync())
            {
                any = true;
                schema.Parameters.Add(new SpParamSchema
                {
                    Name = r.GetString(0).TrimStart('@'),
                    SqlType = r.GetString(1),
                    MaxLength = r.GetInt16(2),
                    IsOutput = r.GetBoolean(3)
                });
            }
            if (!any)
            {
                // SP might exist with zero params — verify existence
                await r.CloseAsync();
                await using var exists = new SqlCommand("SELECT OBJECT_ID(@sp)", con);
                exists.Parameters.AddWithValue("@sp", spName);
                if (await exists.ExecuteScalarAsync() is DBNull or null)
                    return null; // SP not in this DB
            }
        }

        // -- result shapes per read QryType --
        foreach (var qry in readQryTypes.DefaultIfEmpty("BindGrid"))
        {
            var shape = await DescribeAsync(con, spName, schema.Parameters, qry)
                        ?? await ExecuteAndCaptureAsync(con, spName, schema.Parameters, qry);
            schema.ResultShapes[qry] = shape;
        }
        return schema;
    }

    private static string BuildExecText(string spName, List<SpParamSchema> ps, string qryType)
    {
        var args = ps.Where(p => !p.IsOutput).Select(p =>
        {
            var name = p.Name;
            string value = name.Equals("QryType", StringComparison.OrdinalIgnoreCase)
                ? $"'{qryType}'"
                : SqlTypeMap.ToCSharp(p.SqlType) switch
                {
                    "string" => "''",
                    "bool" => "0",
                    "DateTime" or "DateTimeOffset" or "TimeSpan" => "NULL",
                    "byte[]" => "NULL",
                    "Guid" => "NULL",
                    _ => "0"
                };
            return $"@{name}={value}";
        });
        return $"EXEC [{spName}] {string.Join(", ", args)}";
    }

    private async Task<List<ResultColumn>?> DescribeAsync(
        SqlConnection con, string spName, List<SpParamSchema> ps, string qryType)
    {
        const string sql = """
            SELECT name, system_type_name, is_nullable
            FROM sys.dm_exec_describe_first_result_set(@tsql, NULL, 0)
            ORDER BY column_ordinal;
            """;
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.AddWithValue("@tsql", BuildExecText(spName, ps, qryType));
        var cols = new List<ResultColumn>();
        try
        {
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                if (r.IsDBNull(0)) return null; // dynamic SQL → name NULL row
                cols.Add(new ResultColumn
                {
                    Name = r.GetString(0),
                    SqlType = r.GetString(1),
                    IsNullable = !r.IsDBNull(2) && r.GetBoolean(2)
                });
            }
        }
        catch (SqlException)
        {
            return null;
        }
        return cols.Count > 0 ? cols : null;
    }

    private async Task<List<ResultColumn>?> ExecuteAndCaptureAsync(
        SqlConnection con, string spName, List<SpParamSchema> ps, string qryType)
    {
        // Reads only run read verbs; the rollback is belt-and-braces in case a
        // 'read' SP writes audit rows.
        await using var tx = (SqlTransaction)await con.BeginTransactionAsync();
        try
        {
            await using var cmd = new SqlCommand(BuildExecText(spName, ps, qryType), con, tx)
            {
                CommandTimeout = 60
            };
            await using var r = await cmd.ExecuteReaderAsync(System.Data.CommandBehavior.SchemaOnly);
            var schemaTable = await r.GetSchemaTableAsync();
            if (schemaTable is null) return null;
            var cols = new List<ResultColumn>();
            foreach (System.Data.DataRow row in schemaTable.Rows)
            {
                cols.Add(new ResultColumn
                {
                    Name = (string)row["ColumnName"],
                    SqlType = row["DataTypeName"] as string ?? "nvarchar",
                    IsNullable = row["AllowDBNull"] is true
                });
            }
            return cols.Count > 0 ? cols : null;
        }
        catch (SqlException)
        {
            return null;
        }
        finally
        {
            await tx.RollbackAsync();
        }
    }
}

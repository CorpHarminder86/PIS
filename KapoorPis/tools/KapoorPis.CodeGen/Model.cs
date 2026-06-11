namespace KapoorPis.CodeGen;

/// <summary>One BLL method extracted from HRServiceBLL.cs by Roslyn.</summary>
public sealed class CatalogMethod
{
    public string Region { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>DataTable | DataSet | bool | int | string | void | other</summary>
    public string ReturnKind { get; set; } = "";
    public List<MethodParam> Params { get; set; } = [];
    public string? SpName { get; set; }
    /// <summary>SP arguments in AddWithValue order.</summary>
    public List<SpArgument> SpArgs { get; set; } = [];
    /// <summary>Constant value of @QryType if present and constant.</summary>
    public string? QryType { get; set; }
    /// <summary>Fill (read) vs ExecuteNonQuery/ExecuteScalar (write/scalar).</summary>
    public string CallKind { get; set; } = "";
}

public sealed class MethodParam
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
}

public sealed class SpArgument
{
    /// <summary>SP parameter name without '@'.</summary>
    public string Name { get; set; } = "";
    /// <summary>Literal constant if the call site passed one ("" / 0 / "BindGrid").</summary>
    public string? ConstantValue { get; set; }
    /// <summary>Method parameter name if the call site forwarded one.</summary>
    public string? FromMethodParam { get; set; }
}

/// <summary>SP metadata harvested read-only from the database.</summary>
public sealed class SpSchema
{
    public string SpName { get; set; } = "";
    public List<SpParamSchema> Parameters { get; set; } = [];
    /// <summary>Result shape per QryType (BindGrid, Search, ...). Null list = shape unresolvable.</summary>
    public Dictionary<string, List<ResultColumn>?> ResultShapes { get; set; } = [];
}

public sealed class SpParamSchema
{
    public string Name { get; set; } = "";
    public string SqlType { get; set; } = "";
    public short MaxLength { get; set; }
    public bool IsOutput { get; set; }
}

public sealed class ResultColumn
{
    public string Name { get; set; } = "";
    public string SqlType { get; set; } = "";
    public bool IsNullable { get; set; }
}

public static class SqlTypeMap
{
    /// <summary>SQL type → C# type (non-nullable form).</summary>
    public static string ToCSharp(string sqlType)
    {
        var t = sqlType.ToLowerInvariant();
        var paren = t.IndexOf('(');
        if (paren > 0) t = t[..paren];
        return t switch
        {
            "int" => "int",
            "bigint" => "long",
            "smallint" => "short",
            "tinyint" => "byte",
            "bit" => "bool",
            "decimal" or "numeric" or "money" or "smallmoney" => "decimal",
            "float" => "double",
            "real" => "float",
            "date" or "datetime" or "datetime2" or "smalldatetime" => "DateTime",
            "datetimeoffset" => "DateTimeOffset",
            "time" => "TimeSpan",
            "uniqueidentifier" => "Guid",
            "varbinary" or "binary" or "image" or "timestamp" or "rowversion" => "byte[]",
            _ => "string" // varchar/nvarchar/char/nchar/text/ntext/xml/sql_variant
        };
    }

    public static bool IsReferenceType(string csType) => csType is "string" or "byte[]";

    /// <summary>Default literal used when a verb doesn't supply the value (legacy passed 0/""/false).</summary>
    public static string DefaultLiteral(string csType) => csType switch
    {
        "int" or "long" or "short" or "byte" => "0",
        "bool" => "false",
        "decimal" => "0m",
        "double" => "0d",
        "float" => "0f",
        "string" => "\"\"",
        _ => "null"
    };
}

using System.Text;

namespace KapoorPis.CodeGen;

/// <summary>
/// Emits the per-entity vertical slice for every master SP, cloning the
/// hand-written Country reference slice:
///   Domain DTO+Request → Dapper repository → Application service →
///   API controller → typed client → Blazor list page + edit dialog,
/// plus DI registration and nav-menu manifests.
/// All output lands in Generated/ folders as *.g.cs / *.razor and is meant to
/// be committed; hand-promotion happens by moving a file out of Generated/.
/// </summary>
public sealed class MasterEmitter(string repoRoot)
{
    private static readonly string[] StandardVerbs =
        ["BindGrid", "Search", "CheckExist", "CheckExistEdit", "Insert", "Update", "Delete"];

    private static readonly HashSet<string> AuditColumns = new(StringComparer.OrdinalIgnoreCase)
        { "Isdeleted", "IsDeleted", "CreatedOn", "CreatedBy", "ModifiedOn", "ModifiedBy" };

    private readonly string _src = Path.Combine(repoRoot, "src");

    public sealed record EntityModel(
        string Entity,
        string SpName,
        SpSchema Schema,
        HashSet<string> Verbs,
        List<ResultColumn> GridColumns);

    /// <summary>Build entity models from the catalog + harvest; returns emit-ready masters.</summary>
    public static List<EntityModel> SelectMasters(
        List<CatalogMethod> catalog,
        Dictionary<string, SpSchema> harvest,
        HashSet<string> skipEntities)
    {
        var bySp = catalog
            .Where(c => c.SpName is not null && c.SpName.StartsWith("ED_Master_", StringComparison.Ordinal)
                        && c.SpName.EndsWith("_All", StringComparison.Ordinal))
            .GroupBy(c => c.SpName!);

        var result = new List<EntityModel>();
        foreach (var g in bySp)
        {
            var entity = Pascal(g.Key["ED_Master_".Length..^"_All".Length].Replace("_", ""));
            if (skipEntities.Contains(entity)) continue;
            if (!harvest.TryGetValue(g.Key, out var schema)) continue;

            var verbs = g.Select(c => c.QryType).Where(q => q is not null)
                .Select(q => q!).ToHashSet(StringComparer.OrdinalIgnoreCase);
            verbs.IntersectWith(StandardVerbs);

            // Must have a grid shape and the core verbs to be worth a page.
            var grid = schema.ResultShapes.GetValueOrDefault("BindGrid")
                       ?? schema.ResultShapes.GetValueOrDefault("Search");
            if (grid is null || grid.Count == 0) continue;
            if (!verbs.Contains("BindGrid") || !verbs.Contains("Insert")) continue;

            // All input params must be simple scalars and valid identifiers.
            if (schema.Parameters.Any(p => p.IsOutput)) continue;
            if (schema.Parameters.Any(p => !IsValidIdentifier(p.Name))) continue;
            if (KeyParam(schema) is null) continue;
            if (grid.Any(c => !IsValidIdentifier(c.Name))) continue;

            result.Add(new EntityModel(entity, g.Key, schema, verbs, grid));
        }
        return result.OrderBy(e => e.Entity, StringComparer.Ordinal).ToList();
    }

    public void EmitAll(List<EntityModel> masters)
    {
        foreach (var dir in new[]
                 {
                     Path.Combine(_src, "KapoorPis.Domain", "Generated", "Masters"),
                     Path.Combine(_src, "KapoorPis.Data", "Generated", "Masters"),
                     Path.Combine(_src, "KapoorPis.Application", "Generated", "Masters"),
                     Path.Combine(_src, "KapoorPis.Api", "Generated", "Masters"),
                     Path.Combine(_src, "KapoorPis.Client", "Generated", "Masters"),
                     Path.Combine(_src, "KapoorPis.Blazor", "Components", "Pages", "Masters", "Generated"),
                     Path.Combine(_src, "KapoorPis.Blazor", "Generated"),
                     Path.Combine(_src, "KapoorPis.Data", "Generated"),
                     Path.Combine(_src, "KapoorPis.Application", "Generated"),
                     Path.Combine(_src, "KapoorPis.Client", "Generated")
                 })
            Directory.CreateDirectory(dir);

        foreach (var m in masters)
        {
            File.WriteAllText(P("KapoorPis.Domain", "Generated", "Masters", $"{m.Entity}.g.cs"), EmitDomain(m));
            File.WriteAllText(P("KapoorPis.Data", "Generated", "Masters", $"{m.Entity}Repository.g.cs"), EmitRepository(m));
            File.WriteAllText(P("KapoorPis.Application", "Generated", "Masters", $"{m.Entity}Service.g.cs"), EmitService(m));
            File.WriteAllText(P("KapoorPis.Api", "Generated", "Masters", $"{m.Entity}Controller.g.cs"), EmitController(m));
            File.WriteAllText(P("KapoorPis.Client", "Generated", "Masters", $"{m.Entity}ApiClient.g.cs"), EmitClient(m));
            File.WriteAllText(P("KapoorPis.Blazor", "Components", "Pages", "Masters", "Generated", $"{m.Entity}Page.razor"), EmitListPage(m));
            File.WriteAllText(P("KapoorPis.Blazor", "Components", "Pages", "Masters", "Generated", $"{m.Entity}EditDialog.razor"), EmitDialog(m));
        }

        File.WriteAllText(P("KapoorPis.Data", "Generated", "GeneratedMasterRegistrations.g.cs"), EmitDataRegistrations(masters));
        File.WriteAllText(P("KapoorPis.Application", "Generated", "GeneratedMasterRegistrations.g.cs"), EmitAppRegistrations(masters));
        File.WriteAllText(P("KapoorPis.Client", "Generated", "GeneratedMasterRegistrations.g.cs"), EmitClientRegistrations(masters));
        File.WriteAllText(P("KapoorPis.Blazor", "Generated", "GeneratedMasterNav.g.cs"), EmitNav(masters));
    }

    private string P(params string[] parts) => Path.Combine([_src, .. parts]);

    // ---------- naming helpers ----------

    internal static string Pascal(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new StringBuilder(s.Length);
        var upperNext = true;
        foreach (var ch in s)
        {
            if (!char.IsLetterOrDigit(ch)) { upperNext = true; continue; }
            sb.Append(upperNext ? char.ToUpperInvariant(ch) : ch);
            upperNext = false;
        }
        var result = sb.ToString();
        return result.Length > 0 && char.IsDigit(result[0]) ? "_" + result : result;
    }

    private static bool IsValidIdentifier(string s) =>
        s.Length > 0 && (char.IsLetter(s[0]) || s[0] == '_') && s.All(c => char.IsLetterOrDigit(c) || c == '_');

    private static string Kebab(string entity)
    {
        var sb = new StringBuilder();
        foreach (var ch in entity)
        {
            if (char.IsUpper(ch) && sb.Length > 0) sb.Append('-');
            sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    private static string Title(string entity)
    {
        var sb = new StringBuilder();
        foreach (var ch in entity)
        {
            if (char.IsUpper(ch) && sb.Length > 0) sb.Append(' ');
            sb.Append(ch);
        }
        return sb.ToString();
    }

    private static SpParamSchema? KeyParam(SpSchema schema) =>
        schema.Parameters.FirstOrDefault(p =>
            SqlTypeMap.ToCSharp(p.SqlType) == "int" &&
            !p.Name.Equals("QryType", StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<SpParamSchema> ValueParams(SpSchema schema)
    {
        var key = KeyParam(schema);
        return schema.Parameters.Where(p =>
            p != key &&
            !p.Name.Equals("QryType", StringComparison.OrdinalIgnoreCase) &&
            !p.Name.Equals("CreatedBy", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Request property name for an SP param (PascalCase, key param → "Id", deduped).</summary>
    private static string ReqProp(SpSchema schema, SpParamSchema p)
    {
        var key = KeyParam(schema);
        if (p == key) return "Id";
        var taken = new HashSet<string>(StringComparer.Ordinal) { "Id" };
        foreach (var other in ValueParams(schema))
        {
            var name = Pascal(other.Name);
            while (!taken.Add(name)) name += "X";
            if (other == p) return name;
        }
        return Pascal(p.Name);
    }

    private static string CsType(SpParamSchema p)
    {
        var t = SqlTypeMap.ToCSharp(p.SqlType);
        return t == "DateTime" ? "DateTime?" : t;
    }

    private static string ColCsType(ResultColumn c)
    {
        var t = SqlTypeMap.ToCSharp(c.SqlType);
        if (t == "string") return "string?";
        if (t == "byte[]") return "byte[]?";
        return c.IsNullable ? t + "?" : t;
    }

    /// <summary>DTO key column: first int column whose name ends with "id".</summary>
    private static ResultColumn? GridKeyColumn(EntityModel m) =>
        m.GridColumns.FirstOrDefault(c => SqlTypeMap.ToCSharp(c.SqlType) == "int" &&
                                          c.Name.EndsWith("id", StringComparison.OrdinalIgnoreCase))
        ?? m.GridColumns.FirstOrDefault(c => SqlTypeMap.ToCSharp(c.SqlType) == "int");

    private static List<ResultColumn> DisplayColumns(EntityModel m)
    {
        var key = GridKeyColumn(m);
        return m.GridColumns
            .Where(c => c != key && !AuditColumns.Contains(c.Name))
            .Where(c => SqlTypeMap.ToCSharp(c.SqlType) is "string" or "int" or "long" or "short" or "decimal" or "double" or "DateTime" or "bool")
            .Take(6)
            .ToList();
    }

    /// <summary>Best-effort map: request property → grid column (baked at generation time).</summary>
    private static ResultColumn? MapRequestPropToColumn(EntityModel m, SpParamSchema p)
    {
        static string Norm(string s) => new([.. s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);
        var prop = ReqProp(m.Schema, p);
        var norm = Norm(prop);
        var entity = Norm(m.Entity);
        var paramCs = SqlTypeMap.ToCSharp(p.SqlType);
        bool Compatible(ResultColumn c) => SqlTypeMap.ToCSharp(c.SqlType) == paramCs;

        // exact
        var exact = m.GridColumns.FirstOrDefault(c => Compatible(c) && Norm(c.Name) == norm);
        if (exact is not null) return exact;
        // entity-prefixed (Name → CountryName)
        var prefixed = m.GridColumns.FirstOrDefault(c => Compatible(c) && Norm(c.Name) == entity + norm);
        if (prefixed is not null) return prefixed;
        // longest common suffix ≥ 4 (CounCode → CountryCode)
        ResultColumn? best = null;
        var bestLen = 3;
        foreach (var c in m.GridColumns.Where(c => Compatible(c) && !AuditColumns.Contains(c.Name)))
        {
            var cn = Norm(c.Name);
            var len = 0;
            while (len < cn.Length && len < norm.Length && cn[^(len + 1)] == norm[^(len + 1)]) len++;
            if (len > bestLen) { best = c; bestLen = len; }
        }
        return best;
    }

    private static string VerbArgs(EntityModel m, string verb)
    {
        // Build the anonymous parameter object for one verb, mirroring the
        // legacy call sites: request values where the verb carries data,
        // type defaults elsewhere, constant @QryType, @CreatedBy for writes.
        var schema = m.Schema;
        var key = KeyParam(schema)!;
        var parts = new List<string>();
        foreach (var p in schema.Parameters)
        {
            string value;
            if (p.Name.Equals("QryType", StringComparison.OrdinalIgnoreCase))
                value = $"\"{verb}\"";
            else if (p.Name.Equals("CreatedBy", StringComparison.OrdinalIgnoreCase))
                value = verb is "Insert" or "Update" or "Delete" ? "createdBy" : "\"\"";
            else if (p == key)
                value = verb switch
                {
                    "Update" or "CheckExistEdit" => "request.Id",
                    "Delete" => "id",
                    _ => "0"
                };
            else
            {
                value = verb switch
                {
                    "Insert" or "Update" or "Search" or "CheckExist" or "CheckExistEdit"
                        => $"request.{ReqProp(schema, p)}",
                    _ => SqlTypeMap.DefaultLiteral(SqlTypeMap.ToCSharp(p.SqlType))
                };
                if (value == "null")
                    value = $"({CsType(p)}{(CsType(p).EndsWith('?') ? "" : "?")})null";
            }
            parts.Add($"{Ident(p.Name)} = {value}");
        }
        return string.Join(", ", parts);
    }

    private static string Ident(string name) =>
        IsCsKeyword(name) ? "@" + name : name;

    private static bool IsCsKeyword(string s) => s is "new" or "class" or "event" or "object" or "string"
        or "base" or "default" or "delegate" or "operator" or "params" or "ref" or "out" or "in" or "is";

    // ---------- emitters ----------

    private static string Header => """
        // <auto-generated>
        // Generated by KapoorPis.CodeGen from HRServiceBLL.cs + read-only SP schema
        // harvest. Regenerate with: dotnet run --project tools/KapoorPis.CodeGen.
        // Hand-edits will be overwritten — promote the file out of Generated/ first.
        // </auto-generated>

        """;

    private string EmitDomain(EntityModel m)
    {
        var sb = new StringBuilder(Header);
        sb.AppendLine("namespace KapoorPis.Domain.Masters;");
        sb.AppendLine();
        sb.AppendLine($"/// <summary>Row returned by the frozen SP <c>{m.SpName}</c> (QryType=BindGrid/Search).</summary>");
        sb.AppendLine($"public sealed class {m.Entity}Dto");
        sb.AppendLine("{");
        foreach (var c in m.GridColumns)
        {
            var t = ColCsType(c);
            var init = t == "string?" ? "" : "";
            sb.AppendLine($"    public {t} {Ident(c.Name)} {{ get; set; }}{init}");
        }
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"/// <summary>Payload for <c>{m.SpName}</c> Insert/Update/Search/CheckExist.</summary>");
        sb.AppendLine($"public sealed class {m.Entity}Request");
        sb.AppendLine("{");
        sb.AppendLine("    public int Id { get; set; }");
        foreach (var p in ValueParams(m.Schema))
        {
            var t = CsType(p);
            var def = t == "string" ? " = string.Empty;" : "";
            sb.AppendLine($"    public {t} {ReqProp(m.Schema, p)} {{ get; set; }}{def}");
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitRepository(EntityModel m)
    {
        var sb = new StringBuilder(Header);
        sb.AppendLine("using KapoorPis.Data.Abstractions;");
        sb.AppendLine("using KapoorPis.Domain.Masters;");
        sb.AppendLine();
        sb.AppendLine("namespace KapoorPis.Data.Repositories;");
        sb.AppendLine();
        sb.AppendLine($"public interface I{m.Entity}Repository");
        sb.AppendLine("{");
        sb.AppendLine($"    Task<IReadOnlyList<{m.Entity}Dto>> GetAllAsync(CancellationToken ct = default);");
        if (m.Verbs.Contains("Search"))
            sb.AppendLine($"    Task<IReadOnlyList<{m.Entity}Dto>> SearchAsync({m.Entity}Request request, CancellationToken ct = default);");
        if (m.Verbs.Contains("CheckExist"))
            sb.AppendLine($"    Task<bool> ExistsAsync({m.Entity}Request request, CancellationToken ct = default);");
        if (m.Verbs.Contains("CheckExistEdit"))
            sb.AppendLine($"    Task<bool> ExistsForEditAsync({m.Entity}Request request, CancellationToken ct = default);");
        sb.AppendLine($"    Task<int> InsertAsync({m.Entity}Request request, string createdBy, CancellationToken ct = default);");
        if (m.Verbs.Contains("Update"))
            sb.AppendLine($"    Task<int> UpdateAsync({m.Entity}Request request, string createdBy, CancellationToken ct = default);");
        if (m.Verbs.Contains("Delete"))
            sb.AppendLine("    Task<int> DeleteAsync(int id, string createdBy, CancellationToken ct = default);");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"public sealed class {m.Entity}Repository(ISpExecutor sp) : I{m.Entity}Repository");
        sb.AppendLine("{");
        sb.AppendLine($"    private const string Sproc = \"{m.SpName}\";");
        sb.AppendLine("    private readonly ISpExecutor _sp = sp;");
        sb.AppendLine();
        sb.AppendLine($"    public Task<IReadOnlyList<{m.Entity}Dto>> GetAllAsync(CancellationToken ct = default) =>");
        sb.AppendLine($"        _sp.QueryAsync<{m.Entity}Dto>(Sproc, new {{ {VerbArgs(m, "BindGrid")} }}, ct);");
        if (m.Verbs.Contains("Search"))
        {
            sb.AppendLine();
            sb.AppendLine($"    public Task<IReadOnlyList<{m.Entity}Dto>> SearchAsync({m.Entity}Request request, CancellationToken ct = default) =>");
            sb.AppendLine($"        _sp.QueryAsync<{m.Entity}Dto>(Sproc, new {{ {VerbArgs(m, "Search")} }}, ct);");
        }
        if (m.Verbs.Contains("CheckExist"))
        {
            sb.AppendLine();
            sb.AppendLine($"    public async Task<bool> ExistsAsync({m.Entity}Request request, CancellationToken ct = default) =>");
            sb.AppendLine($"        (await _sp.QueryAsync<{m.Entity}Dto>(Sproc, new {{ {VerbArgs(m, "CheckExist")} }}, ct)).Count > 0;");
        }
        if (m.Verbs.Contains("CheckExistEdit"))
        {
            sb.AppendLine();
            sb.AppendLine($"    public async Task<bool> ExistsForEditAsync({m.Entity}Request request, CancellationToken ct = default) =>");
            sb.AppendLine($"        (await _sp.QueryAsync<{m.Entity}Dto>(Sproc, new {{ {VerbArgs(m, "CheckExistEdit")} }}, ct)).Count > 0;");
        }
        sb.AppendLine();
        sb.AppendLine($"    public Task<int> InsertAsync({m.Entity}Request request, string createdBy, CancellationToken ct = default) =>");
        sb.AppendLine($"        _sp.ExecuteAsync(Sproc, new {{ {VerbArgs(m, "Insert")} }}, ct);");
        if (m.Verbs.Contains("Update"))
        {
            sb.AppendLine();
            sb.AppendLine($"    public Task<int> UpdateAsync({m.Entity}Request request, string createdBy, CancellationToken ct = default) =>");
            sb.AppendLine($"        _sp.ExecuteAsync(Sproc, new {{ {VerbArgs(m, "Update")} }}, ct);");
        }
        if (m.Verbs.Contains("Delete"))
        {
            sb.AppendLine();
            sb.AppendLine("    public Task<int> DeleteAsync(int id, string createdBy, CancellationToken ct = default) =>");
            sb.AppendLine($"        _sp.ExecuteAsync(Sproc, new {{ {VerbArgs(m, "Delete")} }}, ct);");
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitService(EntityModel m)
    {
        var stringCols = m.GridColumns
            .Where(c => SqlTypeMap.ToCSharp(c.SqlType) == "string" && !AuditColumns.Contains(c.Name))
            .Take(4).ToList();
        var filter = stringCols.Count == 0
            ? "true"
            : string.Join(" ||\n                    ", stringCols.Select(c =>
                $"(x.{Ident(c.Name)}?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)"));

        var sb = new StringBuilder(Header);
        sb.AppendLine("using KapoorPis.Application.Abstractions;");
        sb.AppendLine("using KapoorPis.Data.Repositories;");
        sb.AppendLine("using KapoorPis.Domain.Common;");
        sb.AppendLine("using KapoorPis.Domain.Masters;");
        sb.AppendLine();
        sb.AppendLine("namespace KapoorPis.Application.Masters;");
        sb.AppendLine();
        sb.AppendLine($"public interface I{m.Entity}Service");
        sb.AppendLine("{");
        sb.AppendLine($"    Task<PagedResult<{m.Entity}Dto>> GetAllAsync(int page, int pageSize, string? search, CancellationToken ct = default);");
        sb.AppendLine($"    Task<ApiResult> CreateAsync({m.Entity}Request request, CancellationToken ct = default);");
        if (m.Verbs.Contains("Update"))
            sb.AppendLine($"    Task<ApiResult> UpdateAsync({m.Entity}Request request, CancellationToken ct = default);");
        if (m.Verbs.Contains("Delete"))
            sb.AppendLine("    Task<ApiResult> DeleteAsync(int id, CancellationToken ct = default);");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"public sealed class {m.Entity}Service(I{m.Entity}Repository repository, IUserContext userContext) : I{m.Entity}Service");
        sb.AppendLine("{");
        sb.AppendLine($"    private readonly I{m.Entity}Repository _repository = repository;");
        sb.AppendLine("    private readonly IUserContext _userContext = userContext;");
        sb.AppendLine();
        sb.AppendLine($"    public async Task<PagedResult<{m.Entity}Dto>> GetAllAsync(int page, int pageSize, string? search, CancellationToken ct = default)");
        sb.AppendLine("    {");
        sb.AppendLine("        var all = await _repository.GetAllAsync(ct);");
        sb.AppendLine("        if (!string.IsNullOrWhiteSpace(search))");
        sb.AppendLine("        {");
        sb.AppendLine("            var term = search.Trim();");
        sb.AppendLine("            all = all.Where(x =>");
        sb.AppendLine($"                    {filter})");
        sb.AppendLine("                .ToList();");
        sb.AppendLine("        }");
        sb.AppendLine($"        return PagedResult<{m.Entity}Dto>.Create(all, page, pageSize);");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    public async Task<ApiResult> CreateAsync({m.Entity}Request request, CancellationToken ct = default)");
        sb.AppendLine("    {");
        if (m.Verbs.Contains("CheckExist"))
        {
            sb.AppendLine("        if (await _repository.ExistsAsync(request, ct))");
            sb.AppendLine($"            return ApiResult.Fail(\"A {Title(m.Entity).ToLowerInvariant()} with the same values already exists.\");");
        }
        sb.AppendLine("        var rows = await _repository.InsertAsync(request, _userContext.AuditUser, ct);");
        sb.AppendLine($"        return rows > 0 ? ApiResult.Ok(rows, \"{Title(m.Entity)} created.\") : ApiResult.Fail(\"Create failed.\");");
        sb.AppendLine("    }");
        if (m.Verbs.Contains("Update"))
        {
            sb.AppendLine();
            sb.AppendLine($"    public async Task<ApiResult> UpdateAsync({m.Entity}Request request, CancellationToken ct = default)");
            sb.AppendLine("    {");
            if (m.Verbs.Contains("CheckExistEdit"))
            {
                sb.AppendLine("        if (await _repository.ExistsForEditAsync(request, ct))");
                sb.AppendLine($"            return ApiResult.Fail(\"Another {Title(m.Entity).ToLowerInvariant()} with the same values already exists.\");");
            }
            sb.AppendLine("        var rows = await _repository.UpdateAsync(request, _userContext.AuditUser, ct);");
            sb.AppendLine($"        return rows > 0 ? ApiResult.Ok(rows, \"{Title(m.Entity)} updated.\") : ApiResult.Fail(\"Update failed.\");");
            sb.AppendLine("    }");
        }
        if (m.Verbs.Contains("Delete"))
        {
            sb.AppendLine();
            sb.AppendLine("    public async Task<ApiResult> DeleteAsync(int id, CancellationToken ct = default)");
            sb.AppendLine("    {");
            sb.AppendLine("        var rows = await _repository.DeleteAsync(id, _userContext.AuditUser, ct);");
            sb.AppendLine($"        return rows > 0 ? ApiResult.Ok(rows, \"{Title(m.Entity)} deleted.\") : ApiResult.Fail(\"Delete failed.\");");
            sb.AppendLine("    }");
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitController(EntityModel m)
    {
        var route = Kebab(m.Entity);
        var sb = new StringBuilder(Header);
        sb.AppendLine("using KapoorPis.Application.Masters;");
        sb.AppendLine("using KapoorPis.Domain.Common;");
        sb.AppendLine("using KapoorPis.Domain.Masters;");
        sb.AppendLine("using Microsoft.AspNetCore.Authorization;");
        sb.AppendLine("using Microsoft.AspNetCore.Mvc;");
        sb.AppendLine();
        sb.AppendLine("namespace KapoorPis.Api.Controllers;");
        sb.AppendLine();
        sb.AppendLine("[ApiController]");
        sb.AppendLine($"[Route(\"api/masters/{route}\")]");
        sb.AppendLine("[Authorize]");
        sb.AppendLine($"public sealed class {m.Entity}Controller(I{m.Entity}Service service) : ControllerBase");
        sb.AppendLine("{");
        sb.AppendLine($"    private readonly I{m.Entity}Service _service = service;");
        sb.AppendLine();
        sb.AppendLine("    [HttpGet]");
        sb.AppendLine($"    public Task<PagedResult<{m.Entity}Dto>> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] string? search = null, CancellationToken ct = default) =>");
        sb.AppendLine("        _service.GetAllAsync(page, pageSize, search, ct);");
        sb.AppendLine();
        sb.AppendLine("    [HttpPost]");
        sb.AppendLine($"    public Task<ApiResult> Create([FromBody] {m.Entity}Request request, CancellationToken ct = default) =>");
        sb.AppendLine("        _service.CreateAsync(request, ct);");
        if (m.Verbs.Contains("Update"))
        {
            sb.AppendLine();
            sb.AppendLine("    [HttpPut]");
            sb.AppendLine($"    public Task<ApiResult> Update([FromBody] {m.Entity}Request request, CancellationToken ct = default) =>");
            sb.AppendLine("        _service.UpdateAsync(request, ct);");
        }
        if (m.Verbs.Contains("Delete"))
        {
            sb.AppendLine();
            sb.AppendLine("    [HttpDelete(\"{id:int}\")]");
            sb.AppendLine("    public Task<ApiResult> Delete(int id, CancellationToken ct = default) =>");
            sb.AppendLine("        _service.DeleteAsync(id, ct);");
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitClient(EntityModel m)
    {
        var route = Kebab(m.Entity);
        var sb = new StringBuilder(Header);
        sb.AppendLine("using System.Net.Http.Json;");
        sb.AppendLine("using KapoorPis.Client.Auth;");
        sb.AppendLine("using KapoorPis.Domain.Common;");
        sb.AppendLine("using KapoorPis.Domain.Masters;");
        sb.AppendLine();
        sb.AppendLine("namespace KapoorPis.Client.Masters;");
        sb.AppendLine();
        sb.AppendLine($"public interface I{m.Entity}Api");
        sb.AppendLine("{");
        sb.AppendLine($"    Task<PagedResult<{m.Entity}Dto>?> GetAllAsync(int page, int pageSize, string? search, CancellationToken ct = default);");
        sb.AppendLine($"    Task<ApiResult?> CreateAsync({m.Entity}Request request, CancellationToken ct = default);");
        if (m.Verbs.Contains("Update"))
            sb.AppendLine($"    Task<ApiResult?> UpdateAsync({m.Entity}Request request, CancellationToken ct = default);");
        if (m.Verbs.Contains("Delete"))
            sb.AppendLine("    Task<ApiResult?> DeleteAsync(int id, CancellationToken ct = default);");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"public sealed class {m.Entity}ApiClient(HttpClient http, IAuthTokenProvider tokens)");
        sb.AppendLine($"    : AuthorizedApiClient(http, tokens), I{m.Entity}Api");
        sb.AppendLine("{");
        sb.AppendLine($"    private const string BasePath = \"api/masters/{route}\";");
        sb.AppendLine();
        sb.AppendLine($"    public async Task<PagedResult<{m.Entity}Dto>?> GetAllAsync(int page, int pageSize, string? search, CancellationToken ct = default)");
        sb.AppendLine("    {");
        sb.AppendLine("        var url = $\"{BasePath}?page={page}&pageSize={pageSize}\";");
        sb.AppendLine("        if (!string.IsNullOrWhiteSpace(search))");
        sb.AppendLine("            url += $\"&search={Uri.EscapeDataString(search)}\";");
        sb.AppendLine("        var client = await ClientAsync(ct);");
        sb.AppendLine($"        return await client.GetFromJsonAsync<PagedResult<{m.Entity}Dto>>(url, ct);");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    public async Task<ApiResult?> CreateAsync({m.Entity}Request request, CancellationToken ct = default)");
        sb.AppendLine("    {");
        sb.AppendLine("        var client = await ClientAsync(ct);");
        sb.AppendLine("        var response = await client.PostAsJsonAsync(BasePath, request, ct);");
        sb.AppendLine("        return await response.Content.ReadFromJsonAsync<ApiResult>(ct);");
        sb.AppendLine("    }");
        if (m.Verbs.Contains("Update"))
        {
            sb.AppendLine();
            sb.AppendLine($"    public async Task<ApiResult?> UpdateAsync({m.Entity}Request request, CancellationToken ct = default)");
            sb.AppendLine("    {");
            sb.AppendLine("        var client = await ClientAsync(ct);");
            sb.AppendLine("        var response = await client.PutAsJsonAsync(BasePath, request, ct);");
            sb.AppendLine("        return await response.Content.ReadFromJsonAsync<ApiResult>(ct);");
            sb.AppendLine("    }");
        }
        if (m.Verbs.Contains("Delete"))
        {
            sb.AppendLine();
            sb.AppendLine("    public async Task<ApiResult?> DeleteAsync(int id, CancellationToken ct = default)");
            sb.AppendLine("    {");
            sb.AppendLine("        var client = await ClientAsync(ct);");
            sb.AppendLine("        var response = await client.DeleteAsync($\"{BasePath}/{id}\", ct);");
            sb.AppendLine("        return await response.Content.ReadFromJsonAsync<ApiResult>(ct);");
            sb.AppendLine("    }");
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitListPage(EntityModel m)
    {
        var route = Kebab(m.Entity);
        var title = Title(m.Entity);
        var cols = DisplayColumns(m);
        var keyCol = GridKeyColumn(m);
        var nameCol = cols.FirstOrDefault(c => SqlTypeMap.ToCSharp(c.SqlType) == "string") ?? cols.FirstOrDefault();

        var sb = new StringBuilder();
        sb.AppendLine("@* <auto-generated> KapoorPis.CodeGen — promote out of Generated/ before hand-editing. </auto-generated> *@");
        sb.AppendLine($"@page \"/masters/{route}\"");
        sb.AppendLine("@attribute [Authorize]");
        sb.AppendLine($"@inject I{m.Entity}Api Api");
        sb.AppendLine("@inject IDialogService DialogService");
        sb.AppendLine("@inject ISnackbar Snackbar");
        sb.AppendLine();
        sb.AppendLine($"<PageTitle>{title} · Kapoor PIS</PageTitle>");
        sb.AppendLine();
        sb.AppendLine($"<MudText Typo=\"Typo.h4\" GutterBottom=\"true\">{title}</MudText>");
        sb.AppendLine("<MudText Typo=\"Typo.body2\" Class=\"mud-text-secondary mb-4\">");
        sb.AppendLine($"    Backed by the frozen stored procedure <code>{m.SpName}</code>.");
        sb.AppendLine("</MudText>");
        sb.AppendLine();
        sb.AppendLine($"<MudTable @ref=\"_table\" T=\"{m.Entity}Dto\" ServerData=\"LoadAsync\" Hover=\"true\" Bordered=\"true\"");
        sb.AppendLine("          Dense=\"true\" Striped=\"true\" Elevation=\"2\">");
        sb.AppendLine("    <ToolBarContent>");
        sb.AppendLine($"        <MudText Typo=\"Typo.h6\">{title}</MudText>");
        sb.AppendLine("        <MudSpacer />");
        sb.AppendLine("        <MudTextField T=\"string\" Value=\"_search\" ValueChanged=\"OnSearchChangedAsync\" Placeholder=\"Search\"");
        sb.AppendLine("                      Adornment=\"Adornment.Start\" AdornmentIcon=\"@Icons.Material.Filled.Search\"");
        sb.AppendLine("                      IconSize=\"Size.Medium\" Class=\"mt-0 mr-4\" Clearable=\"true\" />");
        sb.AppendLine("        <MudButton Variant=\"Variant.Filled\" Color=\"Color.Primary\" StartIcon=\"@Icons.Material.Filled.Add\"");
        sb.AppendLine("                   OnClick=\"@(() => OpenDialogAsync(null))\">Add</MudButton>");
        sb.AppendLine("    </ToolBarContent>");
        sb.AppendLine("    <HeaderContent>");
        foreach (var c in cols)
            sb.AppendLine($"        <MudTh>{Title(Pascal(c.Name))}</MudTh>");
        sb.AppendLine("        <MudTh Style=\"text-align:right\">Actions</MudTh>");
        sb.AppendLine("    </HeaderContent>");
        sb.AppendLine("    <RowTemplate>");
        foreach (var c in cols)
            sb.AppendLine($"        <MudTd DataLabel=\"{Title(Pascal(c.Name))}\">@context.{Ident(c.Name)}</MudTd>");
        sb.AppendLine("        <MudTd Style=\"text-align:right\">");
        if (m.Verbs.Contains("Update"))
        {
            sb.AppendLine("            <MudIconButton Icon=\"@Icons.Material.Filled.Edit\" Size=\"Size.Small\" Color=\"Color.Primary\"");
            sb.AppendLine("                           OnClick=\"@(() => OpenDialogAsync(context))\" />");
        }
        if (m.Verbs.Contains("Delete") && keyCol is not null)
        {
            sb.AppendLine("            <MudIconButton Icon=\"@Icons.Material.Filled.Delete\" Size=\"Size.Small\" Color=\"Color.Error\"");
            sb.AppendLine("                           OnClick=\"@(() => DeleteAsync(context))\" />");
        }
        sb.AppendLine("        </MudTd>");
        sb.AppendLine("    </RowTemplate>");
        sb.AppendLine("    <NoRecordsContent>");
        sb.AppendLine($"        <MudText>No records found.</MudText>");
        sb.AppendLine("    </NoRecordsContent>");
        sb.AppendLine("    <PagerContent>");
        sb.AppendLine("        <MudTablePager PageSizeOptions=\"new[] { 10, 25, 50, 100 }\" />");
        sb.AppendLine("    </PagerContent>");
        sb.AppendLine("</MudTable>");
        sb.AppendLine();
        sb.AppendLine("@code {");
        sb.AppendLine($"    private MudTable<{m.Entity}Dto> _table = default!;");
        sb.AppendLine("    private string? _search;");
        sb.AppendLine();
        sb.AppendLine($"    private async Task<TableData<{m.Entity}Dto>> LoadAsync(TableState state, CancellationToken token)");
        sb.AppendLine("    {");
        sb.AppendLine("        var result = await Api.GetAllAsync(state.Page + 1, state.PageSize, _search, token);");
        sb.AppendLine($"        return new TableData<{m.Entity}Dto>");
        sb.AppendLine("        {");
        sb.AppendLine("            Items = result?.Items ?? [],");
        sb.AppendLine("            TotalItems = result?.TotalCount ?? 0");
        sb.AppendLine("        };");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    private async Task OnSearchChangedAsync(string value)");
        sb.AppendLine("    {");
        sb.AppendLine("        _search = value;");
        sb.AppendLine("        await _table.ReloadServerData();");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    private async Task OpenDialogAsync({m.Entity}Dto? row)");
        sb.AppendLine("    {");
        sb.AppendLine($"        var model = row is null ? new {m.Entity}Request() : FromRow(row);");
        sb.AppendLine($"        var parameters = new DialogParameters<{m.Entity}EditDialog> {{ {{ x => x.Model, model }} }};");
        sb.AppendLine($"        var title = row is null ? \"Add {title}\" : \"Edit {title}\";");
        sb.AppendLine($"        var dialog = await DialogService.ShowAsync<{m.Entity}EditDialog>(title, parameters);");
        sb.AppendLine("        var result = await dialog.Result;");
        sb.AppendLine("        if (result is { Canceled: false })");
        sb.AppendLine("            await _table.ReloadServerData();");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    private static {m.Entity}Request FromRow({m.Entity}Dto row) => new()");
        sb.AppendLine("    {");
        var mappings = new List<string>();
        if (keyCol is not null)
            mappings.Add($"        Id = row.{Ident(keyCol.Name)}{(keyCol.IsNullable ? " ?? 0" : "")}");
        foreach (var p in ValueParams(m.Schema))
        {
            var col = MapRequestPropToColumn(m, p);
            var prop = ReqProp(m.Schema, p);
            if (col is null)
            {
                mappings.Add($"        // TODO: no grid column matched request property '{prop}' — map by hand");
                continue;
            }
            var pt = CsType(p);
            var colT = ColCsType(col);
            var expr = $"row.{Ident(col.Name)}";
            if (pt == "string" && colT != "string?") expr += "?.ToString() ?? string.Empty";
            else if (pt == "string") expr += " ?? string.Empty";
            else if (!pt.EndsWith('?') && colT.EndsWith('?')) expr += " ?? default";
            else if (pt == "DateTime?" && colT == "DateTime") { /* widening fine */ }
            mappings.Add($"        {prop} = {expr}");
        }
        sb.AppendLine(string.Join(",\n", mappings));
        sb.AppendLine("    };");
        if (m.Verbs.Contains("Delete") && keyCol is not null)
        {
            sb.AppendLine();
            sb.AppendLine($"    private async Task DeleteAsync({m.Entity}Dto row)");
            sb.AppendLine("    {");
            var label = nameCol is not null ? $"row.{Ident(nameCol.Name)}" : $"row.{Ident(keyCol.Name)}.ToString()";
            sb.AppendLine($"        var confirmed = await DialogService.ShowMessageBox(");
            sb.AppendLine($"            \"Delete {title.ToLowerInvariant()}\",");
            sb.AppendLine($"            $\"Delete '{{{label}}}'? This cannot be undone.\",");
            sb.AppendLine("            yesText: \"Delete\", cancelText: \"Cancel\");");
            sb.AppendLine("        if (confirmed != true)");
            sb.AppendLine("            return;");
            sb.AppendLine($"        var result = await Api.DeleteAsync(row.{Ident(keyCol.Name)}{(keyCol.IsNullable ? " ?? 0" : "")});");
            sb.AppendLine("        if (result?.Success == true)");
            sb.AppendLine("        {");
            sb.AppendLine($"            Snackbar.Add(\"{title} deleted.\", Severity.Success);");
            sb.AppendLine("            await _table.ReloadServerData();");
            sb.AppendLine("        }");
            sb.AppendLine("        else");
            sb.AppendLine("        {");
            sb.AppendLine("            Snackbar.Add(result?.Message ?? \"Delete failed.\", Severity.Error);");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitDialog(EntityModel m)
    {
        var title = Title(m.Entity);
        var sb = new StringBuilder();
        sb.AppendLine("@* <auto-generated> KapoorPis.CodeGen — promote out of Generated/ before hand-editing. </auto-generated> *@");
        sb.AppendLine($"@inject I{m.Entity}Api Api");
        sb.AppendLine("@inject ISnackbar Snackbar");
        sb.AppendLine();
        sb.AppendLine("<MudDialog>");
        sb.AppendLine("    <DialogContent>");
        sb.AppendLine("        <MudForm @ref=\"_form\">");
        foreach (var p in ValueParams(m.Schema))
        {
            var prop = ReqProp(m.Schema, p);
            var label = Title(prop);
            switch (CsType(p))
            {
                case "string":
                    var max = p.MaxLength > 0 ? $" MaxLength=\"{p.MaxLength}\"" : "";
                    sb.AppendLine($"            <MudTextField @bind-Value=\"Model.{prop}\" Label=\"{label}\"{max} Class=\"mb-3\" />");
                    break;
                case "bool":
                    sb.AppendLine($"            <MudSwitch @bind-Value=\"Model.{prop}\" Label=\"{label}\" Color=\"Color.Primary\" Class=\"mb-3\" />");
                    break;
                case "DateTime?":
                    sb.AppendLine($"            <MudDatePicker @bind-Date=\"Model.{prop}\" Label=\"{label}\" Class=\"mb-3\" />");
                    break;
                case "int" or "long" or "short" or "byte" or "decimal" or "double" or "float":
                    sb.AppendLine($"            <MudNumericField @bind-Value=\"Model.{prop}\" Label=\"{label}\" Class=\"mb-3\" />");
                    break;
                default:
                    sb.AppendLine($"            @* unsupported input type for {prop} ({CsType(p)}) — wire by hand *@");
                    break;
            }
        }
        sb.AppendLine("        </MudForm>");
        sb.AppendLine("    </DialogContent>");
        sb.AppendLine("    <DialogActions>");
        sb.AppendLine("        <MudButton OnClick=\"Cancel\">Cancel</MudButton>");
        sb.AppendLine("        <MudButton Color=\"Color.Primary\" Variant=\"Variant.Filled\" OnClick=\"SaveAsync\" Disabled=\"_busy\">");
        sb.AppendLine("            Save");
        sb.AppendLine("        </MudButton>");
        sb.AppendLine("    </DialogActions>");
        sb.AppendLine("</MudDialog>");
        sb.AppendLine();
        sb.AppendLine("@code {");
        sb.AppendLine("    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;");
        sb.AppendLine($"    [Parameter] public {m.Entity}Request Model {{ get; set; }} = new();");
        sb.AppendLine();
        sb.AppendLine("    private MudForm _form = default!;");
        sb.AppendLine("    private bool _busy;");
        sb.AppendLine();
        sb.AppendLine("    private void Cancel() => MudDialog.Cancel();");
        sb.AppendLine();
        sb.AppendLine("    private async Task SaveAsync()");
        sb.AppendLine("    {");
        sb.AppendLine("        await _form.Validate();");
        sb.AppendLine("        if (!_form.IsValid)");
        sb.AppendLine("            return;");
        sb.AppendLine();
        sb.AppendLine("        _busy = true;");
        sb.AppendLine("        try");
        sb.AppendLine("        {");
        if (m.Verbs.Contains("Update"))
            sb.AppendLine("            var result = Model.Id == 0 ? await Api.CreateAsync(Model) : await Api.UpdateAsync(Model);");
        else
            sb.AppendLine("            var result = await Api.CreateAsync(Model);");
        sb.AppendLine("            if (result?.Success == true)");
        sb.AppendLine("            {");
        sb.AppendLine($"                Snackbar.Add(result.Message ?? \"{title} saved.\", Severity.Success);");
        sb.AppendLine("                MudDialog.Close(DialogResult.Ok(true));");
        sb.AppendLine("            }");
        sb.AppendLine("            else");
        sb.AppendLine("            {");
        sb.AppendLine("                Snackbar.Add(result?.Message ?? \"Save failed.\", Severity.Error);");
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        sb.AppendLine("        finally");
        sb.AppendLine("        {");
        sb.AppendLine("            _busy = false;");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitDataRegistrations(List<EntityModel> ms)
    {
        var sb = new StringBuilder(Header);
        sb.AppendLine("using KapoorPis.Data.Repositories;");
        sb.AppendLine("using Microsoft.Extensions.DependencyInjection;");
        sb.AppendLine();
        sb.AppendLine("namespace KapoorPis.Data;");
        sb.AppendLine();
        sb.AppendLine("public static class GeneratedMasterRegistrations");
        sb.AppendLine("{");
        sb.AppendLine("    public static IServiceCollection AddGeneratedMasterRepositories(this IServiceCollection services)");
        sb.AppendLine("    {");
        foreach (var m in ms)
            sb.AppendLine($"        services.AddScoped<I{m.Entity}Repository, {m.Entity}Repository>();");
        sb.AppendLine("        return services;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitAppRegistrations(List<EntityModel> ms)
    {
        var sb = new StringBuilder(Header);
        sb.AppendLine("using KapoorPis.Application.Masters;");
        sb.AppendLine("using Microsoft.Extensions.DependencyInjection;");
        sb.AppendLine();
        sb.AppendLine("namespace KapoorPis.Application;");
        sb.AppendLine();
        sb.AppendLine("public static class GeneratedMasterRegistrations");
        sb.AppendLine("{");
        sb.AppendLine("    public static IServiceCollection AddGeneratedMasterServices(this IServiceCollection services)");
        sb.AppendLine("    {");
        foreach (var m in ms)
            sb.AppendLine($"        services.AddScoped<I{m.Entity}Service, {m.Entity}Service>();");
        sb.AppendLine("        return services;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitClientRegistrations(List<EntityModel> ms)
    {
        var sb = new StringBuilder(Header);
        sb.AppendLine("using KapoorPis.Client.Masters;");
        sb.AppendLine("using Microsoft.Extensions.DependencyInjection;");
        sb.AppendLine();
        sb.AppendLine("namespace KapoorPis.Client;");
        sb.AppendLine();
        sb.AppendLine("public static class GeneratedMasterRegistrations");
        sb.AppendLine("{");
        sb.AppendLine("    public static IServiceCollection AddGeneratedMasterApiClients(this IServiceCollection services, Uri baseUri)");
        sb.AppendLine("    {");
        foreach (var m in ms)
            sb.AppendLine($"        services.AddHttpClient<I{m.Entity}Api, {m.Entity}ApiClient>(c => c.BaseAddress = baseUri);");
        sb.AppendLine("        return services;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string EmitNav(List<EntityModel> ms)
    {
        var sb = new StringBuilder(Header);
        sb.AppendLine("namespace KapoorPis.Blazor.Generated;");
        sb.AppendLine();
        sb.AppendLine("/// <summary>Nav entries for every generated master page (consumed by NavMenu).</summary>");
        sb.AppendLine("public static class GeneratedMasterNav");
        sb.AppendLine("{");
        sb.AppendLine("    public static readonly IReadOnlyList<(string Title, string Href)> Items =");
        sb.AppendLine("    [");
        foreach (var m in ms)
            sb.AppendLine($"        (\"{Title(m.Entity)}\", \"/masters/{Kebab(m.Entity)}\"),");
        sb.AppendLine("    ];");
        sb.AppendLine("}");
        return sb.ToString();
    }
}

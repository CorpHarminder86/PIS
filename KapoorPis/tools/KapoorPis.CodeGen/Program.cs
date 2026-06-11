// KapoorPis.CodeGen — migration code generator.
//
// Commands:
//   catalog                Parse HRServiceBLL.cs → db/method-catalog.json
//   harvest                Read-only SP schema harvest → db/schema-harvest/*.json
//   emit                   Emit generated masters from catalog + harvest
//   all                    catalog + harvest + emit
//
// Options:
//   --bll <path>           Path to HRServiceBLL.cs   (default: ../../HRService/HRServiceBLL.cs relative to repo root)
//   --repo <path>          KapoorPis repo root        (default: walked up from cwd)
//   --conn <cs>            SQL connection string      (default: env KP_CONN)
//   --skip <names>         Comma-separated entity names to skip (default: Country — hand-written slice)
//   --only <prefix>        Only harvest SPs starting with prefix (e.g. ED_Master_)

using System.Text.Json;
using KapoorPis.CodeGen;

var opts = ParseArgs(args);
var cmd = args.FirstOrDefault(a => !a.StartsWith('-')) ?? "all";

var repoRoot = opts.GetValueOrDefault("repo") ?? FindRepoRoot();
var bllPath = opts.GetValueOrDefault("bll")
              ?? Path.GetFullPath(Path.Combine(repoRoot, "..", "HRService", "HRServiceBLL.cs"));
var dbDir = Path.Combine(repoRoot, "db");
var harvestDir = Path.Combine(dbDir, "schema-harvest");
var catalogPath = Path.Combine(dbDir, "method-catalog.json");
Directory.CreateDirectory(harvestDir);

var json = new JsonSerializerOptions { WriteIndented = true };

if (cmd is "catalog" or "all")
{
    Console.WriteLine($"[catalog] parsing {bllPath} ...");
    var catalog = RoslynCatalog.Parse(bllPath);
    File.WriteAllText(catalogPath, JsonSerializer.Serialize(catalog, json));
    Console.WriteLine($"[catalog] {catalog.Count} methods → {catalogPath}");
    var withSp = catalog.Count(c => c.SpName is not null);
    Console.WriteLine($"[catalog] {withSp} methods bind an SP literal; {catalog.Select(c => c.SpName).Where(s => s is not null).Distinct().Count()} distinct SPs");
}

if (cmd is "harvest" or "all")
{
    var conn = opts.GetValueOrDefault("conn") ?? Environment.GetEnvironmentVariable("KP_CONN")
        ?? throw new InvalidOperationException("No connection string: pass --conn or set KP_CONN.");
    var catalog = JsonSerializer.Deserialize<List<CatalogMethod>>(File.ReadAllText(catalogPath))!;
    var prefix = opts.GetValueOrDefault("only") ?? "";

    // SP → read QryTypes observed in the legacy BLL (Fill calls only)
    var spReads = catalog
        .Where(c => c.SpName is not null && c.SpName.StartsWith(prefix, StringComparison.Ordinal))
        .GroupBy(c => c.SpName!)
        .ToDictionary(
            g => g.Key,
            g => g.Where(c => c.CallKind == "Fill" && c.QryType is not null)
                  .Select(c => c.QryType!).Distinct().ToList());

    Console.WriteLine($"[harvest] {spReads.Count} SPs to harvest from {prefix}* ...");
    var harvester = new SchemaHarvester(conn);
    int done = 0, missing = 0;
    foreach (var (sp, reads) in spReads.OrderBy(kv => kv.Key, StringComparer.Ordinal))
    {
        var schema = await harvester.HarvestAsync(sp, reads);
        if (schema is null) { missing++; continue; }
        File.WriteAllText(Path.Combine(harvestDir, sp + ".json"), JsonSerializer.Serialize(schema, json));
        done++;
        if (done % 25 == 0) Console.WriteLine($"[harvest] {done}/{spReads.Count} ...");
    }
    Console.WriteLine($"[harvest] wrote {done} schemas, {missing} SPs not found in DB → {harvestDir}");
}

if (cmd is "emit" or "all")
{
    var catalog = JsonSerializer.Deserialize<List<CatalogMethod>>(File.ReadAllText(catalogPath))!;
    var harvest = Directory.EnumerateFiles(harvestDir, "*.json")
        .Select(f => JsonSerializer.Deserialize<SpSchema>(File.ReadAllText(f))!)
        .ToDictionary(s => s.SpName);

    var skip = (opts.GetValueOrDefault("skip") ?? "Country")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    var masters = MasterEmitter.SelectMasters(catalog, harvest, skip);
    Console.WriteLine($"[emit] {masters.Count} master entities selected:");
    foreach (var m in masters)
        Console.WriteLine($"[emit]   {m.Entity,-30} {m.SpName,-45} verbs: {string.Join(",", m.Verbs.OrderBy(v => v))}");

    new MasterEmitter(repoRoot).EmitAll(masters);
    Console.WriteLine($"[emit] done → src/*/Generated/");
}

return;

static Dictionary<string, string> ParseArgs(string[] args)
{
    var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < args.Length - 1; i++)
        if (args[i].StartsWith("--", StringComparison.Ordinal))
            d[args[i][2..]] = args[i + 1];
    return d;
}

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (dir is not null)
    {
        if (File.Exists(Path.Combine(dir.FullName, "KapoorPis.slnx"))) return dir.FullName;
        dir = dir.Parent;
    }
    throw new InvalidOperationException("Run from inside the KapoorPis repo (KapoorPis.slnx not found).");
}

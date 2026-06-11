using KapoorPis.Application.Abstractions;

namespace KapoorPis.Api.Infrastructure;

/// <summary>
/// IFileStore on local disk under FileStore:Root (defaults to ./filestore).
/// Legacy "~/Folder/name" keys are normalized; traversal outside the root is
/// rejected. Swap for a blob implementation without touching callers.
/// </summary>
public sealed class LocalDiskFileStore(IConfiguration configuration) : IFileStore
{
    private readonly string _root = Path.GetFullPath(
        configuration.GetValue<string>("FileStore:Root")
        ?? Path.Combine(AppContext.BaseDirectory, "filestore"));

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default)
    {
        var path = Resolve(key);
        return Task.FromResult<Stream?>(File.Exists(path) ? File.OpenRead(path) : null);
    }

    public async Task SaveAsync(string key, Stream content, CancellationToken ct = default)
    {
        var path = Resolve(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await content.CopyToAsync(file, ct);
    }

    public Task<bool> DeleteAsync(string key, CancellationToken ct = default)
    {
        var path = Resolve(key);
        if (!File.Exists(path)) return Task.FromResult(false);
        File.Delete(path);
        return Task.FromResult(true);
    }

    public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
        Task.FromResult(File.Exists(Resolve(key)));

    private string Resolve(string key)
    {
        var normalized = key.Replace("~/", "").Replace('\\', '/').TrimStart('/');
        var path = Path.GetFullPath(Path.Combine(_root, normalized));
        if (!path.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("File key resolves outside the file store root.");
        return path;
    }
}

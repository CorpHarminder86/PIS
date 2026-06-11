namespace KapoorPis.Application.Abstractions;

/// <summary>
/// File storage seam (plan cross-cutting): local disk now, blob-ready later.
/// Replaces the seven legacy web-root folders (EmployeePhoto, EmployeeDocument,
/// EmployeeSeprationDocument, CompanyDocument, CompanyLogo, CompanyPolicy,
/// ContractorDocument). Keys are relative paths exactly as the legacy DB stores
/// them (e.g. "~/EmployeePhoto/18552_Manoj.jpg" → "EmployeePhoto/18552_Manoj.jpg");
/// content is streamed through authorized API endpoints, never as static files.
/// </summary>
public interface IFileStore
{
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default);
    Task SaveAsync(string key, Stream content, CancellationToken ct = default);
    Task<bool> DeleteAsync(string key, CancellationToken ct = default);
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);
}

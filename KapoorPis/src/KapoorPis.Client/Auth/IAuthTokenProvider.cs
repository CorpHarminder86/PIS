namespace KapoorPis.Client.Auth;

/// <summary>
/// Supplies the current JWT to outgoing API calls. Implemented by the host
/// (the Blazor app reads it from protected browser storage).
/// </summary>
public interface IAuthTokenProvider
{
    Task<string?> GetTokenAsync();
}

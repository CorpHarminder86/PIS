namespace KapoorPis.Domain.Common;

/// <summary>
/// Uniform envelope returned by API endpoints so the client can handle
/// success/failure consistently. Mirrors the bool/int "status" the legacy
/// web methods returned, but in a typed, JSON-friendly shape.
/// </summary>
public sealed class ApiResult<T>
{
    public bool Success { get; init; }
    public T? Data { get; init; }
    public string? Message { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];

    public static ApiResult<T> Ok(T data, string? message = null) =>
        new() { Success = true, Data = data, Message = message };

    public static ApiResult<T> Fail(string message, IReadOnlyList<string>? errors = null) =>
        new() { Success = false, Message = message, Errors = errors ?? [] };
}

/// <summary>Non-generic helper for command results (insert/update/delete).</summary>
public sealed class ApiResult
{
    public bool Success { get; init; }
    public string? Message { get; init; }
    public int AffectedRows { get; init; }

    public static ApiResult Ok(int affectedRows = 0, string? message = null) =>
        new() { Success = true, AffectedRows = affectedRows, Message = message };

    public static ApiResult Fail(string message) =>
        new() { Success = false, Message = message };
}

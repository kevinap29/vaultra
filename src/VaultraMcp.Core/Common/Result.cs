namespace VaultraMcp.Core.Common;

public sealed record AppError(
    string Code,
    string Message,
    int StatusCode = 400,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null);

public readonly struct Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public AppError? Error { get; }

    private Result(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(
        string code,
        string message,
        int statusCode = 400,
        IReadOnlyDictionary<string, string[]>? validationErrors = null) =>
        new(false, default, new AppError(code, message, statusCode, validationErrors));

    public static Result<T> Failure(AppError error) => new(false, default, error);
}

public readonly record struct Unit
{
    public static readonly Unit Value = new();
}

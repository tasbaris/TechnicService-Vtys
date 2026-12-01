namespace TechnicalService.Services.Common;

public sealed record ServiceResult(
    bool Succeeded,
    string? ErrorMessage = null,
    string? FieldName = null,
    bool IsNotFound = false)
{
    public static ServiceResult Success() => new(true);

    public static ServiceResult Fail(string errorMessage, string? fieldName = null) =>
        new(false, errorMessage, fieldName, false);

    public static ServiceResult NotFound(string errorMessage = "Kayıt bulunamadı.") =>
        new(false, errorMessage, null, true);
}

public sealed record ServiceResult<T>(
    bool Succeeded,
    T? Value = default,
    string? ErrorMessage = null,
    string? FieldName = null,
    bool IsNotFound = false)
{
    public static ServiceResult<T> Success(T value) => new(true, value);

    public static ServiceResult<T> Fail(string errorMessage, string? fieldName = null) =>
        new(false, default, errorMessage, fieldName, false);

    public static ServiceResult<T> NotFound(string errorMessage = "Kayıt bulunamadı.") =>
        new(false, default, errorMessage, null, true);
}

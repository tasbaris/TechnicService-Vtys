namespace TechnicalService.Services.Common;

public sealed record ServiceResult(bool Succeeded, string? ErrorMessage = null, string? FieldName = null)
{
    public static ServiceResult Success() => new(true);

    public static ServiceResult Fail(string errorMessage, string? fieldName = null) =>
        new(false, errorMessage, fieldName);
}

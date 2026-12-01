namespace TechnicalService.ViewModels.Customers;

public sealed class CustomerListItemViewModel
{
    public int Id { get; init; }

    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public string FullName { get; init; } = string.Empty;

    public string Phone { get; init; } = string.Empty;

    public string? Email { get; init; }

    public bool IsActive { get; init; }

    public int DeviceCount { get; init; }

    public DateTime CreatedAt { get; init; }
}

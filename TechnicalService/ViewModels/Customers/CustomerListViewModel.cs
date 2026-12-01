namespace TechnicalService.ViewModels.Customers;

public sealed class CustomerListViewModel
{
    public IReadOnlyList<CustomerListItemViewModel> Items { get; init; } = [];

    public string? SearchTerm { get; init; }

    public bool? IsActiveFilter { get; init; }

    public int CurrentPage { get; init; } = 1;

    public int PageSize { get; init; } = 10;

    public int TotalCount { get; init; }

    public int TotalPages { get; init; }

    public int TotalActiveCount { get; init; }

    public int TotalPassiveCount { get; init; }

    public bool HasPreviousPage => CurrentPage > 1;

    public bool HasNextPage => CurrentPage < TotalPages;
}

namespace TechnicalService.ViewModels.Devices;

public sealed class DeviceListViewModel
{
    public IReadOnlyList<DeviceListItemViewModel> Items { get; init; } = [];

    public int? CustomerIdFilter { get; init; }

    public string? CustomerFilterName { get; init; }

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

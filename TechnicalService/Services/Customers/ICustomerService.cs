using TechnicalService.Services.Common;
using TechnicalService.ViewModels.Customers;

namespace TechnicalService.Services.Customers;

public interface ICustomerService
{
    Task<CustomerListViewModel> GetCustomersAsync(
        string? searchTerm,
        bool? isActive,
        int page = 1,
        int pageSize = 10,
        CancellationToken ct = default);

    Task<CustomerDetailViewModel?> GetCustomerDetailAsync(int id, CancellationToken ct = default);

    Task<EditCustomerViewModel?> GetCustomerForEditAsync(int id, CancellationToken ct = default);

    Task<ServiceResult<int>> CreateCustomerAsync(CreateCustomerViewModel model, CancellationToken ct = default);

    Task<ServiceResult> UpdateCustomerAsync(int id, EditCustomerViewModel model, CancellationToken ct = default);

    Task<ServiceResult> SetCustomerActiveStatusAsync(int id, bool isActive, CancellationToken ct = default);
}

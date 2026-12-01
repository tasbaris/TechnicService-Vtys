using TechnicalService.Services.Common;
using TechnicalService.ViewModels.Devices;

namespace TechnicalService.Services.Devices;

public interface IDeviceService
{
    Task<DeviceListViewModel> GetDevicesAsync(
        int? customerId,
        string? searchTerm,
        bool? isActive,
        int page = 1,
        int pageSize = 10,
        CancellationToken ct = default);

    Task<DeviceDetailViewModel?> GetDeviceDetailAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<CustomerOptionViewModel>> GetActiveCustomerOptionsAsync(
        int? includeCustomerId = null,
        CancellationToken ct = default);

    Task<ServiceResult<CreateDeviceViewModel>> GetCreateModelAsync(
        int? customerId = null,
        CancellationToken ct = default);

    Task<EditDeviceViewModel?> GetDeviceForEditAsync(int id, CancellationToken ct = default);

    Task<ServiceResult<int>> CreateDeviceAsync(CreateDeviceViewModel model, CancellationToken ct = default);

    Task<ServiceResult> UpdateDeviceAsync(int id, EditDeviceViewModel model, CancellationToken ct = default);

    Task<ServiceResult> SetDeviceActiveStatusAsync(int id, bool isActive, CancellationToken ct = default);
}

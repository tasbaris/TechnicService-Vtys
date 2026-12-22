using Microsoft.EntityFrameworkCore;
using Npgsql;
using TechnicalService.Constants;
using TechnicalService.Data;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Services.Common;
using TechnicalService.ViewModels.Devices;

namespace TechnicalService.Services.Devices;

public sealed class DeviceService : IDeviceService
{
    private readonly ApplicationDbContext _context;

    public DeviceService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<DeviceListViewModel> GetDevicesAsync(
        int? customerId,
        string? searchTerm,
        bool? isActive,
        int page = 1,
        int pageSize = 10,
        CancellationToken ct = default)
    {
        var normalizedPageSize = pageSize < 1 ? 10 : Math.Min(pageSize, 50);
        var normalizedPage = page < 1 ? 1 : page;
        var trimmedSearch = string.IsNullOrWhiteSpace(searchTerm) ? null : searchTerm.Trim();

        IQueryable<Device> searchQuery = _context.Devices.AsNoTracking();

        string? customerFilterName = null;
        if (customerId.HasValue)
        {
            customerFilterName = await _context.Customers
                .AsNoTracking()
                .Where(c => c.Id == customerId.Value)
                .Select(c => (c.FirstName + " " + c.LastName).Trim())
                .FirstOrDefaultAsync(ct);

            searchQuery = searchQuery.Where(d => d.CustomerId == customerId.Value);
        }

        if (trimmedSearch is not null)
        {
            var pattern = $"%{EscapeLikePattern(trimmedSearch)}%";

            searchQuery = searchQuery.Where(d =>
                EF.Functions.ILike(d.DeviceType, pattern, "\\")
                || EF.Functions.ILike(d.Brand, pattern, "\\")
                || EF.Functions.ILike(d.Model, pattern, "\\")
                || (d.SerialNumber != null && EF.Functions.ILike(d.SerialNumber, pattern, "\\"))
                || EF.Functions.ILike(d.Customer.FirstName + " " + d.Customer.LastName, pattern, "\\")
                || EF.Functions.ILike(d.Customer.Phone, pattern, "\\"));
        }

        var totalActiveCount = await searchQuery.CountAsync(d => d.IsActive, ct);
        var totalPassiveCount = await searchQuery.CountAsync(d => !d.IsActive, ct);

        var filteredQuery = isActive.HasValue
            ? searchQuery.Where(d => d.IsActive == isActive.Value)
            : searchQuery;

        var totalCount = isActive switch
        {
            true => totalActiveCount,
            false => totalPassiveCount,
            null => totalActiveCount + totalPassiveCount
        };
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);
        var currentPage = totalPages == 0
            ? 1
            : Math.Min(normalizedPage, totalPages);

        var items = await filteredQuery
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id)
            .Skip((currentPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(d => new DeviceListItemViewModel
            {
                Id = d.Id,
                CustomerId = d.CustomerId,
                CustomerFullName = (d.Customer.FirstName + " " + d.Customer.LastName).Trim(),
                CustomerPhone = d.Customer.Phone,
                CustomerIsActive = d.Customer.IsActive,
                DeviceType = d.DeviceType,
                Brand = d.Brand,
                Model = d.Model,
                SerialNumber = d.SerialNumber,
                IsActive = d.IsActive,
                ServiceOrderCount = d.ServiceOrders.Count(),
                CreatedAt = d.CreatedAt
            })
            .ToListAsync(ct);

        return new DeviceListViewModel
        {
            Items = items,
            CustomerIdFilter = customerId,
            CustomerFilterName = customerFilterName,
            SearchTerm = trimmedSearch,
            IsActiveFilter = isActive,
            CurrentPage = currentPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount,
            TotalPages = totalPages,
            TotalActiveCount = totalActiveCount,
            TotalPassiveCount = totalPassiveCount
        };
    }

    public async Task<DeviceDetailViewModel?> GetDeviceDetailAsync(int id, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return null;
        }

        var device = await _context.Devices
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new
            {
                d.Id,
                d.CustomerId,
                CustomerFullName = (d.Customer.FirstName + " " + d.Customer.LastName).Trim(),
                CustomerPhone = d.Customer.Phone,
                CustomerIsActive = d.Customer.IsActive,
                d.DeviceType,
                d.Brand,
                d.Model,
                d.SerialNumber,
                d.IsActive,
                d.CreatedAt,
                TotalServiceOrderCount = d.ServiceOrders.Count(),
                OpenServiceOrderCount = d.ServiceOrders.Count(so =>
                    so.Status != ServiceStatus.Completed
                    && so.Status != ServiceStatus.Delivered
                    && so.Status != ServiceStatus.Cancelled),
                ServiceOrders = d.ServiceOrders
                    .OrderByDescending(so => so.OpenedAt)
                    .ThenByDescending(so => so.Id)
                    .Select(so => new
                    {
                        so.Id,
                        so.ServiceNumber,
                        so.Status,
                        so.Complaint,
                        so.Diagnosis,
                        TechnicianFullName = so.Technician != null
                            ? (so.Technician.FirstName + " " + so.Technician.LastName).Trim()
                            : null,
                        so.OpenedAt,
                        so.CompletedAt,
                        so.DeliveredAt,
                        so.CancelledAt
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (device is null)
        {
            return null;
        }

        return new DeviceDetailViewModel
        {
            Id = device.Id,
            CustomerId = device.CustomerId,
            CustomerFullName = device.CustomerFullName,
            CustomerPhone = device.CustomerPhone,
            CustomerIsActive = device.CustomerIsActive,
            DeviceType = device.DeviceType,
            Brand = device.Brand,
            Model = device.Model,
            SerialNumber = device.SerialNumber,
            IsActive = device.IsActive,
            CreatedAt = device.CreatedAt,
            TotalServiceOrderCount = device.TotalServiceOrderCount,
            OpenServiceOrderCount = device.OpenServiceOrderCount,
            ServiceOrders = device.ServiceOrders
                .Select(so => new DeviceServiceHistoryItemViewModel
                {
                    Id = so.Id,
                    ServiceNumber = so.ServiceNumber,
                    Status = so.Status,
                    StatusDisplayName = ServiceStatusNames.GetDisplayName(so.Status),
                    Complaint = so.Complaint,
                    Diagnosis = so.Diagnosis,
                    TechnicianFullName = so.TechnicianFullName,
                    OpenedAt = so.OpenedAt,
                    CompletedAt = so.CompletedAt,
                    DeliveredAt = so.DeliveredAt,
                    CancelledAt = so.CancelledAt
                })
                .ToList()
        };
    }

    public async Task<IReadOnlyList<CustomerOptionViewModel>> GetActiveCustomerOptionsAsync(
        int? includeCustomerId = null,
        CancellationToken ct = default)
    {
        return await _context.Customers
            .AsNoTracking()
            .Where(c => c.IsActive || (includeCustomerId.HasValue && c.Id == includeCustomerId.Value))
            .OrderBy(c => c.FirstName)
            .ThenBy(c => c.LastName)
            .ThenBy(c => c.Id)
            .Select(c => new CustomerOptionViewModel
            {
                Id = c.Id,
                FullName = (c.FirstName + " " + c.LastName).Trim(),
                Phone = c.Phone
            })
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<CreateDeviceViewModel>> GetCreateModelAsync(
        int? customerId = null,
        CancellationToken ct = default)
    {
        var model = new CreateDeviceViewModel();

        if (customerId.HasValue)
        {
            var customer = await _context.Customers
                .AsNoTracking()
                .Where(c => c.Id == customerId.Value)
                .Select(c => new
                {
                    c.Id,
                    c.IsActive,
                    FullName = (c.FirstName + " " + c.LastName).Trim()
                })
                .FirstOrDefaultAsync(ct);

            if (customer is null)
            {
                return ServiceResult<CreateDeviceViewModel>.NotFound("Müşteri bulunamadı.");
            }

            if (!customer.IsActive)
            {
                return ServiceResult<CreateDeviceViewModel>.Fail(
                    "Pasif durumdaki müşteriye yeni cihaz eklenemez.",
                    nameof(CreateDeviceViewModel.CustomerId));
            }

            model.CustomerId = customer.Id;
            model.SelectedCustomerName = customer.FullName;
        }

        model.AvailableCustomers = await GetActiveCustomerOptionsAsync(ct: ct);
        return ServiceResult<CreateDeviceViewModel>.Success(model);
    }

    public async Task<EditDeviceViewModel?> GetDeviceForEditAsync(int id, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return null;
        }

        var editModel = await _context.Devices
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new EditDeviceViewModel
            {
                Id = d.Id,
                CustomerId = d.CustomerId,
                DeviceType = d.DeviceType,
                Brand = d.Brand,
                Model = d.Model,
                SerialNumber = d.SerialNumber,
                IsActive = d.IsActive,
                HasServiceHistory = d.ServiceOrders.Any()
            })
            .FirstOrDefaultAsync(ct);

        if (editModel is null)
        {
            return null;
        }

        editModel.AvailableCustomers = await GetActiveCustomerOptionsAsync(editModel.CustomerId, ct);
        return editModel;
    }

    public async Task<ServiceResult<int>> CreateDeviceAsync(CreateDeviceViewModel model, CancellationToken ct = default)
    {
        var validation = ValidateAndNormalize(model.DeviceType, model.Brand, model.Model, model.SerialNumber);
        if (!validation.Succeeded)
        {
            return ServiceResult<int>.Fail(validation.ErrorMessage!, validation.FieldName);
        }

        var normalized = validation.Value!;

        if (model.CustomerId <= 0)
        {
            return ServiceResult<int>.Fail(
                "Seçilen müşteri bulunamadı.",
                nameof(CreateDeviceViewModel.CustomerId));
        }

        var customer = await _context.Customers
            .AsNoTracking()
            .Where(c => c.Id == model.CustomerId)
            .Select(c => new { c.Id, c.IsActive })
            .FirstOrDefaultAsync(ct);

        if (customer is null)
        {
            return ServiceResult<int>.Fail(
                "Seçilen müşteri bulunamadı.",
                nameof(CreateDeviceViewModel.CustomerId));
        }

        if (!customer.IsActive)
        {
            return ServiceResult<int>.Fail(
                "Pasif durumdaki müşteriye yeni cihaz eklenemez.",
                nameof(CreateDeviceViewModel.CustomerId));
        }

        if (normalized.SerialNumber is not null)
        {
            var normalizedSerialLower = normalized.SerialNumber.ToLowerInvariant();
            var serialExists = await _context.Devices
                .AsNoTracking()
                .AnyAsync(d => d.SerialNumber != null && d.SerialNumber.ToLower() == normalizedSerialLower, ct);

            if (serialExists)
            {
                return ServiceResult<int>.Fail(
                    "Bu seri numarasıyla kayıtlı bir cihaz zaten mevcut.",
                    nameof(CreateDeviceViewModel.SerialNumber));
            }
        }

        var device = new Device
        {
            CustomerId = customer.Id,
            DeviceType = normalized.DeviceType,
            Brand = normalized.Brand,
            Model = normalized.Model,
            SerialNumber = normalized.SerialNumber,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.Devices.Add(device);

        try
        {
            await _context.SaveChangesAsync(ct);
            return ServiceResult<int>.Success(device.Id);
        }
        catch (DbUpdateException ex) when (TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out _))
        {
            var (errorMessage, fieldName) = TranslateDbUpdateException(ex);
            return ServiceResult<int>.Fail(errorMessage, fieldName);
        }
    }

    public async Task<ServiceResult> UpdateDeviceAsync(int id, EditDeviceViewModel model, CancellationToken ct = default)
    {
        if (id <= 0 || id != model.Id)
        {
            return ServiceResult.Fail("Geçersiz cihaz kimliği.");
        }

        var device = await _context.Devices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device is null)
        {
            return ServiceResult.NotFound("Cihaz bulunamadı.");
        }

        var validation = ValidateAndNormalize(model.DeviceType, model.Brand, model.Model, model.SerialNumber);
        if (!validation.Succeeded)
        {
            return ServiceResult.Fail(validation.ErrorMessage!, validation.FieldName);
        }

        var normalized = validation.Value!;

        if (model.CustomerId != device.CustomerId)
        {
            var hasServiceHistory = await _context.ServiceOrders
                .AsNoTracking()
                .AnyAsync(s => s.DeviceId == id, ct);

            if (hasServiceHistory)
            {
                return ServiceResult.Fail(
                    "Servis geçmişi bulunan bir cihaz başka bir müşteriye aktarılamaz.",
                    nameof(EditDeviceViewModel.CustomerId));
            }

            if (model.CustomerId <= 0)
            {
                return ServiceResult.Fail(
                    "Seçilen müşteri bulunamadı.",
                    nameof(EditDeviceViewModel.CustomerId));
            }

            var targetCustomer = await _context.Customers
                .AsNoTracking()
                .Where(c => c.Id == model.CustomerId)
                .Select(c => new { c.Id, c.IsActive })
                .FirstOrDefaultAsync(ct);

            if (targetCustomer is null)
            {
                return ServiceResult.Fail(
                    "Seçilen müşteri bulunamadı.",
                    nameof(EditDeviceViewModel.CustomerId));
            }

            if (!targetCustomer.IsActive)
            {
                return ServiceResult.Fail(
                    "Pasif durumdaki müşteriye cihaz bağlanamaz.",
                    nameof(EditDeviceViewModel.CustomerId));
            }
        }

        if (normalized.SerialNumber is not null)
        {
            var normalizedSerialLower = normalized.SerialNumber.ToLowerInvariant();
            var serialExists = await _context.Devices
                .AsNoTracking()
                .AnyAsync(d => d.Id != id && d.SerialNumber != null && d.SerialNumber.ToLower() == normalizedSerialLower, ct);

            if (serialExists)
            {
                return ServiceResult.Fail(
                    "Bu seri numarasıyla kayıtlı bir cihaz zaten mevcut.",
                    nameof(EditDeviceViewModel.SerialNumber));
            }
        }

        device.CustomerId = model.CustomerId;
        device.DeviceType = normalized.DeviceType;
        device.Brand = normalized.Brand;
        device.Model = normalized.Model;
        device.SerialNumber = normalized.SerialNumber;

        try
        {
            await _context.SaveChangesAsync(ct);
            return ServiceResult.Success();
        }
        catch (DbUpdateException ex) when (TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out _))
        {
            var (errorMessage, fieldName) = TranslateDbUpdateException(ex);
            return ServiceResult.Fail(errorMessage, fieldName);
        }
    }

    public async Task<ServiceResult> SetDeviceActiveStatusAsync(int id, bool isActive, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return ServiceResult.NotFound("Cihaz bulunamadı.");
        }

        var device = await _context.Devices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device is null)
        {
            return ServiceResult.NotFound("Cihaz bulunamadı.");
        }

        if (device.IsActive == isActive)
        {
            return ServiceResult.Success();
        }

        device.IsActive = isActive;
        await _context.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    private static ServiceResult<NormalizedDeviceInput> ValidateAndNormalize(
        string? deviceType,
        string? brand,
        string? model,
        string? serialNumber)
    {
        var normalizedDeviceType = (deviceType ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(normalizedDeviceType))
        {
            return ServiceResult<NormalizedDeviceInput>.Fail(
                "Cihaz türü zorunludur.",
                nameof(CreateDeviceViewModel.DeviceType));
        }

        if (normalizedDeviceType.Length > 80)
        {
            return ServiceResult<NormalizedDeviceInput>.Fail(
                "Cihaz türü en fazla 80 karakter olabilir.",
                nameof(CreateDeviceViewModel.DeviceType));
        }

        var normalizedBrand = (brand ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(normalizedBrand))
        {
            return ServiceResult<NormalizedDeviceInput>.Fail(
                "Marka zorunludur.",
                nameof(CreateDeviceViewModel.Brand));
        }

        if (normalizedBrand.Length > 80)
        {
            return ServiceResult<NormalizedDeviceInput>.Fail(
                "Marka en fazla 80 karakter olabilir.",
                nameof(CreateDeviceViewModel.Brand));
        }

        var normalizedModel = (model ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(normalizedModel))
        {
            return ServiceResult<NormalizedDeviceInput>.Fail(
                "Model zorunludur.",
                nameof(CreateDeviceViewModel.Model));
        }

        if (normalizedModel.Length > 120)
        {
            return ServiceResult<NormalizedDeviceInput>.Fail(
                "Model en fazla 120 karakter olabilir.",
                nameof(CreateDeviceViewModel.Model));
        }

        var normalizedSerialNumber = string.IsNullOrWhiteSpace(serialNumber)
            ? null
            : serialNumber.Trim();

        if (normalizedSerialNumber is not null && normalizedSerialNumber.Length > 100)
        {
            return ServiceResult<NormalizedDeviceInput>.Fail(
                "Seri numarası en fazla 100 karakter olabilir.",
                nameof(CreateDeviceViewModel.SerialNumber));
        }

        return ServiceResult<NormalizedDeviceInput>.Success(
            new NormalizedDeviceInput(
                normalizedDeviceType,
                normalizedBrand,
                normalizedModel,
                normalizedSerialNumber));
    }

    private static (string ErrorMessage, string? FieldName) TranslateDbUpdateException(DbUpdateException ex)
    {
        if (ex.InnerException is PostgresException pgEx)
        {
            if (pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return pgEx.ConstraintName switch
                {
                    "IX_Devices_SerialNumber" => (
                        "Bu seri numarasıyla kayıtlı bir cihaz zaten mevcut.",
                        nameof(CreateDeviceViewModel.SerialNumber)),
                    _ => ("Bu bilgilerle kayıtlı bir cihaz zaten mevcut.", null)
                };
            }

            if (pgEx.SqlState == PostgresErrorCodes.ForeignKeyViolation)
            {
                return pgEx.ConstraintName switch
                {
                    "FK_Devices_Customers_CustomerId" => (
                        "Seçilen müşteri bulunamadı.",
                        nameof(CreateDeviceViewModel.CustomerId)),
                    _ => ("Seçilen ilişkili kayıt bulunamadı.", null)
                };
            }

            if (pgEx.SqlState == PostgresErrorCodes.CheckViolation)
            {
                return pgEx.ConstraintName switch
                {
                    "CK_Devices_DeviceType_NotBlank" => (
                        "Cihaz türü zorunludur.",
                        nameof(CreateDeviceViewModel.DeviceType)),
                    "CK_Devices_Brand_NotBlank" => (
                        "Marka zorunludur.",
                        nameof(CreateDeviceViewModel.Brand)),
                    "CK_Devices_Model_NotBlank" => (
                        "Model zorunludur.",
                        nameof(CreateDeviceViewModel.Model)),
                    "CK_Devices_SerialNumber_NotBlank" => (
                        "Seri numarası geçersiz.",
                        nameof(CreateDeviceViewModel.SerialNumber)),
                    _ => ("Cihaz bilgileri geçersiz.", null)
                };
            }
        }

        TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out var message);
        return (message, null);
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private sealed record NormalizedDeviceInput(
        string DeviceType,
        string Brand,
        string Model,
        string? SerialNumber);
}

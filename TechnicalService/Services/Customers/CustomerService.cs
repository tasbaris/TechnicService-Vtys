using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TechnicalService.Data;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Services.Common;
using TechnicalService.ViewModels.Customers;

namespace TechnicalService.Services.Customers;

public sealed partial class CustomerService : ICustomerService
{
    private readonly ApplicationDbContext _context;

    public CustomerService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CustomerListViewModel> GetCustomersAsync(
        string? searchTerm,
        bool? isActive,
        int page = 1,
        int pageSize = 10,
        CancellationToken ct = default)
    {
        var normalizedPageSize = pageSize < 1 ? 10 : Math.Min(pageSize, 50);
        var normalizedPage = page < 1 ? 1 : page;
        var trimmedSearch = string.IsNullOrWhiteSpace(searchTerm) ? null : searchTerm.Trim();

        IQueryable<Customer> searchQuery = _context.Customers.AsNoTracking();

        if (trimmedSearch is not null)
        {
            var pattern = $"%{EscapeLikePattern(trimmedSearch)}%";
            var strippedPhone = PhoneSeparatorRegex().Replace(trimmedSearch, string.Empty);
            var hasStripped = !string.IsNullOrEmpty(strippedPhone)
                && !string.Equals(strippedPhone, trimmedSearch, StringComparison.Ordinal);
            var strippedPattern = hasStripped ? $"%{EscapeLikePattern(strippedPhone)}%" : string.Empty;

            searchQuery = searchQuery.Where(c =>
                EF.Functions.ILike(c.FirstName, pattern, "\\")
                || EF.Functions.ILike(c.LastName, pattern, "\\")
                || EF.Functions.ILike(c.FirstName + " " + c.LastName, pattern, "\\")
                || EF.Functions.ILike(c.Phone, pattern, "\\")
                || (hasStripped && EF.Functions.ILike(c.Phone, strippedPattern, "\\"))
                || (c.Email != null && EF.Functions.ILike(c.Email, pattern, "\\")));
        }

        var totalActiveCount = await searchQuery.CountAsync(c => c.IsActive, ct);
        var totalPassiveCount = await searchQuery.CountAsync(c => !c.IsActive, ct);

        var filteredQuery = isActive.HasValue
            ? searchQuery.Where(c => c.IsActive == isActive.Value)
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
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Skip((currentPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(c => new CustomerListItemViewModel
            {
                Id = c.Id,
                FirstName = c.FirstName,
                LastName = c.LastName,
                FullName = c.FirstName + " " + c.LastName,
                Phone = c.Phone,
                Email = c.Email,
                IsActive = c.IsActive,
                DeviceCount = c.Devices.Count(),
                CreatedAt = c.CreatedAt
            })
            .ToListAsync(ct);

        return new CustomerListViewModel
        {
            Items = items,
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

    public async Task<CustomerDetailViewModel?> GetCustomerDetailAsync(int id, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return null;
        }

        return await _context.Customers
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CustomerDetailViewModel
            {
                Id = c.Id,
                FirstName = c.FirstName,
                LastName = c.LastName,
                FullName = c.FirstName + " " + c.LastName,
                Phone = c.Phone,
                Email = c.Email,
                IsActive = c.IsActive,
                CreatedAt = c.CreatedAt,
                TotalServiceOrderCount = c.Devices.SelectMany(d => d.ServiceOrders).Count(),
                OpenServiceOrderCount = c.Devices
                    .SelectMany(d => d.ServiceOrders)
                    .Count(so => so.Status != ServiceStatus.Completed
                                 && so.Status != ServiceStatus.Delivered
                                 && so.Status != ServiceStatus.Cancelled),
                Devices = c.Devices
                    .OrderByDescending(d => d.IsActive)
                    .ThenByDescending(d => d.CreatedAt)
                    .ThenByDescending(d => d.Id)
                    .Select(d => new CustomerDeviceSummaryViewModel
                    {
                        Id = d.Id,
                        DeviceType = d.DeviceType,
                        Brand = d.Brand,
                        Model = d.Model,
                        SerialNumber = d.SerialNumber,
                        IsActive = d.IsActive,
                        ServiceOrderCount = d.ServiceOrders.Count(),
                        CreatedAt = d.CreatedAt
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);
    }

    public async Task<EditCustomerViewModel?> GetCustomerForEditAsync(int id, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return null;
        }

        return await _context.Customers
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new EditCustomerViewModel
            {
                Id = c.Id,
                FirstName = c.FirstName,
                LastName = c.LastName,
                Phone = c.Phone,
                Email = c.Email,
                IsActive = c.IsActive
            })
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ServiceResult<int>> CreateCustomerAsync(CreateCustomerViewModel model, CancellationToken ct = default)
    {
        var validation = ValidateAndNormalize(model.FirstName, model.LastName, model.Phone, model.Email);
        if (!validation.Succeeded)
        {
            return ServiceResult<int>.Fail(validation.ErrorMessage!, validation.FieldName);
        }

        var normalized = validation.Value!;

        var phoneExists = await _context.Customers
            .AsNoTracking()
            .AnyAsync(c => c.Phone == normalized.Phone, ct);
        if (phoneExists)
        {
            return ServiceResult<int>.Fail(
                "Bu telefon numarasıyla kayıtlı bir müşteri zaten mevcut.",
                nameof(CreateCustomerViewModel.Phone));
        }

        if (normalized.Email is not null)
        {
            var normalizedEmailLower = normalized.Email.ToLowerInvariant();
            var emailExists = await _context.Customers
                .AsNoTracking()
                .AnyAsync(c => c.Email != null && c.Email.ToLower() == normalizedEmailLower, ct);
            if (emailExists)
            {
                return ServiceResult<int>.Fail(
                    "Bu e-posta adresiyle kayıtlı bir müşteri zaten mevcut.",
                    nameof(CreateCustomerViewModel.Email));
            }
        }

        var customer = new Customer
        {
            FirstName = normalized.FirstName,
            LastName = normalized.LastName,
            Phone = normalized.Phone,
            Email = normalized.Email,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.Customers.Add(customer);

        try
        {
            await _context.SaveChangesAsync(ct);
            return ServiceResult<int>.Success(customer.Id);
        }
        catch (DbUpdateException ex) when (TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out _))
        {
            var (errorMessage, fieldName) = TranslateDbUpdateException(ex);
            return ServiceResult<int>.Fail(errorMessage, fieldName);
        }
    }

    public async Task<ServiceResult> UpdateCustomerAsync(int id, EditCustomerViewModel model, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return ServiceResult.NotFound("Müşteri bulunamadı.");
        }

        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return ServiceResult.NotFound("Müşteri bulunamadı.");
        }

        var validation = ValidateAndNormalize(model.FirstName, model.LastName, model.Phone, model.Email);
        if (!validation.Succeeded)
        {
            return ServiceResult.Fail(validation.ErrorMessage!, validation.FieldName);
        }

        var normalized = validation.Value!;

        var phoneExists = await _context.Customers
            .AsNoTracking()
            .AnyAsync(c => c.Id != id && c.Phone == normalized.Phone, ct);
        if (phoneExists)
        {
            return ServiceResult.Fail(
                "Bu telefon numarasıyla kayıtlı bir müşteri zaten mevcut.",
                nameof(EditCustomerViewModel.Phone));
        }

        if (normalized.Email is not null)
        {
            var normalizedEmailLower = normalized.Email.ToLowerInvariant();
            var emailExists = await _context.Customers
                .AsNoTracking()
                .AnyAsync(c => c.Id != id && c.Email != null && c.Email.ToLower() == normalizedEmailLower, ct);
            if (emailExists)
            {
                return ServiceResult.Fail(
                    "Bu e-posta adresiyle kayıtlı bir müşteri zaten mevcut.",
                    nameof(EditCustomerViewModel.Email));
            }
        }

        customer.FirstName = normalized.FirstName;
        customer.LastName = normalized.LastName;
        customer.Phone = normalized.Phone;
        customer.Email = normalized.Email;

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

    public async Task<ServiceResult> SetCustomerActiveStatusAsync(int id, bool isActive, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return ServiceResult.NotFound("Müşteri bulunamadı.");
        }

        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return ServiceResult.NotFound("Müşteri bulunamadı.");
        }

        if (customer.IsActive == isActive)
        {
            return ServiceResult.Success();
        }

        customer.IsActive = isActive;
        await _context.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    private static ServiceResult<NormalizedCustomerInput> ValidateAndNormalize(
        string? firstName,
        string? lastName,
        string? phone,
        string? email)
    {
        var normalizedFirstName = (firstName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(normalizedFirstName))
        {
            return ServiceResult<NormalizedCustomerInput>.Fail(
                "Ad zorunludur.",
                nameof(CreateCustomerViewModel.FirstName));
        }

        if (normalizedFirstName.Length > 100)
        {
            return ServiceResult<NormalizedCustomerInput>.Fail(
                "Ad en fazla 100 karakter olabilir.",
                nameof(CreateCustomerViewModel.FirstName));
        }

        var normalizedLastName = (lastName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(normalizedLastName))
        {
            return ServiceResult<NormalizedCustomerInput>.Fail(
                "Soyad zorunludur.",
                nameof(CreateCustomerViewModel.LastName));
        }

        if (normalizedLastName.Length > 100)
        {
            return ServiceResult<NormalizedCustomerInput>.Fail(
                "Soyad en fazla 100 karakter olabilir.",
                nameof(CreateCustomerViewModel.LastName));
        }

        var trimmedPhone = (phone ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmedPhone))
        {
            return ServiceResult<NormalizedCustomerInput>.Fail(
                "Telefon numarası zorunludur.",
                nameof(CreateCustomerViewModel.Phone));
        }

        if (!PhoneFormatRegex().IsMatch(trimmedPhone))
        {
            return ServiceResult<NormalizedCustomerInput>.Fail(
                "Geçerli bir telefon numarası giriniz.",
                nameof(CreateCustomerViewModel.Phone));
        }

        var normalizedPhone = PhoneSeparatorRegex().Replace(trimmedPhone, string.Empty);
        var digitCount = normalizedPhone.Count(char.IsAsciiDigit);
        if (normalizedPhone.Length > 20 || digitCount < 10 || digitCount > 15)
        {
            return ServiceResult<NormalizedCustomerInput>.Fail(
                "Geçerli bir telefon numarası giriniz.",
                nameof(CreateCustomerViewModel.Phone));
        }

        var normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        if (normalizedEmail is not null)
        {
            if (normalizedEmail.Length > 256)
            {
                return ServiceResult<NormalizedCustomerInput>.Fail(
                    "E-posta en fazla 256 karakter olabilir.",
                    nameof(CreateCustomerViewModel.Email));
            }

            if (!EmailFormatRegex().IsMatch(normalizedEmail))
            {
                return ServiceResult<NormalizedCustomerInput>.Fail(
                    "Geçerli bir e-posta adresi giriniz.",
                    nameof(CreateCustomerViewModel.Email));
            }
        }

        return ServiceResult<NormalizedCustomerInput>.Success(
            new NormalizedCustomerInput(normalizedFirstName, normalizedLastName, normalizedPhone, normalizedEmail));
    }

    private static (string ErrorMessage, string? FieldName) TranslateDbUpdateException(DbUpdateException ex)
    {
        if (ex.InnerException is PostgresException pgEx)
        {
            if (pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return pgEx.ConstraintName switch
                {
                    "UQ_Customers_Phone" => (
                        "Bu telefon numarasıyla kayıtlı bir müşteri zaten mevcut.",
                        nameof(CreateCustomerViewModel.Phone)),
                    "IX_Customers_Email" => (
                        "Bu e-posta adresiyle kayıtlı bir müşteri zaten mevcut.",
                        nameof(CreateCustomerViewModel.Email)),
                    _ => ("Bu bilgilerle kayıtlı bir müşteri zaten mevcut.", null)
                };
            }

            if (pgEx.SqlState == PostgresErrorCodes.CheckViolation)
            {
                return pgEx.ConstraintName switch
                {
                    "CK_Customers_FirstName_NotBlank" => (
                        "Ad zorunludur.",
                        nameof(CreateCustomerViewModel.FirstName)),
                    "CK_Customers_LastName_NotBlank" => (
                        "Soyad zorunludur.",
                        nameof(CreateCustomerViewModel.LastName)),
                    "CK_Customers_Phone_NotBlank" => (
                        "Telefon numarası zorunludur.",
                        nameof(CreateCustomerViewModel.Phone)),
                    _ => ("Müşteri bilgileri geçersiz.", null)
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

    [GeneratedRegex(@"^\+?[0-9][0-9\s\-\(\)]{6,19}$")]
    private static partial Regex PhoneFormatRegex();

    [GeneratedRegex(@"[\s\-\(\)]")]
    private static partial Regex PhoneSeparatorRegex();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailFormatRegex();

    private sealed record NormalizedCustomerInput(
        string FirstName,
        string LastName,
        string Phone,
        string? Email);
}

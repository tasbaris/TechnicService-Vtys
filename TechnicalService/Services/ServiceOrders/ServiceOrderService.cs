using TechnicalService.Constants;
using TechnicalService.Models.Identity;
using Microsoft.EntityFrameworkCore;
using TechnicalService.Data;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Services.Common;
using TechnicalService.ViewModels.ServiceOrders;
namespace TechnicalService.Services.ServiceOrders;

public sealed class ServiceOrderService(ApplicationDbContext db)
{
    public async Task PopulateAsync(CreateServiceOrderViewModel model, CancellationToken ct = default)
    {
        model.AvailableDevices = await db.Devices.AsNoTracking()
            .Where(d => d.IsActive && d.Customer.IsActive).OrderBy(d => d.Id)
            .Select(d => new DeviceOption(d.Id, d.Customer.FirstName + " " + d.Customer.LastName + " — " + d.Brand + " " + d.Model))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<string>> CreateAsync(CreateServiceOrderViewModel input, string userId, CancellationToken ct = default)
    {
        var complaint = input.Complaint?.Trim();
        if (string.IsNullOrWhiteSpace(complaint) || complaint.Length > 2000)
            return ServiceResult<string>.Fail("Şikâyet 1–2000 karakter olmalıdır.", nameof(input.Complaint));
        // Locks prevent device/customer deactivation or transfer during the opening transaction.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var devices = await db.Devices.FromSqlInterpolated($"SELECT * FROM \"Devices\" WHERE \"Id\" = {input.DeviceId} FOR UPDATE").ToListAsync(ct);
        var device = devices.SingleOrDefault();
        if (device is null || !device.IsActive)
            return ServiceResult<string>.Fail("Aktif bir cihaz seçiniz.", nameof(input.DeviceId));
        var customers = await db.Customers.FromSqlInterpolated($"SELECT * FROM \"Customers\" WHERE \"Id\" = {device.CustomerId} FOR UPDATE").ToListAsync(ct);
        if (!customers.Single().IsActive)
            return ServiceResult<string>.Fail("Pasif müşteriye servis açılamaz.", nameof(input.DeviceId));
        var now = DateTime.UtcNow;
        var order = new ServiceOrder { DeviceId = device.Id, Complaint = complaint, CreatedByUserId = userId, OpenedAt = now };
        order.StatusHistories.Add(new ServiceStatusHistory { NewStatus = ServiceStatus.Accepted, ChangedByUserId = userId, ChangedAt = now, Note = "Servis açıldı." });
        db.ServiceOrders.Add(order);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<string>.Success(order.ServiceNumber);
    }

    public async Task<ServiceOrderListViewModel> ListAsync(ServiceOrderFilter filter, string? technicianId, CancellationToken ct = default)
    {
        filter.PageSize = filter.PageSize < 1 ? 10 : Math.Min(filter.PageSize, 50);
        var query = db.ServiceOrders.AsNoTracking();
        if (technicianId is not null) query = query.Where(s => s.TechnicianId == technicianId);
        if (filter.Status.HasValue) query = query.Where(s => s.Status == filter.Status);
        filter.ServiceNumber = filter.ServiceNumber?.Trim();
        if (!string.IsNullOrEmpty(filter.ServiceNumber))
        {
            var pattern = "%" + filter.ServiceNumber.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(s => EF.Functions.ILike(s.ServiceNumber, pattern, "\\"));
        }
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        if (filter.From.HasValue)
        {
            var from = TimeZoneInfo.ConvertTimeToUtc(filter.From.Value.ToDateTime(TimeOnly.MinValue), zone);
            query = query.Where(s => s.OpenedAt >= from);
        }
        if (filter.To.HasValue && filter.To.Value < DateOnly.MaxValue)
        {
            var to = TimeZoneInfo.ConvertTimeToUtc(filter.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
            query = query.Where(s => s.OpenedAt < to);
        }
        var count = await query.CountAsync(ct);
        filter.Page = Math.Clamp(filter.Page, 1, Math.Max(1, (int)Math.Ceiling(count / (double)filter.PageSize)));
        var items = await query.OrderByDescending(s => s.OpenedAt).ThenByDescending(s => s.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(s => new ServiceOrderListItem(s.Id, s.ServiceNumber, s.Device.Customer.FirstName + " " + s.Device.Customer.LastName,
                s.Device.Brand + " " + s.Device.Model, s.Technician == null ? null : s.Technician.FirstName + " " + s.Technician.LastName, s.Status, s.OpenedAt)).ToListAsync(ct);
        return new ServiceOrderListViewModel { Filter = filter, TotalCount = count, Items = items };
    }

    public async Task<ServiceOrderDetailViewModel?> GetDetailsAsync(int id, string? technicianId, CancellationToken ct)
    {
        var detail = await db.ServiceOrders.AsNoTracking()
            .Where(order => order.Id == id && (technicianId == null || order.TechnicianId == technicianId))
            .Select(order => new ServiceOrderDetailViewModel
            {
                Id = order.Id,
                ServiceNumber = order.ServiceNumber,
                CustomerId = order.Device.CustomerId,
                CustomerName = order.Device.Customer.FirstName + " " + order.Device.Customer.LastName,
                DeviceId = order.DeviceId,
                DeviceName = order.Device.Brand + " " + order.Device.Model,
                SerialNumber = order.Device.SerialNumber,
                Complaint = order.Complaint,
                Diagnosis = order.Diagnosis,
                Status = order.Status,
                OpenedAt = order.OpenedAt,
                TechnicianId = order.TechnicianId,
                TechnicianName = order.Technician == null ? null : order.Technician.FirstName + " " + order.Technician.LastName,
                Operations = order.ServiceOperations.OrderByDescending(operation => operation.CreatedAt)
                    .ThenByDescending(operation => operation.Id)
                    .Select(operation => new ServiceOrderOperationItem(operation.OperationType.Name, operation.Description, operation.CreatedAt))
                    .ToList(),
                IsAssignable = order.Status != ServiceStatus.Completed
                    && order.Status != ServiceStatus.Delivered && order.Status != ServiceStatus.Cancelled
            }).SingleOrDefaultAsync(ct);

        if (detail is { IsAssignable: true } && technicianId is null)
        {
            detail.AvailableTechnicians = await ActiveTechnicians().OrderBy(user => user.FirstName)
                .ThenBy(user => user.LastName).ThenBy(user => user.Id)
                .Select(user => new TechnicianOption(user.Id, user.FirstName + " " + user.LastName))
                .ToListAsync(ct);
        }

        return detail;
    }

    public async Task<ServiceResult> AssignTechnicianAsync(int id, string technicianId, CancellationToken ct)
    {
        var order = await db.ServiceOrders.SingleOrDefaultAsync(order => order.Id == id, ct);
        if (order is null)
        {
            return ServiceResult.NotFound("Servis kaydı bulunamadı.");
        }

        if (order.Status is ServiceStatus.Completed or ServiceStatus.Delivered or ServiceStatus.Cancelled)
        {
            return ServiceResult.Fail("Tamamlanan, teslim edilen veya iptal edilen servise teknisyen atanamaz.");
        }

        if (!await ActiveTechnicians().AnyAsync(user => user.Id == technicianId, ct))
        {
            return ServiceResult.Fail("Aktif bir teknisyen seçin.");
        }

        order.TechnicianId = technicianId;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult.Fail("Servis kaydı değişti. Güncel bilgileri kontrol edip tekrar deneyin.");
        }

        return ServiceResult.Success();
    }

    private IQueryable<ApplicationUser> ActiveTechnicians() =>
        from user in db.Users
        join userRole in db.UserRoles on user.Id equals userRole.UserId
        join role in db.Roles on userRole.RoleId equals role.Id
        where user.IsActive && role.NormalizedName == RoleNames.Technician.ToUpperInvariant()
        select user;
}

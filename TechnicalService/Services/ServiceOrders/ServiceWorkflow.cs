using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TechnicalService.Constants;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Services.Common;
using TechnicalService.ViewModels.ServiceOrders;
namespace TechnicalService.Services.ServiceOrders;

public sealed partial class ServiceOrderService
{
    private static bool Manager(ClaimsPrincipal user) => user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.Advisor);
    private static bool Accessible(ServiceOrder order, ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id &&
        (Manager(user) || (user.IsInRole(RoleNames.Technician) && order.TechnicianId == id));
    private static bool Open(ServiceOrder order) => order.Status is ServiceStatus.Accepted or ServiceStatus.Inspecting or ServiceStatus.WaitingForPart or ServiceStatus.Repairing;
    private static ServiceStatus[] Next(ServiceStatus status) => status switch
    {
        ServiceStatus.Accepted => [ServiceStatus.Inspecting],
        ServiceStatus.Inspecting => [ServiceStatus.WaitingForPart, ServiceStatus.Repairing],
        ServiceStatus.WaitingForPart => [ServiceStatus.Inspecting, ServiceStatus.Repairing],
        ServiceStatus.Repairing => [ServiceStatus.Inspecting, ServiceStatus.WaitingForPart],
        _ => []
    };

    public async Task<ServiceOrderDetailViewModel?> DetailAsync(int id, ClaimsPrincipal user, CancellationToken ct = default)
    {
        var order = await db.ServiceOrders.AsNoTracking().Include(s => s.Device).ThenInclude(d => d.Customer)
            .Include(s => s.ServiceOperations).ThenInclude(o => o.OperationType)
            .Include(s => s.Technician).Include(s => s.PartUsages).ThenInclude(p => p.SparePart).Include(s => s.StatusHistories).ThenInclude(h => h.ChangedByUser).SingleOrDefaultAsync(s => s.Id == id, ct);
        if (order is null || !Accessible(order, user)) return null;
        var canEdit = Open(order);
        var model = new ServiceOrderDetailViewModel
        {
            CompletedAt = order.CompletedAt,
            DeliveredAt = order.DeliveredAt,
            CanComplete = canEdit && order.Status != ServiceStatus.Accepted && order.TechnicianId != null && !string.IsNullOrWhiteSpace(order.Diagnosis) && (order.ServiceOperations.Count > 0 || order.PartUsages.Count > 0),
            CanDeliver = Manager(user) && order.Status == ServiceStatus.Completed,
            UsedParts = order.PartUsages.OrderBy(p => p.UsedAt).ThenBy(p => p.Id).Select(p => new UsedPartItem(p.SparePart.Name, p.Quantity, p.UnitPriceAtUsage, p.UsedAt)).ToList(),
            Id = id,
            CustomerId = order.Device.CustomerId,
            DeviceId = order.DeviceId,
            SerialNumber = order.Device.SerialNumber,
            TechnicianName = order.Technician == null ? null : order.Technician.FirstName + " " + order.Technician.LastName,
            ServiceNumber = order.ServiceNumber,
            CustomerName = order.Device.Customer.FirstName + " " + order.Device.Customer.LastName,
            DeviceName = order.Device.Brand + " " + order.Device.Model,
            Complaint = order.Complaint,
            Diagnosis = order.Diagnosis,
            TechnicianId = order.TechnicianId,
            Status = order.Status,
            OpenedAt = order.OpenedAt,
            CanAssign = canEdit && Manager(user),
            Assignment = new() { TechnicianId = order.TechnicianId ?? "" },
            DiagnosisForm = new() { Diagnosis = order.Diagnosis ?? "" },
            Operations = order.ServiceOperations.OrderBy(o => o.CreatedAt).ThenBy(o => o.Id).Select(o => new LaborItem(o.OperationType.Name, o.Description, o.AppliedLaborPrice, o.CreatedAt)).ToList(),
            History = order.StatusHistories.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).Select(h => new StatusHistoryItem(h.PreviousStatus, h.NewStatus, h.ChangedByUserId, h.ChangedAt, h.Note)
            {
                ChangedByName = (h.ChangedByUser.FirstName + " " + h.ChangedByUser.LastName).Trim()
            }).ToList(),
            LaborTotal = order.ServiceOperations.Sum(o => o.AppliedLaborPrice),
            PartsTotal = order.PartUsages.Sum(p => p.Quantity * p.UnitPriceAtUsage)
        };
        model.DurationHours = await db.Database.SqlQuery<decimal?>($"SELECT fn_service_duration_hours({id}) AS \"Value\"").SingleAsync(ct);
        var databaseTotal = await db.Database.SqlQuery<decimal>($"SELECT fn_service_total({id}) AS \"Value\"").SingleAsync(ct);
        model.PartsTotal = databaseTotal - model.LaborTotal;
        if (canEdit)
        {
            model.AvailableParts = await db.SpareParts.AsNoTracking().Where(p => p.IsActive && p.StockQuantity > 0).OrderBy(p => p.Name).Select(p => new PartOption(p.Id, p.Name, p.StockQuantity, p.UnitPrice)).ToListAsync(ct);
            model.OperationTypes = await db.OperationTypes.AsNoTracking().Where(o => o.IsActive).OrderBy(o => o.Name).Select(o => new OperationOption(o.Id, o.Name, o.DefaultLaborPrice)).ToListAsync(ct);
            model.AllowedStatuses = Next(order.Status).Where(_ => order.TechnicianId != null).Concat(Manager(user) && order.ServiceOperations.Count == 0 && order.PartUsages.Count == 0 ? new[] { ServiceStatus.Cancelled } : []).ToArray();
        }
        if (model.CanAssign)
            model.Technicians = await (from u in db.Users.AsNoTracking() join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where u.IsActive && r.Name == RoleNames.Technician orderby u.FirstName, u.Id select new TechnicianOption(u.Id, u.FirstName + " " + u.LastName)).ToListAsync(ct);
        return model;
    }

    // All workflow writers lock the same service row; future part/completion writers must do likewise.
    private async Task<ServiceResult> MutateAsync(int id, ClaimsPrincipal user, Func<ServiceOrder, Task<ServiceResult>> action, CancellationToken ct)
    {
        try
        {

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var orders = await db.ServiceOrders.FromSqlInterpolated($"SELECT *, xmin FROM \"ServiceOrders\" WHERE \"Id\" = {id} FOR UPDATE").ToListAsync(ct);
            var order = orders.SingleOrDefault();
            if (order is null) return ServiceResult.NotFound();
            await db.Entry(order).ReloadAsync(ct);
            if (!Accessible(order, user)) return ServiceResult.NotFound();
            if (!Open(order)) return ServiceResult.Fail("Kapalı serviste değişiklik yapılamaz.");
            var result = await action(order);
            if (!result.Succeeded) return result;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;

        }
        catch (Exception ex) when (TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out _))
        {
            TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out var message);
            return ServiceResult.Fail(message);
        }
    }

    public Task<ServiceResult> AssignAsync(int id, AssignTechnicianInput input, ClaimsPrincipal user, CancellationToken ct = default) => MutateAsync(id, user, async order =>
    {
        if (!Manager(user)) return ServiceResult.Fail("Atama yetkiniz yok.");
        var valid = await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where u.Id == input.TechnicianId && u.IsActive && r.Name == RoleNames.Technician select u.Id).AnyAsync(ct);
        if (!valid) return ServiceResult.Fail("Aktif bir teknisyen seçiniz.", nameof(input.TechnicianId));
        order.TechnicianId = input.TechnicianId;
        return ServiceResult.Success();
    }, ct);

    public Task<ServiceResult> DiagnoseAsync(int id, DiagnosisInput input, ClaimsPrincipal user, CancellationToken ct = default) => MutateAsync(id, user, order =>
    {
        if (string.IsNullOrWhiteSpace(input.Diagnosis) || input.Diagnosis.Trim().Length > 4000) return Task.FromResult(ServiceResult.Fail("Tespit 1–4000 karakter olmalıdır.", nameof(input.Diagnosis)));
        order.Diagnosis = input.Diagnosis.Trim();
        return Task.FromResult(ServiceResult.Success());
    }, ct);

    public Task<ServiceResult> AddOperationAsync(int id, AddOperationInput input, ClaimsPrincipal user, CancellationToken ct = default) => MutateAsync(id, user, async order =>
    {
        if (string.IsNullOrWhiteSpace(input.Description) || input.Description.Trim().Length > 1000) return ServiceResult.Fail("Açıklama 1–1000 karakter olmalıdır.", nameof(input.Description));
        var type = await db.OperationTypes.AsNoTracking().SingleOrDefaultAsync(o => o.Id == input.OperationTypeId && o.IsActive, ct);
        if (type is null) return ServiceResult.Fail("Aktif işlem türü seçiniz.", nameof(input.OperationTypeId));
        var price = input.AppliedLaborPrice ?? type.DefaultLaborPrice;
        if (price < 0 || price > 9999999999.99m || decimal.Round(price, 2) != price) return ServiceResult.Fail("Ücret negatif olamaz ve en fazla iki ondalık içermelidir.", nameof(input.AppliedLaborPrice));
        db.ServiceOperations.Add(new() { ServiceOrderId = id, OperationTypeId = type.Id, Description = input.Description.Trim(), AppliedLaborPrice = price, PerformedByUserId = user.FindFirstValue(ClaimTypes.NameIdentifier)! });
        return ServiceResult.Success();
    }, ct);

    public Task<ServiceResult> ChangeStatusAsync(int id, ChangeStatusInput input, ClaimsPrincipal user, CancellationToken ct = default) => MutateAsync(id, user, async order =>
    {
        if (input.Note?.Length > 1000) return ServiceResult.Fail("Not en fazla 1000 karakter olabilir.", nameof(input.Note));
        if (input.Status == ServiceStatus.Cancelled)
        {
            if (!Manager(user) || string.IsNullOrWhiteSpace(input.Note)) return ServiceResult.Fail("İptal için danışman/yönetici yetkisi ve gerekçe gerekir.", nameof(input.Note));
            if (await db.ServiceOperations.AnyAsync(o => o.ServiceOrderId == id, ct) || await db.PartUsages.AnyAsync(p => p.ServiceOrderId == id, ct)) return ServiceResult.Fail("İşçilik veya parça bulunan servis iptal edilemez.");
            order.CancelledAt = DateTime.UtcNow;
            order.CancellationReason = input.Note.Trim();
        }
        else if (!Next(order.Status).Contains(input.Status) || order.TechnicianId is null)
            return ServiceResult.Fail("Geçersiz durum geçişi veya eksik teknisyen.", nameof(input.Status));
        db.ServiceStatusHistories.Add(new() { ServiceOrderId = id, PreviousStatus = order.Status, NewStatus = input.Status, ChangedByUserId = user.FindFirstValue(ClaimTypes.NameIdentifier)!, Note = input.Note?.Trim(), ChangedAt = DateTime.UtcNow });
        order.Status = input.Status;
        return ServiceResult.Success();
    }, ct);
}

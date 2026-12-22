using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TechnicalService.Models.Enums;
using TechnicalService.Services.Common;
using TechnicalService.ViewModels.ServiceOrders;
namespace TechnicalService.Services.ServiceOrders;

public sealed partial class ServiceOrderService
{
    private async Task<ServiceResult> ProcedureAsync(FormattableString sql, CancellationToken ct)
    {
        try { await db.Database.ExecuteSqlInterpolatedAsync(sql, ct); return ServiceResult.Success(); }
        catch (PostgresException ex) when (ex.SqlState == "P0002") { return ServiceResult.NotFound(); }
        catch (PostgresException ex) when (ex.SqlState == "P0001") { return ServiceResult.Fail(ex.MessageText); }
        catch (Exception ex) when (TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out _))
        {
            TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out var message);
            return ServiceResult.Fail(message);
        }
    }
    public Task<ServiceResult> UsePartAsync(int id, UsePartInput input, ClaimsPrincipal user, CancellationToken ct = default)
    {
        var actor = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) return Task.FromResult(ServiceResult.NotFound());
        return ProcedureAsync($"CALL sp_use_spare_part({id}, {input.SparePartId}, {input.Quantity}, {actor})", ct);
    }
    public Task<ServiceResult> CompleteAsync(int id, ClaimsPrincipal user, CancellationToken ct = default)
    {
        var actor = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) return Task.FromResult(ServiceResult.NotFound());
        return ProcedureAsync($"CALL sp_complete_service({id}, {actor})", ct);
    }
    public async Task<ServiceResult> DeliverAsync(int id, ClaimsPrincipal user, CancellationToken ct = default)
    {
        try
        {

            if (!Manager(user)) return ServiceResult.NotFound();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var rows = await db.ServiceOrders.FromSqlInterpolated($"SELECT *, xmin FROM \"ServiceOrders\" WHERE \"Id\"={id} FOR UPDATE").AsNoTracking().ToListAsync(ct);
            var order = rows.SingleOrDefault();
            if (order is null || !Accessible(order, user)) return ServiceResult.NotFound();
            if (order.Status != ServiceStatus.Completed) return ServiceResult.Fail("Yalnızca tamamlanan servis teslim edilebilir.");
            var now = DateTime.UtcNow;
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"ServiceOrders\" SET \"Status\"='Delivered', \"DeliveredAt\"={now} WHERE \"Id\"={id}", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"ServiceStatusHistories\" (\"ServiceOrderId\",\"PreviousStatus\",\"NewStatus\",\"ChangedByUserId\",\"ChangedAt\",\"Note\") VALUES ({id},'Completed','Delivered',{user.FindFirstValue(ClaimTypes.NameIdentifier)},{now},'Cihaz teslim edildi.')", ct);
            await transaction.CommitAsync(ct);
            return ServiceResult.Success();

        }
        catch (Exception ex) when (TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out _))
        {
            TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out var message);
            return ServiceResult.Fail(message);
        }
    }
}

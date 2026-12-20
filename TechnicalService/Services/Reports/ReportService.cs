using Microsoft.EntityFrameworkCore;
using TechnicalService.Data;
using TechnicalService.ViewModels.Reports;
namespace TechnicalService.Services.Reports;

public sealed class ReportService(ReportingDbContext db)
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    private static DateTime Start(DateOnly day) => day == DateOnly.MinValue ? DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc) : TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Zone);
    private static DateTime End(DateOnly? day) => day is null || day == DateOnly.MaxValue ? DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc) : Start(day.Value.AddDays(1));
    private static async Task<ReportPage<T>> PageAsync<T>(IOrderedQueryable<T> query, ReportFilter filter, CancellationToken ct)
    {
        filter.PageSize = filter.PageSize < 1 ? 25 : Math.Min(filter.PageSize,100);
        var count = await query.CountAsync(ct);
        filter.Page = Math.Clamp(filter.Page,1,Math.Max(1,(int)Math.Ceiling(count/(double)filter.PageSize)));
        return new(await query.Skip((filter.Page-1)*filter.PageSize).Take(filter.PageSize).ToListAsync(ct),filter,count);
    }
    public Task<ReportPage<OpenServiceRow>> OpenAsync(ReportFilter filter,CancellationToken ct)
    {
        var query=db.Set<OpenServiceRow>().AsNoTracking();
        var from=Start(filter.From ?? DateOnly.MinValue); var to=End(filter.To);
        query=query.Where(s=>s.OpenedAt>=from && s.OpenedAt<to);
        if(filter.CustomerId.HasValue) query=query.Where(s=>s.CustomerId==filter.CustomerId);
        return PageAsync(query.OrderByDescending(s=>s.OpenedAt).ThenByDescending(s=>s.ServiceOrderId),filter,ct);
    }
    public Task<ReportPage<WorkloadRow>> WorkloadAsync(ReportFilter filter,CancellationToken ct) =>
        PageAsync(db.Set<WorkloadRow>().AsNoTracking().OrderByDescending(s=>s.OpenCount).ThenBy(s=>s.TechnicianId),filter,ct);
    public Task<ReportPage<LowStockRow>> LowStockAsync(ReportFilter filter,CancellationToken ct) =>
        PageAsync(db.Set<LowStockRow>().AsNoTracking().OrderBy(s=>s.StockQuantity).ThenBy(s=>s.SparePartId),filter,ct);
    public Task<ReportPage<CustomerHistoryRow>> HistoryAsync(ReportFilter filter,CancellationToken ct)
    {
        var query=db.Set<CustomerHistoryRow>().AsNoTracking();
        if(filter.CustomerId.HasValue) query=query.Where(s=>s.CustomerId==filter.CustomerId);
        if(filter.From.HasValue || filter.To.HasValue)
        {
            var from=Start(filter.From ?? DateOnly.MinValue); var to=End(filter.To);
            query=query.Where(s=>s.CompletedAt>=from && s.CompletedAt<to);
        }
        return PageAsync(query.OrderByDescending(s=>s.OpenedAt).ThenByDescending(s=>s.ServiceOrderId),filter,ct);
    }
    public Task<ReportPage<MonthlyTotalRow>> MonthlyAsync(ReportFilter filter,CancellationToken ct)
    {
        if(filter.From is null && filter.To is null && filter.CustomerId is null)
            return PageAsync(db.Set<MonthlyTotalRow>().AsNoTracking().OrderByDescending(s=>s.Month),filter,ct);
        // Apply exact completion-day boundaries BEFORE aggregation, including partial months.
        var from=Start(filter.From ?? DateOnly.MinValue); var to=End(filter.To); var customer=filter.CustomerId ?? 0;
        var query=db.Database.SqlQuery<MonthlyTotalRow>($"""
            SELECT date_trunc('month', "CompletedAt" AT TIME ZONE 'Europe/Istanbul')::date AS "Month",
                count(*)::integer AS "CompletedCount", sum("Total") AS "Total"
            FROM vw_customer_service_history
            WHERE "Status" IN ('Completed','Delivered') AND "CompletedAt">={from} AND "CompletedAt"<{to}
                AND ({customer}=0 OR "CustomerId"={customer})
            GROUP BY date_trunc('month', "CompletedAt" AT TIME ZONE 'Europe/Istanbul')::date
            """);
        return PageAsync(query.OrderByDescending(s=>s.Month),filter,ct);
    }
    public Task<ReportPage<MaskedCustomerRow>> MaskedAsync(ReportFilter filter,CancellationToken ct)
    {
        var query=db.Set<MaskedCustomerRow>().AsNoTracking();
        if(filter.CustomerId.HasValue) query=query.Where(s=>s.CustomerId==filter.CustomerId);
        return PageAsync(query.OrderBy(s=>s.CustomerId),filter,ct);
    }
}

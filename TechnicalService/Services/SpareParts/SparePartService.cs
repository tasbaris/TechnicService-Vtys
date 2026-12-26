using Microsoft.EntityFrameworkCore;
using Npgsql;
using TechnicalService.Data;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Services.Common;
using TechnicalService.ViewModels.SpareParts;

namespace TechnicalService.Services.SpareParts;

public sealed class SparePartService(ApplicationDbContext db)
{
    public async Task<SparePartPage> ListAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken ct)
    {
        var query = db.SpareParts.AsNoTracking();
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        if (search is not null)
        {
            var pattern = "%" + search.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
            query = query.Where(part => EF.Functions.ILike(part.PartCode, pattern, "!")
                || EF.Functions.ILike(part.Name, pattern, "!"));
        }

        if (isActive.HasValue)
            query = query.Where(part => part.IsActive == isActive.Value);

        pageSize = pageSize < 1 ? 10 : Math.Min(pageSize, 50);
        var total = await query.CountAsync(ct);
        var totalPages = (int)Math.Ceiling(total / (double)pageSize);
        page = Math.Clamp(page, 1, Math.Max(1, totalPages));
        var critical = await query.CountAsync(part => part.IsActive && part.StockQuantity <= part.CriticalStockThreshold, ct);
        var items = await query.OrderBy(part => part.PartCode).ThenBy(part => part.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(part => new SparePartListItem(part.Id, part.PartCode, part.Name, part.UnitPrice,
                part.StockQuantity, part.CriticalStockThreshold, part.IsActive))
            .ToListAsync(ct);
        return new(items, search, isActive, page, pageSize, total, totalPages, critical);
    }

    public async Task<SparePartDetailViewModel?> DetailAsync(int id, CancellationToken ct)
    {
        var part = await db.SpareParts.AsNoTracking().Where(part => part.Id == id)
            .Select(part => new SparePartListItem(part.Id, part.PartCode, part.Name, part.UnitPrice,
                part.StockQuantity, part.CriticalStockThreshold, part.IsActive))
            .SingleOrDefaultAsync(ct);

        if (part is null) return null;

        var movements = await db.StockMovements.AsNoTracking().Where(movement => movement.SparePartId == id)
            .OrderByDescending(movement => movement.CreatedAt).ThenByDescending(movement => movement.Id)
            .Select(movement => new StockMovementItem(movement.MovementType, movement.QuantityChange,
                movement.PerformedByUser.FirstName + " " + movement.PerformedByUser.LastName,
                movement.CreatedAt, movement.Note))
            .ToListAsync(ct);

        return new SparePartDetailViewModel { Part = part, Movements = movements };
    }

    public Task<SparePartInput?> GetForEditAsync(int id, CancellationToken ct) =>
        db.SpareParts.AsNoTracking().Where(part => part.Id == id)
            .Select(part => new SparePartInput
            {
                PartCode = part.PartCode,
                Name = part.Name,
                UnitPrice = part.UnitPrice,
                CriticalStockThreshold = part.CriticalStockThreshold,
                IsActive = part.IsActive
            }).SingleOrDefaultAsync(ct);

    public async Task<ServiceResult<int>> SaveAsync(int? id, SparePartInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.PartCode) || input.PartCode.Trim().Length > 50)
            return ServiceResult<int>.Fail("Parça kodu girin.", nameof(input.PartCode));

        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 200)
            return ServiceResult<int>.Fail("Parça adı girin.", nameof(input.Name));

        if (input.UnitPrice < 0 || input.UnitPrice > 9999999999.99m || decimal.Round(input.UnitPrice, 2) != input.UnitPrice)
            return ServiceResult<int>.Fail("Fiyat negatif olamaz ve en fazla iki ondalık içermelidir.", nameof(input.UnitPrice));

        if (input.CriticalStockThreshold < 0)
            return ServiceResult<int>.Fail("Kritik stok eşiği negatif olamaz.", nameof(input.CriticalStockThreshold));

        var part = id.HasValue
            ? await db.SpareParts.SingleOrDefaultAsync(part => part.Id == id.Value, ct)
            : new SparePart();
        if (part is null) return ServiceResult<int>.NotFound();

        part.PartCode = input.PartCode.Trim();
        part.Name = input.Name.Trim();
        part.UnitPrice = input.UnitPrice;
        part.CriticalStockThreshold = input.CriticalStockThreshold;
        part.IsActive = input.IsActive;

        if (!id.HasValue)
            db.SpareParts.Add(part);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<int>.Fail("Parça kaydı değişti. Güncel bilgileri açıp yeniden deneyin.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UQ_SpareParts_PartCode" })
        {
            return ServiceResult<int>.Fail("Bu parça kodu zaten kullanılıyor.", nameof(input.PartCode));
        }

        catch (Exception ex) when (TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out _))
        {
            TechnicalService.Infrastructure.DatabaseErrors.TryDescribe(ex, out var message);
            return ServiceResult<int>.Fail(message);
        }
        return ServiceResult<int>.Success(part.Id);
    }

    public async Task<ServiceResult> AddStockAsync(int id, StockEntryInput input, string userId, CancellationToken ct)
    {
        try
        {

            if (input.Quantity <= 0)
                return ServiceResult.Fail("Stok giriş miktarı pozitif olmalıdır.", nameof(input.Quantity));

            if (input.Note?.Length > 500)
                return ServiceResult.Fail("Not en fazla 500 karakter olabilir.", nameof(input.Note));

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            // Future part-usage operations must acquire the same part row lock.
            var lockedParts = await db.SpareParts.FromSqlInterpolated(
                $"SELECT *, xmin FROM \"SpareParts\" WHERE \"Id\" = {id} FOR UPDATE").ToListAsync(ct);
            var part = lockedParts.SingleOrDefault();

            if (part is null) return ServiceResult.NotFound();
            await db.Entry(part).ReloadAsync(ct);
            if (!part.IsActive) return ServiceResult.Fail("Pasif parçaya stok girişi yapılamaz.");
            if (input.Quantity > int.MaxValue - part.StockQuantity)
                return ServiceResult.Fail("Toplam stok miktarı izin verilen sınırı aşıyor.", nameof(input.Quantity));

            part.StockQuantity += input.Quantity;
            db.StockMovements.Add(new StockMovement
            {
                SparePartId = part.Id,
                MovementType = StockMovementType.StockIn,
                QuantityChange = input.Quantity,
                PerformedByUserId = userId,
                Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim(),
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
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

#pragma warning disable EF1002 // Test-only trigger DDL contains only database-generated integer IDs, never user input.
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TechnicalService.Data;
using TechnicalService.Models.Enums;
using TechnicalService.Services.ServiceOrders;
using Xunit;

[CollectionDefinition("postgres",DisableParallelization=true)]
public sealed class PostgresCollection : ICollectionFixture<DatabaseFixture> { }
public sealed class DatabaseFixture : IAsyncLifetime
{
    public IsolatedDatabase Database {get;}=new();
    public async Task InitializeAsync()
    {
        try {await Database.InitializeAsync(); await Database.RestrictAsync();}
        catch {await Database.DisposeAsync();throw;}
    }
    public Task DisposeAsync()=>Database.DisposeAsync().AsTask();
}
[Collection("postgres")]
public sealed class WorkflowTests(DatabaseFixture fixture)
{
    private IsolatedDatabase Database=>fixture.Database;
    [Fact]
    public async Task LastPart_HasExactlyOneWinner()
    {
        var part=await Database.Part(); var a=await Database.Order();var b=await Database.Order();
        var results=await Task.WhenAll(new[]{a,b}.Select(async id=>{await using var db=Database.Open();return await new ServiceOrderService(db).UsePartAsync(id,new(){SparePartId=part,Quantity=1},Database.Tech);}));
        Assert.Single(results,r=>r.Succeeded);
        await using var check=Database.Open();
        Assert.Equal(0,await check.SpareParts.Where(p=>p.Id==part).Select(p=>p.StockQuantity).SingleAsync());
        Assert.Equal(1,await check.PartUsages.CountAsync(p=>p.SparePartId==part));
        Assert.Equal(2,await check.StockMovements.CountAsync(p=>p.SparePartId==part));
    }
    [Fact]
    public async Task FailureDuringMovementInsert_RollsBackUsageAndStock()
    {
        var part=await Database.Part();var id=await Database.Order();
        await using var owner=Database.Open(false);
        await owner.Database.ExecuteSqlRawAsync($"""
            CREATE FUNCTION verify_fail_movement() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
            IF NEW."SparePartId"={part} THEN RAISE EXCEPTION 'Injected movement failure'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER verify_fail_movement BEFORE INSERT ON "StockMovements" FOR EACH ROW EXECUTE FUNCTION verify_fail_movement();
            """);
        try
        {
            await using var db=Database.Open();var result=await new ServiceOrderService(db).UsePartAsync(id,new(){SparePartId=part,Quantity=1},Database.Tech);
            Assert.False(result.Succeeded);
            Assert.Equal(1,await owner.SpareParts.Where(p=>p.Id==part).Select(p=>p.StockQuantity).SingleAsync());
            Assert.False(await owner.PartUsages.AnyAsync(p=>p.SparePartId==part));
            Assert.Equal(1,await owner.StockMovements.CountAsync(p=>p.SparePartId==part));
        }
        finally {await owner.Database.ExecuteSqlRawAsync("DROP TRIGGER verify_fail_movement ON \"StockMovements\"; DROP FUNCTION verify_fail_movement();");}
    }
    [Fact]
    public async Task FailureDuringCompletionHistory_RollsBackStatusAndDate()
    {
        var id=await Database.Order(labor:true);await using var owner=Database.Open(false);
        await owner.Database.ExecuteSqlRawAsync($"""
            CREATE FUNCTION verify_fail_history() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
            IF NEW."ServiceOrderId"={id} AND NEW."NewStatus"='Completed' THEN RAISE EXCEPTION 'Injected history failure'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER verify_fail_history BEFORE INSERT ON "ServiceStatusHistories" FOR EACH ROW EXECUTE FUNCTION verify_fail_history();
            """);
        try
        {
            await using var db=Database.Open();Assert.False((await new ServiceOrderService(db).CompleteAsync(id,Database.Tech)).Succeeded);
            var order=await owner.ServiceOrders.AsNoTracking().SingleAsync(o=>o.Id==id);
            Assert.Equal(ServiceStatus.Inspecting,order.Status);Assert.Null(order.CompletedAt);
            Assert.False(await owner.ServiceStatusHistories.AnyAsync(h=>h.ServiceOrderId==id && h.NewStatus==ServiceStatus.Completed));
        }
        finally {await owner.Database.ExecuteSqlRawAsync("DROP TRIGGER verify_fail_history ON \"ServiceStatusHistories\"; DROP FUNCTION verify_fail_history();");}
    }
    [Fact]
    public async Task CompletionRacesPartAndLabor_NoWritesAfterCompletion()
    {
        for(var iteration=0;iteration<5;iteration++)
        {
            var id=await Database.Order(labor:true);var part=await Database.Part();
            var results=await Task.WhenAll(Enumerable.Range(0,3).Select(async action=>
            {
                await using var db=Database.Open();var s=new ServiceOrderService(db);
                return action switch {0=>await s.CompleteAsync(id,Database.Tech),1=>await s.UsePartAsync(id,new(){SparePartId=part,Quantity=1},Database.Tech),_=>await s.AddOperationAsync(id,new(){OperationTypeId=1,Description="Concurrent labor",AppliedLaborPrice=5},Database.Tech)};
            }));
            Assert.True(results[0].Succeeded);await using var check=Database.Open();
            var order=await check.ServiceOrders.SingleAsync(o=>o.Id==id);
            Assert.False(await check.PartUsages.AnyAsync(p=>p.ServiceOrderId==id && p.UsedAt>order.CompletedAt));
            Assert.False(await check.ServiceOperations.AnyAsync(o=>o.ServiceOrderId==id && o.CreatedAt>order.CompletedAt));
            Assert.Single(await check.ServiceStatusHistories.Where(h=>h.ServiceOrderId==id && h.NewStatus==ServiceStatus.Completed).ToListAsync());
        }
    }
    [Fact]
    public async Task CompletionRequiresDiagnosisAndWork_AndCannotRepeat()
    {
        var id=await Database.Order(diagnosis:false);await using var db=Database.Open();var s=new ServiceOrderService(db);
        Assert.False((await s.CompleteAsync(id,Database.Tech)).Succeeded);
        await s.DiagnoseAsync(id,new(){Diagnosis="Diagnosis"},Database.Tech);
        Assert.False((await s.CompleteAsync(id,Database.Tech)).Succeeded);
        await s.AddOperationAsync(id,new(){OperationTypeId=1,Description="Labor",AppliedLaborPrice=25},Database.Tech);
        Assert.True((await s.CompleteAsync(id,Database.Tech)).Succeeded);
        Assert.False((await s.CompleteAsync(id,Database.Tech)).Succeeded);
        Assert.True((await s.DeliverAsync(id,Database.Admin)).Succeeded);
        Assert.False((await s.DeliverAsync(id,Database.Admin)).Succeeded);
    }
    [Fact]
    public async Task PricesAndDuration_AreBasedOnRecordedFacts()
    {
        var id=await Database.Order(labor:true);var part=await Database.Part();await using var db=Database.Open();var s=new ServiceOrderService(db);
        Assert.True((await s.UsePartAsync(id,new(){SparePartId=part,Quantity=1},Database.Tech)).Succeeded);
        await using(var owner=Database.Open(false))
        {
            await owner.SpareParts.Where(p=>p.Id==part).ExecuteUpdateAsync(p=>p.SetProperty(x=>x.UnitPrice,999m));
            await owner.OperationTypes.Where(p=>p.Id==1).ExecuteUpdateAsync(p=>p.SetProperty(x=>x.DefaultLaborPrice,999m));
        }
        var detail=await s.DetailAsync(id,Database.Tech);Assert.Equal(35m,detail!.Total);Assert.Null(detail.DurationHours);
        Assert.True((await s.CompleteAsync(id,Database.Tech)).Succeeded);
        var order=await db.ServiceOrders.AsNoTracking().SingleAsync(o=>o.Id==id);
        detail=await s.DetailAsync(id,Database.Tech);
        Assert.InRange(Math.Abs(detail!.DurationHours!.Value-(decimal)(order.CompletedAt!.Value-order.OpenedAt).TotalHours),0,0.000001m);
    }
    [Theory]
    [InlineData("UPDATE \"SpareParts\" SET \"StockQuantity\"=-1 WHERE \"Id\"={0}","23514")]
    [InlineData("UPDATE \"SpareParts\" SET \"UnitPrice\"=-1 WHERE \"Id\"={0}","23514")]
    [InlineData("UPDATE \"Devices\" SET \"CustomerId\"=2147483647 WHERE \"Id\"=1","23503")]
    public async Task DatabaseConstraints_RejectInvalidWrites(string sql,string expected)
    {
        var part=await Database.Part();await using var db=Database.Open();
        var ex=await Assert.ThrowsAsync<PostgresException>(()=>db.Database.ExecuteSqlRawAsync(sql.Replace("{0}",part.ToString())));
        Assert.Equal(expected,ex.SqlState);
    }
    [Fact]
    public async Task ForeignTechnicianCannotReadOrMutate_ClosedServiceRejectsChanges()
    {
        var id=await Database.Order(labor:true);var part=await Database.Part();await using var db=Database.Open();var s=new ServiceOrderService(db);
        var foreign=IsolatedDatabase.Actor("verify-other","Technician");
        Assert.Null(await s.DetailAsync(id,foreign));
        Assert.True((await s.DiagnoseAsync(id,new(){Diagnosis="intrusion"},foreign)).IsNotFound);
        Assert.True((await s.UsePartAsync(id,new(){SparePartId=part,Quantity=1},foreign)).IsNotFound);
        Assert.True((await s.CompleteAsync(id,foreign)).IsNotFound);
        Assert.True((await s.CompleteAsync(id,Database.Tech)).Succeeded);
        Assert.False((await s.AddOperationAsync(id,new(){OperationTypeId=1,Description="invalid"},Database.Tech)).Succeeded);
        Assert.False((await s.UsePartAsync(id,new(){SparePartId=part,Quantity=1},Database.Tech)).Succeeded);
    }
    [Fact]
    public async Task ReportRoleCannotReadRawCustomersOrWrite_OnlyMaskedValuesReturned()
    {
        await using var connection=new NpgsqlConnection(Database.Reporting);await connection.OpenAsync();
        foreach(var sql in new[]{"SELECT * FROM \"Customers\"","SELECT * FROM \"AspNetUsers\"","CREATE TABLE public.intrusion(id int)"})
        {
            var ex=await Assert.ThrowsAsync<PostgresException>(()=>IsolatedDatabase.Execute(connection,sql));Assert.Equal("42501",ex.SqlState);
        }
        await using var command=new NpgsqlCommand("SELECT \"MaskedPhone\",\"MaskedEmail\" FROM vw_masked_customers WHERE \"CustomerId\"=1",connection);
        await using var reader=await command.ExecuteReaderAsync();Assert.True(await reader.ReadAsync());
        Assert.Equal("*******2233",reader.GetString(0));Assert.Equal("t***@example.com",reader.GetString(1));
    }
    [Fact]
    public async Task DatabaseConstraintErrorsReturnServiceResults_NotRawExceptions()
    {
        await using var db=Database.Open();
        var result=await new ServiceOrderService(db).CreateAsync(new(){DeviceId=1,Complaint="Valid complaint"},"missing-user");
        Assert.False(result.Succeeded);Assert.Contains("İlişkili kayıt",result.ErrorMessage);
        Assert.False(await db.ServiceOrders.AnyAsync(o=>o.Complaint=="Valid complaint"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task NonPositivePartQuantityIsRejected(int quantity)
    {
        var id=await Database.Order();var part=await Database.Part();await using var db=Database.Open();
        Assert.False((await new ServiceOrderService(db).UsePartAsync(id,new(){SparePartId=part,Quantity=quantity},Database.Tech)).Succeeded);
        Assert.False(await db.PartUsages.AnyAsync(p=>p.SparePartId==part));
        Assert.Equal(1,await db.SpareParts.Where(p=>p.Id==part).Select(p=>p.StockQuantity).SingleAsync());
    }
    [Fact]
    public async Task DatabaseRejectsDuplicateNumbersAndReversedCompletionDates()
    {
        var first=await Database.Order();var second=await Database.Order();await using var db=Database.Open();
        var unique=await Assert.ThrowsAsync<PostgresException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"ServiceOrders\" SET \"ServiceNumber\"=(SELECT \"ServiceNumber\" FROM \"ServiceOrders\" WHERE \"Id\"={first}) WHERE \"Id\"={second}"));
        Assert.Equal("23505",unique.SqlState);
        var dates=await Assert.ThrowsAsync<PostgresException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"ServiceOrders\" SET \"Status\"='Completed', \"CompletedAt\"=\"OpenedAt\"-interval '1 day' WHERE \"Id\"={first}"));
        Assert.Equal("23514",dates.SqlState);
    }
    [Fact]
    public async Task ConcurrentDuplicateCompleteAndDeliver_OnlyOneHistoryEach()
    {
        var id=await Database.Order(labor:true);
        var completion=await Task.WhenAll(Enumerable.Range(0,2).Select(async _=>{await using var db=Database.Open();return await new ServiceOrderService(db).CompleteAsync(id,Database.Tech);}));
        Assert.Single(completion,r=>r.Succeeded);
        var delivery=await Task.WhenAll(Enumerable.Range(0,2).Select(async _=>{await using var db=Database.Open();return await new ServiceOrderService(db).DeliverAsync(id,Database.Admin);}));
        Assert.Single(delivery,r=>r.Succeeded);
        await using var check=Database.Open();
        Assert.Equal(1,await check.ServiceStatusHistories.CountAsync(h=>h.ServiceOrderId==id && h.NewStatus==ServiceStatus.Completed));
        Assert.Equal(1,await check.ServiceStatusHistories.CountAsync(h=>h.ServiceOrderId==id && h.NewStatus==ServiceStatus.Delivered));
    }
}

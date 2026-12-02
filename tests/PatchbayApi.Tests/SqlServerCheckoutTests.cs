using PatchbayApi.Data;
using PatchbayApi.Models;
using PatchbayApi.Services;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;
using Xunit;

namespace PatchbayApi.Tests;

/// <summary>Runs only when RUN_SQLSERVER_TESTS=1 (needs Docker); otherwise reported as skipped.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RUN_SQLSERVER_TESTS") != "1")
        {
            Skip = "Set RUN_SQLSERVER_TESTS=1 (and have Docker running) to run the SQL Server tests.";
        }
    }
}

/// <summary>
/// The same business rules as CheckoutServiceTests, against a real SQL Server 2022 container.
/// This checks that EF Core's SQL for the overlap and cap queries behaves on SQL Server, not
/// only on SQLite.
/// </summary>
public class SqlServerCheckoutTests : IAsyncLifetime
{
    private MsSqlContainer? _container;
    private AppDbContext? _db;
    private CheckoutService? _service;

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("RUN_SQLSERVER_TESTS") != "1") return;

        _container = new MsSqlBuilder().Build();
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_container.GetConnectionString())
            .Options;

        _db = new AppDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        _service = new CheckoutService(_db);
    }

    public async Task DisposeAsync()
    {
        if (_db is not null) await _db.DisposeAsync();
        if (_container is not null) await _container.DisposeAsync();
    }

    private async Task<(Equipment eq, Member m)> SeedOne(MemberRole role = MemberRole.Member)
    {
        var eq = new Equipment { Name = "Test Mic", Category = EquipmentCategory.Microphone };
        var m = new Member { Name = "Test Member", Role = role };
        _db!.Equipment.Add(eq);
        _db.Members.Add(m);
        await _db.SaveChangesAsync();
        return (eq, m);
    }

    [SqlServerFact]
    public async Task Overlapping_Window_IsRejected_OnSqlServer()
    {
        var (eq, m) = await SeedOne();
        var start = DateTime.UtcNow;
        await _service!.CreateCheckoutAsync(eq.Id, m.Id, start, start.AddHours(3));

        await Assert.ThrowsAsync<CheckoutConflictException>(() =>
            _service.CreateCheckoutAsync(eq.Id, m.Id, start.AddHours(1), start.AddHours(4)));
    }

    [SqlServerFact]
    public async Task BackToBack_Windows_AreAccepted_OnSqlServer()
    {
        var (eq, m) = await SeedOne();
        var start = DateTime.UtcNow;
        var firstEnd = start.AddHours(2);

        await _service!.CreateCheckoutAsync(eq.Id, m.Id, start, firstEnd);
        var second = await _service.CreateCheckoutAsync(eq.Id, m.Id, firstEnd, firstEnd.AddHours(2));

        Assert.NotNull(second);
    }

    [SqlServerFact]
    public async Task Availability_ReportsBookedItem_OnSqlServer()
    {
        var (eq, m) = await SeedOne();
        var start = DateTime.UtcNow.AddDays(1);
        await _service!.CreateCheckoutAsync(eq.Id, m.Id, start, start.AddHours(2));

        var result = await _service.GetAvailabilityAsync(start.AddMinutes(30), start.AddHours(1));

        Assert.False(result.Single(a => a.Equipment.Id == eq.Id).IsAvailable);
    }
}

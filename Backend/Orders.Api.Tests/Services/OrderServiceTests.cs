using Microsoft.EntityFrameworkCore;
using Orders.Api.Data;
using Orders.Api.Models;
using Orders.Api.Services;
using Xunit;

namespace Orders.Api.Tests;

public class OrderServiceTests
{
    // Fresh in-memory database per test
    private static OrdersDbContext NewDb() =>
        new(new DbContextOptionsBuilder<OrdersDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Order NewOrder(OrderStatus status) => new()
    {
        Status = status,
        Patient = new Patient { LastName = "A", FirstName = "B" },
        Provider = new Provider { HospitalCode = "H1" },
    };

    private static async Task<Guid> Seed(OrdersDbContext db, OrderStatus status)
    {
        var o = NewOrder(status);
        o.PatientId = o.Patient.Id;
        o.ProviderId = o.Provider.Id;
        o.Payment.OrderId = o.Id;
        o.Test.OrderId = o.Id;
        o.Consent.OrderId = o.Id;
        db.Orders.Add(o);
        await db.SaveChangesAsync();
        return o.Id;
    }

    [Fact]
    public async Task Create_ForcesPendingStatus()
    {
        var db = NewDb();
        var svc = new OrderService(db);
        var input = NewOrder(OrderStatus.Accessioned);   // caller tries to cheat

        var (created, _) = await svc.CreateAsync(input, "tester");

        Assert.NotNull(created);
        Assert.Equal(OrderStatus.Pending, created!.Status);
        Assert.Single(created.StatusHistory);
    }

    [Fact]
    public async Task Create_ReusesProviderWithSameHospitalCode()
    {
        var db = NewDb();
        var svc = new OrderService(db);

        await svc.CreateAsync(NewOrder(OrderStatus.Pending), "t");
        await svc.CreateAsync(NewOrder(OrderStatus.Pending), "t");

        Assert.Equal(1, await db.Providers.CountAsync());
    }
}
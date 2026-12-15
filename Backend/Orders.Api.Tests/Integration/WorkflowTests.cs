using Microsoft.EntityFrameworkCore;
using Orders.Api.Models;
using Orders.Api.Services;
using Xunit;

namespace Orders.Api.Tests.Integration;

[Collection("pg")]
public class WorkflowTests
{
    private readonly PostgresFixture _fx;
    public WorkflowTests(PostgresFixture fx) => _fx = fx;

    private OrderService Svc() => new(_fx.NewDb());

    private static Order NewOrder(string? accession = null) => new()
    {
        AccessionNumber = accession,
        Patient = new Patient { LastName = "Doe", FirstName = "Jane" },
        Provider = new Provider { HospitalCode = "H1" },
    };

    private async Task<string> CreateAsync(string? accession = null)
    {
        var (o, _) = await Svc().CreateAsync(NewOrder(accession), "tester");
        return o!.Id.ToString();
    }

    private async Task<OrderStatus> StatusOf(string id) =>
        (await _fx.NewDb().Orders.AsNoTracking().FirstAsync(o => o.Id == Guid.Parse(id))).Status;

    [Fact] // TC-16
    public async Task Verify_PendingOrder_BecomesVerified()
    {
        var id = await CreateAsync();

        Assert.True(await Svc().VerifyAsync(id, "tester"));
        Assert.Equal(OrderStatus.Verified, await StatusOf(id));
    }

    [Fact] // TC-23
    public async Task Verify_SecondTime_Fails()
    {
        var id = await CreateAsync();
        await Svc().VerifyAsync(id, "tester");

        Assert.False(await Svc().VerifyAsync(id, "tester"));
    }

    [Fact] // TC-19
    public async Task Accession_DuplicateNumber_IsRejected()
    {
        var number = "DUP-" + Guid.NewGuid();
        var first = await CreateAsync(number);
        await Svc().VerifyAsync(first, "t");
        Assert.True((await Svc().AccessionAsync(first, null, "t")).Ok);

        var second = await CreateAsync();
        await Svc().VerifyAsync(second, "t");
        var (ok, error) = await Svc().AccessionAsync(second, number, "t");

        Assert.False(ok);
        Assert.Equal("That accession number already exists.", error);
        Assert.Equal(OrderStatus.Verified, await StatusOf(second));
    }

    [Fact] // TC-20
    public async Task Cancel_PendingOrder_SavesReasonInHistory()
    {
        var id = await CreateAsync();

        Assert.True(await Svc().CancelAsync(id, "Duplicate order", "admin"));

        var db = _fx.NewDb();
        var history = await db.StatusHistory.Where(h => h.OrderId == Guid.Parse(id)).ToListAsync();
        Assert.Contains(history, h => h.Status == OrderStatus.Cancelled && h.Reason == "Duplicate order");
    }

    [Fact]
    public async Task Cancel_AccessionedOrder_IsRejected()
    {
        var id = await CreateAsync("ACN-" + Guid.NewGuid());
        await Svc().VerifyAsync(id, "t");
        await Svc().AccessionAsync(id, null, "t");

        Assert.False(await Svc().CancelAsync(id, "too late", "admin"));
        Assert.Equal(OrderStatus.Accessioned, await StatusOf(id));
    }

    [Fact] // TC-22
    public async Task Archive_PendingOrder_IsRejected()
    {
        var id = await CreateAsync();

        Assert.False(await Svc().ArchiveAsync(id, "admin"));
        Assert.Equal(OrderStatus.Pending, await StatusOf(id));
    }

    [Fact] // TC-14
    public async Task Update_WithStaleVersion_IsRejected()
    {
        var id = await CreateAsync();
        var input = NewOrder();
        input.Version = 99;     // not the current version

        Assert.False(await Svc().UpdateAsync(id, input, "tester"));
    }
}
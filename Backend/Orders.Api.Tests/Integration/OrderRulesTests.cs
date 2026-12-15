using Microsoft.EntityFrameworkCore;
using Orders.Api.Models;
using Orders.Api.Services;
using Xunit;

namespace Orders.Api.Tests.Integration;

[Collection("pg")]
public class OrderRulesTests
{
    private readonly PostgresFixture _fx;
    public OrderRulesTests(PostgresFixture fx) => _fx = fx;

    private OrderService Svc() => new(_fx.NewDb());

    // Unique text so tests sharing one database don't see each other's rows
    private static string Unique() => "Zz" + Guid.NewGuid().ToString("N");

    private static Order NewOrder(string? accession = null, string lastName = "Doe") => new()
    {
        AccessionNumber = accession,
        Patient = new Patient { LastName = lastName, FirstName = "Jane" },
        Provider = new Provider { HospitalCode = "H1" },
    };

    private async Task<string> CreateAsync(string? accession = null, string lastName = "Doe")
    {
        var (o, _) = await Svc().CreateAsync(NewOrder(accession, lastName), "tester");
        Assert.NotNull(o);
        return o!.Id.ToString();
    }

    private Task<Order> LoadAsync(string id) =>
        _fx.NewDb().Orders.Include(o => o.Patient).AsNoTracking()
            .FirstAsync(o => o.Id == Guid.Parse(id));

    // ---------- Create ----------

    [Fact]
    public async Task Create_DuplicateAccession_ReturnsError()
    {
        var number = "ACN-" + Guid.NewGuid();
        await CreateAsync(number);

        var (created, error) = await Svc().CreateAsync(NewOrder(number), "t");

        Assert.Null(created);
        Assert.Equal("That accession number already exists.", error);
    }

    [Fact]
    public async Task Create_DuplicateExternalId_ReturnsError()
    {
        var system = "SYS-" + Guid.NewGuid();
        var a = NewOrder(); a.SourceSystem = system; a.ExternalOrderId = "EXT-1";
        var b = NewOrder(); b.SourceSystem = system; b.ExternalOrderId = "EXT-1";

        var (first, _) = await Svc().CreateAsync(a, "t");
        var (second, error) = await Svc().CreateAsync(b, "t");

        Assert.NotNull(first);
        Assert.Null(second);
        Assert.Equal("An order with this external id was already submitted.", error);
    }

    [Fact]
    public async Task Create_ManyOrdersWithoutAccession_AreAllowed()
    {
        await CreateAsync();
        await CreateAsync();   // two NULL accession numbers must not collide
    }

    // ---------- Accession ----------

    [Fact]
    public async Task Accession_TypedNumber_Succeeds()
    {
        var id = await CreateAsync();
        await Svc().VerifyAsync(id, "t");
        var number = "ACN-" + Guid.NewGuid();

        var (ok, _) = await Svc().AccessionAsync(id, number, "t");

        Assert.True(ok);
        var o = await LoadAsync(id);
        Assert.Equal(OrderStatus.Accessioned, o.Status);
        Assert.Equal(number, o.AccessionNumber);
    }

    [Fact]
    public async Task Accession_WithoutAnyNumber_Fails()
    {
        var id = await CreateAsync();
        await Svc().VerifyAsync(id, "t");

        var (ok, error) = await Svc().AccessionAsync(id, null, "t");

        Assert.False(ok);
        Assert.Equal("Accession number is required.", error);
    }

    [Fact]
    public async Task Accession_PendingOrder_Fails()
    {
        var id = await CreateAsync();

        var (ok, _) = await Svc().AccessionAsync(id, "ACN-" + Guid.NewGuid(), "t");

        Assert.False(ok);
    }

    // ---------- Cancel / Archive ----------

    [Fact]
    public async Task Cancel_VerifiedOrder_Succeeds()
    {
        var id = await CreateAsync();
        await Svc().VerifyAsync(id, "t");

        Assert.True(await Svc().CancelAsync(id, "Wrong patient", "admin"));
        Assert.Equal(OrderStatus.Cancelled, (await LoadAsync(id)).Status);
    }

    [Fact]
    public async Task Archive_AccessionedOrder_Succeeds()
    {
        var id = await CreateAsync("ACN-" + Guid.NewGuid());
        await Svc().VerifyAsync(id, "t");
        await Svc().AccessionAsync(id, null, "t");

        Assert.True(await Svc().ArchiveAsync(id, "admin"));
        Assert.Equal(OrderStatus.Archived, (await LoadAsync(id)).Status);
    }

    [Fact]
    public async Task Archive_CancelledOrder_Succeeds()
    {
        var id = await CreateAsync();
        await Svc().CancelAsync(id, "dup", "admin");

        Assert.True(await Svc().ArchiveAsync(id, "admin"));
    }

    // ---------- Update ----------

    [Fact]
    public async Task Update_WithCurrentVersion_SavesAndBumpsVersion()
    {
        var id = await CreateAsync(lastName: "Before");
        var input = NewOrder(lastName: "After");
        input.Version = 1;

        Assert.True(await Svc().UpdateAsync(id, input, "tech"));

        var o = await LoadAsync(id);
        Assert.Equal("After", o.Patient.LastName);
        Assert.Equal(2, o.Version);
        Assert.Equal("tech", o.UpdatedBy);
    }

    [Fact]
    public async Task Update_AccessionedOrder_IsRejected()
    {
        var id = await CreateAsync("ACN-" + Guid.NewGuid());
        await Svc().VerifyAsync(id, "t");
        await Svc().AccessionAsync(id, null, "t");

        var input = NewOrder();
        input.Version = (await LoadAsync(id)).Version;   // correct version, wrong status

        Assert.False(await Svc().UpdateAsync(id, input, "tech"));
    }

    // ---------- Flag, notes, issues ----------

    [Fact]
    public async Task Flag_SetsAndClears()
    {
        var id = await CreateAsync();

        Assert.True(await Svc().SetFlagAsync(id, true, "Label unclear", "tech"));
        var flagged = await LoadAsync(id);
        Assert.True(flagged.IsFlagged);
        Assert.Equal("Label unclear", flagged.FlaggedReason);

        Assert.True(await Svc().SetFlagAsync(id, false, null, "tech"));
        var cleared = await LoadAsync(id);
        Assert.False(cleared.IsFlagged);
        Assert.Null(cleared.FlaggedReason);
    }

    [Fact]
    public async Task AddNote_SavesNoteWithAuthor()
    {
        var id = await CreateAsync();

        Assert.True(await Svc().AddNoteAsync(id, "Sample arrived late", "tech"));

        var notes = await _fx.NewDb().OrderNotes
            .Where(n => n.OrderId == Guid.Parse(id)).ToListAsync();
        var note = Assert.Single(notes);
        Assert.Equal("Sample arrived late", note.Text);
        Assert.Equal("tech", note.Author);
    }

    [Fact]
    public async Task AddNote_UnknownOrder_ReturnsFalse()
    {
        Assert.False(await Svc().AddNoteAsync(Guid.NewGuid().ToString(), "x", "tech"));
    }

    [Fact]
    public async Task Issue_AddThenResolve()
    {
        var id = await CreateAsync();
        var issue = new Issue { Type = "Sample", SubType = "Leaking", Comments = "tube cracked" };

        Assert.True(await Svc().AddIssueAsync(id, issue, "tech"));

        var saved = await _fx.NewDb().Issues.SingleAsync(i => i.OrderId == Guid.Parse(id));
        Assert.False(saved.IsResolved);
        Assert.Equal("tech", saved.CreatedBy);

        Assert.True(await Svc().ResolveIssueAsync(id, saved.Id.ToString()));
        var resolved = await _fx.NewDb().Issues.SingleAsync(i => i.Id == saved.Id);
        Assert.True(resolved.IsResolved);
    }

    [Fact]
    public async Task Issue_ResolveWithWrongOrderId_ReturnsFalse()
    {
        var id = await CreateAsync();
        await Svc().AddIssueAsync(id, new Issue { Type = "Sample", SubType = "Leaking" }, "tech");
        var saved = await _fx.NewDb().Issues.SingleAsync(i => i.OrderId == Guid.Parse(id));

        Assert.False(await Svc().ResolveIssueAsync(Guid.NewGuid().ToString(), saved.Id.ToString()));
    }

    // ---------- List: filters, search, paging, soft delete ----------

    [Fact]
    public async Task GetPaged_Search_IsCaseInsensitive()
    {
        var name = Unique();
        await CreateAsync(lastName: name);

        var (items, total) = await Svc().GetPagedAsync(null, null, name.ToUpper(), 1, 10);

        Assert.Equal(1, total);
        Assert.Single(items);
    }

    [Fact]
    public async Task GetPaged_FiltersByStatus()
    {
        var name = Unique();
        var id = await CreateAsync(lastName: name);
        await Svc().VerifyAsync(id, "t");

        var (_, verified) = await Svc().GetPagedAsync(OrderStatus.Verified, null, name, 1, 10);
        var (_, pending) = await Svc().GetPagedAsync(OrderStatus.Pending, null, name, 1, 10);

        Assert.Equal(1, verified);
        Assert.Equal(0, pending);
    }

    [Fact]
    public async Task GetPaged_FiltersByType()
    {
        var name = Unique();
        var digital = NewOrder(lastName: name);
        digital.OrderType = OrderType.Digital;
        await Svc().CreateAsync(digital, "t");

        var (_, manual) = await Svc().GetPagedAsync(null, OrderType.Manual, name, 1, 10);
        var (_, dig) = await Svc().GetPagedAsync(null, OrderType.Digital, name, 1, 10);

        Assert.Equal(0, manual);
        Assert.Equal(1, dig);
    }

    [Fact]
    public async Task GetPaged_PagesCorrectly()
    {
        var name = Unique();
        for (var i = 0; i < 3; i++) await CreateAsync(lastName: name);

        var (page1, total) = await Svc().GetPagedAsync(null, null, name, 1, 2);
        var (page2, _) = await Svc().GetPagedAsync(null, null, name, 2, 2);

        Assert.Equal(3, total);
        Assert.Equal(2, page1.Count);
        Assert.Single(page2);
    }

    [Fact]
    public async Task SoftDelete_HidesOrderFromReadsAndList()
    {
        var name = Unique();
        var id = await CreateAsync(lastName: name);

        Assert.True(await Svc().SoftDeleteAsync(id));

        Assert.Null(await Svc().GetByIdAsync(id));
        var (_, total) = await Svc().GetPagedAsync(null, null, name, 1, 10);
        Assert.Equal(0, total);
    }
}
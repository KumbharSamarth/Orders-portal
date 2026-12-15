using Microsoft.EntityFrameworkCore;
using Npgsql;
using Orders.Api.Data;
using Orders.Api.Models;

namespace Orders.Api.Services;

public class OrderService
{
    private readonly OrdersDbContext _db;
    public OrderService(OrdersDbContext db) => _db = db;

    // ---------- Reads ----------

    public async Task<(List<Order> Items, long Total)> GetPagedAsync(
        OrderStatus? status, OrderType? type, string? search, int page, int pageSize)
    {
        var q = _db.Orders.AsNoTracking();

        if (status.HasValue) q = q.Where(o => o.Status == status.Value);
        if (type.HasValue) q = q.Where(o => o.OrderType == type.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = $"%{search.Trim()}%";
            q = q.Where(o =>
                EF.Functions.ILike(o.Patient.LastName, s) ||
                EF.Functions.ILike(o.Patient.FirstName, s) ||
                (o.AccessionNumber != null && EF.Functions.ILike(o.AccessionNumber, s)) ||
                (o.MedicalRefNumber != null && EF.Functions.ILike(o.MedicalRefNumber, s)));
        }

        var total = await q.LongCountAsync();
        var items = await q
            .Include(o => o.Patient)
            .Include(o => o.Provider)
            .Include(o => o.Payment)
            .Include(o => o.Test)
            .Include(o => o.Notes)
            .OrderByDescending(o => o.OrderedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .AsSplitQuery()
            .ToListAsync();

        return (items, total);
    }

    public async Task<Order?> GetByIdAsync(string id)
    {
        if (!Guid.TryParse(id, out var guid)) return null;
        return await FullOrders().FirstOrDefaultAsync(o => o.Id == guid);
    }

    private IQueryable<Order> FullOrders() => _db.Orders
        .Include(o => o.Patient)
        .Include(o => o.Provider)
        .Include(o => o.Payment)
        .Include(o => o.Test).ThenInclude(t => t.Tests)
        .Include(o => o.Test).ThenInclude(t => t.Icd10Codes)
        .Include(o => o.Consent)
        .Include(o => o.Notes)
        .Include(o => o.StatusHistory)
        .Include(o => o.Issues)
        .Include(o => o.Documents)
        .AsSplitQuery();

    // ---------- Create ----------

    public async Task<(Order? Order, string? Error)> CreateAsync(Order order, string? user)
    {
        order.Id = Guid.NewGuid();
        order.Status = OrderStatus.Pending;
        order.Version = 1;
        order.IsDeleted = false;
        order.CreatedBy = user;
        order.CreatedAt = DateTime.UtcNow;
        order.OrderedDate = DateTime.UtcNow;

        // Reuse provider if the hospital code already exists
        var code = order.Provider.HospitalCode;
        var existing = await _db.Providers.FirstOrDefaultAsync(p => p.HospitalCode == code);
        if (existing is not null)
        {
            order.Provider = existing;
            order.ProviderId = existing.Id;
        }
        else
        {
            order.ProviderId = order.Provider.Id;
        }
        order.PatientId = order.Patient.Id;

        order.Payment.OrderId = order.Id;
        order.Test.OrderId = order.Id;
        order.Consent.OrderId = order.Id;
        foreach (var t in order.Test.Tests) t.OrderId = order.Id;
        foreach (var c in order.Test.Icd10Codes) c.OrderId = order.Id;
        order.StatusHistory.Add(new StatusChange
        {
            OrderId = order.Id, Status = OrderStatus.Pending, ChangedBy = user
        });

        foreach (var i in order.Issues)
        {
            i.Id = Guid.NewGuid();
            i.OrderId = order.Id;
            i.IsResolved = false;
            i.CreatedBy = user;
            i.CreatedAt = DateTime.UtcNow;
        }

        _db.Orders.Add(order);
        try
        {
            await _db.SaveChangesAsync();
            return (order, null);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            var constraint = (ex.InnerException as PostgresException)?.ConstraintName ?? "";
            return (null, constraint.Contains("ExternalOrderId")
                ? "An order with this external id was already submitted."
                : "That accession number already exists.");
        }
    }

    // ---------- Update (editable fields only, with version check) ----------

    public async Task<bool> UpdateAsync(string id, Order input, string? user)
    {
        if (!Guid.TryParse(id, out var guid)) return false;

        var order = await _db.Orders
            .Include(o => o.Patient).Include(o => o.Provider)
            .Include(o => o.Payment).Include(o => o.Test)
            .FirstOrDefaultAsync(o => o.Id == guid);

        if (order is null || order.Version != input.Version) return false;
        if (order.Status is not (OrderStatus.Pending or OrderStatus.Verified)) return false;

        order.AccessionNumber = input.AccessionNumber;
        order.MedicalRefNumber = input.MedicalRefNumber;
        order.PatientFamilyNumber = input.PatientFamilyNumber;
        order.CollectionDate = input.CollectionDate;

        var p = order.Patient; var ip = input.Patient;
        p.LastName = ip.LastName; p.FirstName = ip.FirstName; p.MiddleName = ip.MiddleName;
        p.BirthDate = ip.BirthDate; p.Gender = ip.Gender; p.Ethnicity = ip.Ethnicity;
        p.Phone = ip.Phone; p.Email = ip.Email;

        // Provider is shared between orders: find or create by hospital code
        var code = input.Provider.HospitalCode;
        var prov = await _db.Providers.FirstOrDefaultAsync(x => x.HospitalCode == code);
        if (prov is null)
        {
            prov = new Provider
            {
                HospitalCode = code,
                ProviderName = input.Provider.ProviderName,
                NpiNumber = input.Provider.NpiNumber,
            };
            _db.Providers.Add(prov);
        }
        order.Provider = prov;
        order.ProviderId = prov.Id;

        var pay = order.Payment; var ipay = input.Payment;
        pay.Method = ipay.Method; pay.InsuranceCompany = ipay.InsuranceCompany;
        pay.PolicyNumber = ipay.PolicyNumber;

        var t = order.Test; var it = input.Test;
        t.TestCode = it.TestCode; t.SampleType = it.SampleType; t.Priority = it.Priority;

        order.Version++;
        order.UpdatedBy = user;
        order.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex)) { return false; }
        catch (DbUpdateConcurrencyException) { return false; }
    }

    // ---------- Status actions ----------

    private async Task<bool> ChangeStatusAsync(
        string id, OrderStatus[] allowedFrom, OrderStatus to, string? user, string? reason = null)
    {
        if (!Guid.TryParse(id, out var guid)) return false;

        await using var tx = await _db.Database.BeginTransactionAsync();
        var now = DateTime.UtcNow;

        var rows = await _db.Orders
            .Where(o => o.Id == guid && allowedFrom.Contains(o.Status))
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, to)
                .SetProperty(o => o.Version, o => o.Version + 1)
                .SetProperty(o => o.UpdatedBy, user)
                .SetProperty(o => o.UpdatedAt, now));

        if (rows == 0) return false;

        _db.StatusHistory.Add(new StatusChange
        {
            OrderId = guid, Status = to, ChangedBy = user, Reason = reason, ChangedAt = now
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }

    public Task<bool> VerifyAsync(string id, string? user) =>
        ChangeStatusAsync(id, new[] { OrderStatus.Pending }, OrderStatus.Verified, user);

    public Task<bool> CancelAsync(string id, string reason, string? user) =>
        ChangeStatusAsync(id, new[] { OrderStatus.Pending, OrderStatus.Verified },
            OrderStatus.Cancelled, user, reason);

    public Task<bool> ArchiveAsync(string id, string? user) =>
        ChangeStatusAsync(id, new[] { OrderStatus.Accessioned, OrderStatus.Cancelled },
            OrderStatus.Archived, user);

    public async Task<(bool Ok, string? Error)> AccessionAsync(
        string id, string? accessionNumber, string? user)
    {
        if (!Guid.TryParse(id, out var guid)) return (false, "Order not found or not verified.");

        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == guid);
        if (order is null || order.Status != OrderStatus.Verified)
            return (false, "Order not found or not verified.");

        var number = order.AccessionNumber ?? accessionNumber?.Trim();
        if (string.IsNullOrWhiteSpace(number))
            return (false, "Accession number is required.");

        order.AccessionNumber = number;
        order.Status = OrderStatus.Accessioned;
        order.Version++;
        order.UpdatedBy = user;
        order.UpdatedAt = DateTime.UtcNow;
        _db.StatusHistory.Add(new StatusChange
        {
            OrderId = guid, Status = OrderStatus.Accessioned, ChangedBy = user
        });

        try
        {
            await _db.SaveChangesAsync();
            return (true, null);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return (false, "That accession number already exists.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return (false, "Order was changed by someone else.");
        }
    }

    // ---------- Flag, notes, delete ----------

    public async Task<bool> SetFlagAsync(string id, bool flagged, string? reason, string? user)
    {
        if (!Guid.TryParse(id, out var guid)) return false;
        var now = DateTime.UtcNow;
        var rows = await _db.Orders.Where(o => o.Id == guid).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.IsFlagged, flagged)
            .SetProperty(o => o.FlaggedReason, flagged ? reason : null)
            .SetProperty(o => o.FlaggedBy, flagged ? user : null)
            .SetProperty(o => o.Version, o => o.Version + 1)
            .SetProperty(o => o.UpdatedBy, user)
            .SetProperty(o => o.UpdatedAt, now));
        return rows == 1;
    }

    public async Task<bool> AddNoteAsync(string id, string text, string? user)
    {
        if (!Guid.TryParse(id, out var guid)) return false;
        if (!await _db.Orders.AnyAsync(o => o.Id == guid)) return false;

        _db.OrderNotes.Add(new OrderNote { OrderId = guid, Text = text, Author = user });
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SoftDeleteAsync(string id)
    {
        if (!Guid.TryParse(id, out var guid)) return false;
        var rows = await _db.Orders.Where(o => o.Id == guid)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.IsDeleted, true));
        return rows == 1;
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: "23505" };


    //Issues
    public async Task<bool> AddIssueAsync(string id, Issue issue, string? user)
    {
        if (!Guid.TryParse(id, out var guid)) return false;
        if (!await _db.Orders.AnyAsync(o => o.Id == guid)) return false;

        issue.Id = Guid.NewGuid();
        issue.OrderId = guid;
        issue.IsResolved = false;
        issue.CreatedBy = user;
        issue.CreatedAt = DateTime.UtcNow;
        _db.Issues.Add(issue);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ResolveIssueAsync(string id, string issueId)
    {
        if (!Guid.TryParse(id, out var oid) || !Guid.TryParse(issueId, out var iid)) return false;
        var rows = await _db.Issues
            .Where(i => i.Id == iid && i.OrderId == oid)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.IsResolved, true));
        return rows == 1;
    }
}
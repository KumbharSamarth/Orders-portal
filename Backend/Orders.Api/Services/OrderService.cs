using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Orders.Api.Models;

namespace Orders.Api.Services;

public class OrderService
{
    private readonly IMongoCollection<Order> _orders;

    // DI gives us the settings from appsettings.json (IOptions)
    public OrderService(IOptions<MongoDbSettings> options)
    {
        var client = new MongoClient(options.Value.ConnectionString); // connect to server
        var db = client.GetDatabase(options.Value.DatabaseName);      // pick database
        _orders = db.GetCollection<Order>("orders");                  // pick collection (like a table)
        CreateIndexes();
    }

    private void CreateIndexes()
    {
        var keys = Builders<Order>.IndexKeys;
        _orders.Indexes.CreateMany(new[]
        {
            // No two orders can share an accession number
            new CreateIndexModel<Order>(keys.Ascending(o => o.AccessionNumber),
                new CreateIndexOptions { Unique = true, Sparse = true }),

            // Speeds up the list pages (filter by status/type, newest first)
            new CreateIndexModel<Order>(keys
                .Ascending(o => o.Status)
                .Ascending(o => o.OrderType)
                .Descending(o => o.OrderedDate)),

            // Speeds up search
            new CreateIndexModel<Order>(keys.Ascending("Patient.LastName")),
            new CreateIndexModel<Order>(keys.Ascending(o => o.MedicalRefNumber)),
        });
    }

    // Returns one page of orders + the total count
    public async Task<(List<Order> Items, long Total)> GetPagedAsync(
        OrderStatus? status, OrderType? type, string? search, int page, int pageSize)
    {
        var fb = Builders<Order>.Filter;
        var filter = fb.Eq(o => o.IsDeleted, false);   // hide soft-deleted

        if (status.HasValue) filter &= fb.Eq(o => o.Status, status.Value);
        if (type.HasValue)   filter &= fb.Eq(o => o.OrderType, type.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            // Escape so user input can't act as a regex pattern; "i" = case-insensitive
            var rx = new BsonRegularExpression(Regex.Escape(search.Trim()), "i");
            filter &= fb.Or(
                fb.Regex("Patient.LastName", rx),
                fb.Regex("Patient.FirstName", rx),
                fb.Regex(o => o.AccessionNumber, rx),
                fb.Regex(o => o.MedicalRefNumber, rx));
        }

        var total = await _orders.CountDocumentsAsync(filter);
        var items = await _orders.Find(filter)
            .SortByDescending(o => o.OrderedDate)
            .Skip((page - 1) * pageSize)   // skip previous pages
            .Limit(pageSize)               // take one page
            .ToListAsync();

        return (items, total);
    }

    public async Task<Order?> GetByIdAsync(string id) =>
        await _orders.Find(o => o.Id == id && !o.IsDeleted).FirstOrDefaultAsync();

    public async Task<Order> CreateAsync(Order order, string? user)
    {
        order.Id = null;                       // let Mongo generate it
        order.Status = OrderStatus.Pending;   // new orders always start Pending
        order.Version = 1;
        order.IsDeleted = false;
        order.CreatedBy = user;
        order.CreatedAt = DateTime.UtcNow;
        order.StatusHistory.Add(new StatusChange { Status = order.Status, ChangedBy = user });
        await _orders.InsertOneAsync(order);   // Id gets filled in after insert
        return order;
    }

    // Optimistic concurrency: only updates if the Version still matches
    public async Task<bool> UpdateAsync(string id, Order order, string? user)
    {
        var ub = Builders<Order>.Update;
        var changes = Audit(user);   // version +1, UpdatedBy, UpdatedAt

        // Only the editable fields. Status, notes and history are never touched.
        changes.Add(order.AccessionNumber is null
            ? ub.Unset(o => o.AccessionNumber)          // keep the sparse index happy
            : ub.Set(o => o.AccessionNumber, order.AccessionNumber));
        changes.Add(ub.Set(o => o.MedicalRefNumber, order.MedicalRefNumber));
        changes.Add(ub.Set(o => o.PatientFamilyNumber, order.PatientFamilyNumber));
        changes.Add(ub.Set(o => o.Patient, order.Patient));
        changes.Add(ub.Set(o => o.Provider, order.Provider));
        changes.Add(ub.Set(o => o.Payment, order.Payment));
        changes.Add(ub.Set(o => o.Test, order.Test));
        changes.Add(ub.Set(o => o.CollectionDate, order.CollectionDate));

        try
        {
            var result = await _orders.UpdateOneAsync(
                o => o.Id == id
                && o.Version == order.Version                                   // concurrency check
                && (o.Status == OrderStatus.Pending || o.Status == OrderStatus.Verified)
                && !o.IsDeleted,
                ub.Combine(changes));
            return result.ModifiedCount == 1;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<bool> SoftDeleteAsync(string id)
    {
        var update = Builders<Order>.Update.Set(o => o.IsDeleted, true);
        var result = await _orders.UpdateOneAsync(o => o.Id == id, update);
        return result.ModifiedCount == 1;
    }

    private static List<UpdateDefinition<Order>> Audit(string? user)
    {
        var ub = Builders<Order>.Update;
        return new()
        {
            ub.Inc(o => o.Version, 1),
            ub.Set(o => o.UpdatedBy, user),
            ub.Set(o => o.UpdatedAt, DateTime.UtcNow),
        };
    }

    public async Task<bool> VerifyAsync(string id, string? user)
    {
        var ub = Builders<Order>.Update;
        var changes = Audit(user);
        changes.Add(ub.Set(o => o.Status, OrderStatus.Verified));
        changes.Add(ub.Push(o => o.StatusHistory,
            new StatusChange { Status = OrderStatus.Verified, ChangedBy = user }));

        // Filter includes Status == Pending, so only pending orders can be verified
        var result = await _orders.UpdateOneAsync(
            o => o.Id == id && o.Status == OrderStatus.Pending && !o.IsDeleted,
            ub.Combine(changes));
        return result.ModifiedCount == 1;
    }

    public async Task<bool> SetFlagAsync(string id, bool flagged, string? reason, string? user)
    {
        var ub = Builders<Order>.Update;
        var changes = Audit(user);
        changes.Add(ub.Set(o => o.IsFlagged, flagged));
        changes.Add(ub.Set(o => o.FlaggedReason, flagged ? reason : null));
        changes.Add(ub.Set(o => o.FlaggedBy, flagged ? user : null));

        var result = await _orders.UpdateOneAsync(
            o => o.Id == id && !o.IsDeleted, ub.Combine(changes));
        return result.ModifiedCount == 1;
    }

    public async Task<bool> AddNoteAsync(string id, string text, string? user)
    {
        var ub = Builders<Order>.Update;
        var changes = Audit(user);
        changes.Add(ub.Push(o => o.Notes, new OrderNote { Text = text, Author = user }));

        var result = await _orders.UpdateOneAsync(
            o => o.Id == id && !o.IsDeleted, ub.Combine(changes));
        return result.ModifiedCount == 1;
    }

    public async Task<(bool Ok, string? Error)> AccessionAsync(string id, string? accessionNumber, string? user)
    {
        var order = await GetByIdAsync(id);
        if (order is null || order.Status != OrderStatus.Verified)
            return (false, "Order not found or not verified.");

        // Use the existing accession number, otherwise the one the user typed
        var number = order.AccessionNumber ?? accessionNumber?.Trim();
        if (string.IsNullOrWhiteSpace(number))
            return (false, "Accession number is required.");

        var ub = Builders<Order>.Update;
        var changes = Audit(user);
        changes.Add(ub.Set(o => o.Status, OrderStatus.Accessioned));
        changes.Add(ub.Set(o => o.AccessionNumber, number));
        changes.Add(ub.Push(o => o.StatusHistory,
            new StatusChange { Status = OrderStatus.Accessioned, ChangedBy = user }));

        try
        {
            var result = await _orders.UpdateOneAsync(
                o => o.Id == id && o.Status == OrderStatus.Verified && !o.IsDeleted,
                ub.Combine(changes));
            return result.ModifiedCount == 1 ? (true, null) : (false, "Order was changed by someone else.");
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return (false, "That accession number already exists.");
        }
    }

    public async Task<bool> CancelAsync(string id, string reason, string? user)
    {
        var fb = Builders<Order>.Filter;
        var ub = Builders<Order>.Update;

        var changes = Audit(user);
        changes.Add(ub.Set(o => o.Status, OrderStatus.Cancelled));
        changes.Add(ub.Push(o => o.StatusHistory,
            new StatusChange { Status = OrderStatus.Cancelled, ChangedBy = user, Reason = reason }));

        // Only Pending or Verified orders can be cancelled
        var filter = fb.Eq(o => o.Id, id)
                & fb.In(o => o.Status, new[] { OrderStatus.Pending, OrderStatus.Verified })
                & fb.Eq(o => o.IsDeleted, false);

        var result = await _orders.UpdateOneAsync(filter, ub.Combine(changes));
        return result.ModifiedCount == 1;
    }

    public async Task<bool> ArchiveAsync(string id, string? user)
    {
        var fb = Builders<Order>.Filter;
        var ub = Builders<Order>.Update;

        var changes = Audit(user);
        changes.Add(ub.Set(o => o.Status, OrderStatus.Archived));
        changes.Add(ub.Push(o => o.StatusHistory,
            new StatusChange { Status = OrderStatus.Archived, ChangedBy = user }));

        // Only Accessioned or Cancelled orders can be archived
        var filter = fb.Eq(o => o.Id, id)
                & fb.In(o => o.Status, new[] { OrderStatus.Accessioned, OrderStatus.Cancelled })
                & fb.Eq(o => o.IsDeleted, false);

        var result = await _orders.UpdateOneAsync(filter, ub.Combine(changes));
        return result.ModifiedCount == 1;
    }
}
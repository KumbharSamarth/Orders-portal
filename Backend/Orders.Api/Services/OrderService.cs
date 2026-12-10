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
        order.CreatedBy = user;
        order.CreatedAt = DateTime.UtcNow;
        order.StatusHistory.Add(new StatusChange { Status = order.Status, ChangedBy = user });
        await _orders.InsertOneAsync(order);   // Id gets filled in after insert
        return order;
    }

    // Optimistic concurrency: only updates if the Version still matches
    public async Task<bool> UpdateAsync(string id, Order order, string? user)
    {
        var expectedVersion = order.Version;
        order.Id = id;
        order.Version = expectedVersion + 1;
        order.UpdatedBy = user;
        order.UpdatedAt = DateTime.UtcNow;

        var result = await _orders.ReplaceOneAsync(
            o => o.Id == id && o.Version == expectedVersion && !o.IsDeleted, order);
        return result.ModifiedCount == 1;      // false = not found or someone else edited it
    }

    public async Task<bool> SoftDeleteAsync(string id)
    {
        var update = Builders<Order>.Update.Set(o => o.IsDeleted, true);
        var result = await _orders.UpdateOneAsync(o => o.Id == id, update);
        return result.ModifiedCount == 1;
    }
}
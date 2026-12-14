using Microsoft.EntityFrameworkCore;
using Orders.Api.Data;
using Orders.Api.Models;

namespace Orders.Api.Services;

public class DocumentService
{
    private static readonly HashSet<string> AllowedTypes = new()
        { "application/pdf", "image/png", "image/jpeg" };

    private readonly OrdersDbContext _db;
    private readonly string _root;
    private readonly long _maxBytes;

    public DocumentService(OrdersDbContext db, IConfiguration config, IWebHostEnvironment env)
    {
        _db = db;
        _root = Path.Combine(env.ContentRootPath, config["Storage:Path"] ?? "uploads");
        _maxBytes = (config.GetValue<long?>("Storage:MaxFileMb") ?? 10) * 1024 * 1024;
        Directory.CreateDirectory(_root);
    }

    public async Task<(OrderDocument? Doc, string? Error)> UploadAsync(
        Guid orderId, IFormFile file, string type, string? user)
    {
        if (!await _db.Orders.AnyAsync(o => o.Id == orderId)) return (null, "Order not found.");
        if (file.Length == 0) return (null, "File is empty.");
        if (file.Length > _maxBytes) return (null, "File is too large.");
        if (!AllowedTypes.Contains(file.ContentType)) return (null, "Only PDF, PNG or JPG allowed.");

        // Never trust the client's file name: store under a random name
        var ext = Path.GetExtension(file.FileName);
        var storedName = $"{Guid.NewGuid()}{ext}";
        var folder = Path.Combine(_root, orderId.ToString());
        Directory.CreateDirectory(folder);

        await using (var fs = File.Create(Path.Combine(folder, storedName)))
            await file.CopyToAsync(fs);

        var doc = new OrderDocument
        {
            OrderId = orderId,
            Type = type,
            FileName = Path.GetFileName(file.FileName),
            ContentType = file.ContentType,
            SizeBytes = file.Length,
            StoragePath = Path.Combine(orderId.ToString(), storedName),
            UploadedBy = user,
        };
        _db.OrderDocuments.Add(doc);
        await _db.SaveChangesAsync();
        return (doc, null);
    }

    public async Task<(OrderDocument Doc, string FullPath)?> GetAsync(Guid orderId, Guid docId)
    {
        var doc = await _db.OrderDocuments
            .FirstOrDefaultAsync(d => d.Id == docId && d.OrderId == orderId);
        if (doc is null) return null;
        var full = Path.GetFullPath(Path.Combine(_root, doc.StoragePath));
        // Block path traversal
        if (!full.StartsWith(Path.GetFullPath(_root)) || !File.Exists(full)) return null;
        return (doc, full);
    }

    public async Task<bool> DeleteAsync(Guid orderId, Guid docId)
    {
        var found = await GetAsync(orderId, docId);
        if (found is null) return false;
        File.Delete(found.Value.FullPath);
        _db.OrderDocuments.Remove(found.Value.Doc);
        await _db.SaveChangesAsync();
        return true;
    }
}
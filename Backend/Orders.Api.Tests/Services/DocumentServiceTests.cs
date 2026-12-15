using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Orders.Api.Data;
using Orders.Api.Models;
using Orders.Api.Services;
using Xunit;

namespace Orders.Api.Tests.Services;

public class DocumentServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "orders-tests-" + Guid.NewGuid());
    private readonly OrdersDbContext _db = new(
        new DbContextOptionsBuilder<OrdersDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    // Minimal stand-in for the web host (the service only reads ContentRootPath)
    private class FakeEnv : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Testing";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    private DocumentService Svc(int maxMb = 1)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Storage:Path"] = _root,                 // absolute path overrides the content root
            ["Storage:MaxFileMb"] = maxMb.ToString(),
        }).Build();
        return new DocumentService(_db, config, new FakeEnv());
    }

    private async Task<Guid> SeedOrder()
    {
        var o = new Order
        {
            Patient = new Patient { LastName = "A", FirstName = "B" },
            Provider = new Provider { HospitalCode = "H1" },
        };
        o.PatientId = o.Patient.Id;
        o.ProviderId = o.Provider.Id;
        o.Payment.OrderId = o.Id;
        o.Test.OrderId = o.Id;
        o.Consent.OrderId = o.Id;
        _db.Orders.Add(o);
        await _db.SaveChangesAsync();
        return o.Id;
    }

    private static IFormFile MakeFile(string name, string type, int size) =>
        new FormFile(new MemoryStream(new byte[size]), 0, size, "file", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = type,
        };

    public void Dispose()
    {
        _db.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [Fact]
    public async Task Upload_ValidPdf_SavesFileAndMetadata()
    {
        var orderId = await SeedOrder();

        var (doc, error) = await Svc().UploadAsync(orderId, MakeFile("req.pdf", "application/pdf", 100), "Requisition", "tech");

        Assert.Null(error);
        Assert.NotNull(doc);
        Assert.Equal("req.pdf", doc!.FileName);
        Assert.Equal(100, doc.SizeBytes);
        Assert.True(System.IO.File.Exists(Path.Combine(_root, doc.StoragePath)));
        Assert.Equal(1, await _db.OrderDocuments.CountAsync());
    }

    [Fact]
    public async Task Upload_WrongContentType_IsRejected()
    {
        var orderId = await SeedOrder();

        var (doc, error) = await Svc().UploadAsync(orderId, MakeFile("a.txt", "text/plain", 10), "Other", "tech");

        Assert.Null(doc);
        Assert.Equal("Only PDF, PNG or JPG allowed.", error);
    }

    [Fact]
    public async Task Upload_TooLarge_IsRejected()
    {
        var orderId = await SeedOrder();
        var tooBig = 1024 * 1024 + 1;   // limit is 1 MB in these tests

        var (doc, error) = await Svc(maxMb: 1).UploadAsync(orderId, MakeFile("big.pdf", "application/pdf", tooBig), "Other", "tech");

        Assert.Null(doc);
        Assert.Equal("File is too large.", error);
    }

    [Fact]
    public async Task Upload_EmptyFile_IsRejected()
    {
        var orderId = await SeedOrder();

        var (_, error) = await Svc().UploadAsync(orderId, MakeFile("e.pdf", "application/pdf", 0), "Other", "tech");

        Assert.Equal("File is empty.", error);
    }

    [Fact]
    public async Task Upload_UnknownOrder_IsRejected()
    {
        var (doc, error) = await Svc().UploadAsync(Guid.NewGuid(), MakeFile("a.pdf", "application/pdf", 10), "Other", "tech");

        Assert.Null(doc);
        Assert.Equal("Order not found.", error);
    }

    [Fact]
    public async Task Upload_MaliciousFileName_StaysInsideUploadFolder()
    {
        var orderId = await SeedOrder();

        var (doc, _) = await Svc().UploadAsync(orderId, MakeFile("../../evil.pdf", "application/pdf", 10), "Other", "tech");

        Assert.Equal("evil.pdf", doc!.FileName);   // only the bare name is kept as metadata
        var full = Path.GetFullPath(Path.Combine(_root, doc.StoragePath));
        Assert.StartsWith(Path.GetFullPath(_root), full);
        Assert.True(System.IO.File.Exists(full));
    }

    [Fact]
    public async Task Get_WithWrongOrderId_ReturnsNull()
    {
        var orderId = await SeedOrder();
        var (doc, _) = await Svc().UploadAsync(orderId, MakeFile("a.pdf", "application/pdf", 10), "Other", "tech");

        Assert.Null(await Svc().GetAsync(Guid.NewGuid(), doc!.Id));
    }

    [Fact]
    public async Task Delete_RemovesFileAndRow()
    {
        var orderId = await SeedOrder();
        var (doc, _) = await Svc().UploadAsync(orderId, MakeFile("a.pdf", "application/pdf", 10), "Other", "tech");
        var path = Path.Combine(_root, doc!.StoragePath);

        Assert.True(await Svc().DeleteAsync(orderId, doc.Id));

        Assert.False(System.IO.File.Exists(path));
        Assert.Equal(0, await _db.OrderDocuments.CountAsync());
    }
}
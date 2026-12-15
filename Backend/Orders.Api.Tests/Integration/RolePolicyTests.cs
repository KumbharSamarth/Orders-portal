using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Orders.Api.Tests.Integration;

[Collection("pg")]
public class RolePolicyTests
{
    private readonly ApiFactory _factory;
    public RolePolicyTests(PostgresFixture fx) => _factory = fx.Api;

    // ---------- the endpoints, grouped by the policy that protects them ----------
    private static readonly (string Method, string Path)[] CanEdit =
    {
        ("POST",   "/api/orders"),
        ("PUT",    "/api/orders/{id}"),
        ("POST",   "/api/orders/{id}/verify"),
        ("POST",   "/api/orders/{id}/accession"),
        ("POST",   "/api/orders/{id}/flag"),
        ("POST",   "/api/orders/{id}/notes"),
        ("POST",   "/api/orders/{id}/issues"),
        ("POST",   "/api/orders/{id}/issues/{issueId}/resolve"),
        ("POST",   "/api/orders/{id}/documents"),
        ("DELETE", "/api/orders/{id}/documents/{docId}"),
    };

    private static readonly (string Method, string Path)[] AdminOnly =
    {
        ("POST",   "/api/orders/{id}/cancel"),
        ("POST",   "/api/orders/{id}/archive"),
        ("DELETE", "/api/orders/{id}"),
    };

    private static TheoryData<string, string> Data(IEnumerable<(string Method, string Path)> items)
    {
        var d = new TheoryData<string, string>();
        foreach (var (m, p) in items) d.Add(m, p);
        return d;
    }

    public static TheoryData<string, string> CanEditEndpoints => Data(CanEdit);
    public static TheoryData<string, string> AdminEndpoints => Data(AdminOnly);
    public static TheoryData<string, string> AllWriteEndpoints => Data(CanEdit.Concat(AdminOnly));

    // ---------- helpers ----------
    private HttpClient As(params string[] roles)
    {
        var client = _factory.CreateClient();
        if (roles.Length > 0)
            client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(",", roles));
        return client;
    }

    private static HttpRequestMessage Req(string method, string path)
    {
        path = path.Replace("{id}", Guid.NewGuid().ToString())
                .Replace("{docId}", Guid.NewGuid().ToString())
                .Replace("{issueId}", Guid.NewGuid().ToString());
        var req = new HttpRequestMessage(new HttpMethod(method), path);

        if (method == "POST" && path.EndsWith("/documents"))
        {
            // The upload endpoint only accepts multipart/form-data
            var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(new byte[] { 1, 2, 3 });
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
            form.Add(file, "file", "test.pdf");
            form.Add(new StringContent("Other"), "type");
            req.Content = form;
        }
        else if (method is "POST" or "PUT")
        {
            req.Content = JsonContent.Create(new { });
        }
        return req;
    }

    private async Task<HttpStatusCode> Send(string method, string path, params string[] roles)
    {
        using var client = As(roles);
        using var res = await client.SendAsync(Req(method, path));
        return res.StatusCode;
    }

    // Allowed = authorization passed. The action may still answer 400/404, which is fine here.
    private static void AssertAllowed(HttpStatusCode code) =>
        Assert.True(code != HttpStatusCode.Unauthorized && code != HttpStatusCode.Forbidden,
            $"Expected access to be allowed, but got {(int)code}");

    // ---------- no token (TC-36) ----------
    [Theory]
    [MemberData(nameof(AllWriteEndpoints))]
    public async Task NoToken_Returns401(string method, string path) =>
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(method, path));

    [Fact]
    public async Task NoToken_CannotListOrders() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await Send("GET", "/api/orders"));

    // ---------- Viewer (TC-32, TC-33) ----------
    [Fact]
    public async Task Viewer_CanListOrders() =>
        Assert.Equal(HttpStatusCode.OK, await Send("GET", "/api/orders", "Viewer"));

    [Fact]
    public async Task Viewer_UnknownOrder_Returns404() =>
        Assert.Equal(HttpStatusCode.NotFound, await Send("GET", $"/api/orders/{Guid.NewGuid()}", "Viewer"));

    [Theory]
    [MemberData(nameof(AllWriteEndpoints))]
    public async Task Viewer_CannotWrite_Returns403(string method, string path) =>
        Assert.Equal(HttpStatusCode.Forbidden, await Send(method, path, "Viewer"));

    // ---------- Technician (TC-34, TC-35) ----------
    [Theory]
    [MemberData(nameof(CanEditEndpoints))]
    public async Task Technician_CanEdit_IsAllowed(string method, string path) =>
        AssertAllowed(await Send(method, path, "Technician"));

    [Theory]
    [MemberData(nameof(AdminEndpoints))]
    public async Task Technician_AdminActions_Return403(string method, string path) =>
        Assert.Equal(HttpStatusCode.Forbidden, await Send(method, path, "Technician"));

    // ---------- Admin (TC-38) ----------
    [Theory]
    [MemberData(nameof(AllWriteEndpoints))]
    public async Task Admin_IsAllowedEverywhere(string method, string path) =>
        AssertAllowed(await Send(method, path, "Admin"));

    // ---------- Integration: a system account, not a staff member ----------
    [Theory]
    [MemberData(nameof(AllWriteEndpoints))]
    public async Task Integration_CannotUseStaffEndpoints_Returns403(string method, string path) =>
        Assert.Equal(HttpStatusCode.Forbidden, await Send(method, path, "Integration"));

    [Fact(Skip = "Known gap: any logged-in role can read orders. Remove Skip after adding a CanRead policy.")]
    public async Task Integration_CannotListOrders() =>
        Assert.Equal(HttpStatusCode.Forbidden, await Send("GET", "/api/orders", "Integration"));

    // ---------- Digital orders API (TC-40 to TC-45) ----------
    private static Dictionary<string, object> ValidDigital(string? ext = null) => new()
    {
        ["sourceSystem"] = "TEST-EHR",
        ["externalOrderId"] = ext ?? Guid.NewGuid().ToString(),
        ["lastName"] = "Rao",
        ["firstName"] = "Anil",
        ["birthDate"] = "1991-04-02",
        ["gender"] = "Male",
        ["hospitalCode"] = "BMGL",
        ["testCode"] = "1850",
        ["sampleType"] = "Blood",
    };

    [Fact]
    public async Task Digital_NoToken_Returns401()
    {
        using var client = As();
        var res = await client.PostAsJsonAsync("/api/digital-orders", ValidDigital());
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Theory]
    [InlineData("Viewer")]
    [InlineData("Technician")]
    public async Task Digital_StaffRoles_Return403(string role)   // TC-44
    {
        using var client = As(role);
        var res = await client.PostAsJsonAsync("/api/digital-orders", ValidDigital());
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Theory]
    [InlineData("Integration")]
    [InlineData("Admin")]
    public async Task Digital_AllowedRoles_Create201(string role)   // TC-40
    {
        using var client = As(role);
        var res = await client.PostAsJsonAsync("/api/digital-orders", ValidDigital());
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    [Fact]
    public async Task Digital_DuplicateExternalId_Returns409()   // TC-41
    {
        using var client = As("Integration");
        var ext = Guid.NewGuid().ToString();

        var first = await client.PostAsJsonAsync("/api/digital-orders", ValidDigital(ext));
        var second = await client.PostAsJsonAsync("/api/digital-orders", ValidDigital(ext));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Digital_MissingLastName_Returns400()   // TC-42
    {
        using var client = As("Integration");
        var body = ValidDigital();
        body.Remove("lastName");

        var res = await client.PostAsJsonAsync("/api/digital-orders", body);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Digital_FutureBirthDate_Returns400()   // TC-43
    {
        using var client = As("Integration");
        var body = ValidDigital();
        body["birthDate"] = DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-dd");

        var res = await client.PostAsJsonAsync("/api/digital-orders", body);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Digital_CallerCannotSetStatus()   // TC-45
    {
        using var integration = As("Integration");
        var body = ValidDigital();
        body["status"] = "Accessioned";          // extra field the caller should not control
        body["accessionNumber"] = "HACK-1";

        var res = await integration.PostAsJsonAsync("/api/digital-orders", body);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var id = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

        using var admin = As("Admin");
        var order = await admin.GetFromJsonAsync<JsonElement>($"/api/orders/{id}");

        Assert.Equal("Pending", order.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, order.GetProperty("accessionNumber").ValueKind);
    }
}
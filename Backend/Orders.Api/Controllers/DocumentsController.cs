using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Orders.Api.Services;

namespace Orders.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/orders/{orderId:guid}/documents")]
public class DocumentsController : ControllerBase
{
    private readonly DocumentService _docs;
    public DocumentsController(DocumentService docs) => _docs = docs;

    private string? CurrentUser =>
        User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [Authorize(Policy = "CanEdit")]
    [HttpPost]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Upload(Guid orderId, IFormFile file, [FromForm] string type = "Other")
    {
        var (doc, error) = await _docs.UploadAsync(orderId, file, type, CurrentUser);
        return doc is null ? BadRequest(new { message = error }) : Ok(doc);
    }

    [HttpGet("{docId:guid}")]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> Download(Guid orderId, Guid docId)
    {
        var found = await _docs.GetAsync(orderId, docId);
        if (found is null) return NotFound();
        return PhysicalFile(found.Value.FullPath, found.Value.Doc.ContentType, found.Value.Doc.FileName);
    }

    [Authorize(Policy = "CanEdit")]
    [HttpDelete("{docId:guid}")]
    public async Task<IActionResult> Delete(Guid orderId, Guid docId) =>
        await _docs.DeleteAsync(orderId, docId) ? NoContent() : NotFound();
}
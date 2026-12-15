using Microsoft.AspNetCore.Mvc;
using Orders.Api.Models;
using Orders.Api.Services;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace Orders.Api.Controllers;

[Authorize]  
[ApiController]
[Route("api/[controller]")]            // URL becomes /api/orders
public class OrdersController : ControllerBase
{
    private readonly OrderService _service;

    public OrdersController(OrderService service) => _service = service; // injected by DI

    // GET /api/orders?status=Pending&type=Manual&search=john&page=1&pageSize=100
    [HttpGet]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> GetAll(
        [FromQuery] OrderStatus? status,
        [FromQuery] OrderType? type,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);   // never allow huge pages

        var (items, total) = await _service.GetPagedAsync(status, type, search, page, pageSize);
        return Ok(new
        {
            items, total, page, pageSize,
            totalPages = (int)Math.Ceiling(total / (double)pageSize)
        });
    }

    // GET /api/orders/{id}
    [HttpGet("{id}")]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> GetById(string id)
    {
        var order = await _service.GetByIdAsync(id);
        return order is null ? NotFound() : Ok(order);
    }

    // POST /api/orders
    [Authorize(Policy = "CanEdit")]
    [HttpPost]
    public async Task<IActionResult> Create(Order order)
    {
        var (created, error) = await _service.CreateAsync(order, CurrentUser);
        return created is null
            ? Conflict(new { message = error })
            : CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    // PUT /api/orders/{id}
    [HttpPut("{id}")]
    [Authorize(Policy = "CanEdit")]
    public async Task<IActionResult> Update(string id, Order order)
    {
        var ok = await _service.UpdateAsync(id, order, user: User.FindFirst("name")?.Value ?? User.Identity?.Name);
        return ok ? NoContent() : Conflict(new { message = "Order was changed by someone else, can't be edited, or the accession number already exists." });
    }

    // DELETE /api/orders/{id}
    [HttpDelete("{id}")]
    [Authorize(Policy = "AdminOnly")] 
    public async Task<IActionResult> Delete(string id) =>
        await _service.SoftDeleteAsync(id) ? NoContent() : NotFound();

    // Who is logged in? "sub" is the Auth0 user id inside the token
    private string? CurrentUser =>
        User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpPost("{id}/verify")]
    [Authorize(Policy = "CanEdit")]
    public async Task<IActionResult> Verify(string id) =>
        await _service.VerifyAsync(id, CurrentUser)
            ? NoContent() : Conflict(new { message = "Order not found or not pending." });

    [HttpPost("{id}/flag")]
    [Authorize(Policy = "CanEdit")]
    public async Task<IActionResult> Flag(string id, FlagRequest req) =>
        await _service.SetFlagAsync(id, req.Flagged, req.Reason, CurrentUser)
            ? NoContent() : NotFound();

    [HttpPost("{id}/notes")]
    [Authorize(Policy = "CanEdit")]
    public async Task<IActionResult> AddNote(string id, NoteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Text)) return BadRequest("Note text is required.");
        return await _service.AddNoteAsync(id, req.Text.Trim(), CurrentUser)
            ? NoContent() : NotFound();
    }

    [HttpPost("{id}/accession")]
    [Authorize(Policy = "CanEdit")]
    public async Task<IActionResult> Accession(string id, AccessionRequest req)
    {
        var (ok, error) = await _service.AccessionAsync(id, req.AccessionNumber, CurrentUser);
        return ok ? NoContent() : Conflict(new { message = error });
    }

    [HttpPost("{id}/cancel")]
    [Authorize(Policy = "AdminOnly")] 
    public async Task<IActionResult> Cancel(string id, CancelRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Reason))
            return BadRequest(new { message = "Cancel reason is required." });

        return await _service.CancelAsync(id, req.Reason.Trim(), CurrentUser)
            ? NoContent()
            : Conflict(new { message = "Only Pending or Verified orders can be cancelled." });
    }

    [HttpPost("{id}/archive")]
    [Authorize(Policy = "AdminOnly")] 
    public async Task<IActionResult> Archive(string id) =>
        await _service.ArchiveAsync(id, CurrentUser)
            ? NoContent()
            : Conflict(new { message = "Only Accessioned or Cancelled orders can be archived." });
            

    [Authorize(Policy = "CanEdit")]
    [HttpPost("{id}/issues")]
    public async Task<IActionResult> AddIssue(string id, Issue issue)
    {
        if (string.IsNullOrWhiteSpace(issue.Type) || string.IsNullOrWhiteSpace(issue.SubType))
            return BadRequest(new { message = "Issue type and subtype are required." });
        return await _service.AddIssueAsync(id, issue, CurrentUser) ? NoContent() : NotFound();
    }

    [Authorize(Policy = "CanEdit")]
    [HttpPost("{id}/issues/{issueId}/resolve")]
    public async Task<IActionResult> ResolveIssue(string id, string issueId) =>
        await _service.ResolveIssueAsync(id, issueId) ? NoContent() : NotFound();
}

    

public record FlagRequest(bool Flagged, string? Reason);
public record NoteRequest(string Text);
public record AccessionRequest(string? AccessionNumber);
public record CancelRequest(string Reason);
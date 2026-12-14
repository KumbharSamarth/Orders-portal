using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Orders.Api.Models;
using Orders.Api.Services;

namespace Orders.Api.Controllers;

[Authorize(Policy = "CanIngest")]
[ApiController]
[Route("api/digital-orders")]
public class DigitalOrdersController : ControllerBase
{
    private readonly OrderService _service;
    public DigitalOrdersController(OrderService service) => _service = service;

    private string? CurrentUser =>
        User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpPost]
    public async Task<IActionResult> Create(DigitalOrderRequest request)
    {
        // [ApiController] already returned 400 if attributes failed
        var error = DigitalOrderMapper.Validate(request);
        if (error is not null) return BadRequest(new { message = error });

        var order = DigitalOrderMapper.ToOrder(request);
        var (created, err) = await _service.CreateAsync(order, CurrentUser);

        if (created is null) return Conflict(new { message = err });

        return Created($"/api/orders/{created.Id}", new
        {
            id = created.Id,
            status = created.Status,
            externalOrderId = created.ExternalOrderId,
        });
    }
}
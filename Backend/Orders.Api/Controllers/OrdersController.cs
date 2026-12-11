using Microsoft.AspNetCore.Mvc;
using Orders.Api.Models;
using Orders.Api.Services;
using Microsoft.AspNetCore.Authorization;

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
    public async Task<IActionResult> GetById(string id)
    {
        var order = await _service.GetByIdAsync(id);
        return order is null ? NotFound() : Ok(order);
    }

    // POST /api/orders
    [HttpPost]
    public async Task<IActionResult> Create(Order order)
    {
        var created = await _service.CreateAsync(order, user: User.FindFirst("name")?.Value ?? User.Identity?.Name); // real user after OAuth
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    // PUT /api/orders/{id}
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, Order order)
    {
        var ok = await _service.UpdateAsync(id, order, user: User.FindFirst("name")?.Value ?? User.Identity?.Name);
        return ok ? NoContent() : Conflict("Order not found or was modified by someone else.");
    }

    // DELETE /api/orders/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id) =>
        await _service.SoftDeleteAsync(id) ? NoContent() : NotFound();
}
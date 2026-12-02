using PatchbayApi.Data;
using PatchbayApi.Dtos;
using PatchbayApi.Models;
using PatchbayApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatchbayApi.Controllers;

[ApiController]
[Route("api/equipment")]
public class EquipmentController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICheckoutService _checkoutService;

    public EquipmentController(AppDbContext db, ICheckoutService checkoutService)
    {
        _db = db;
        _checkoutService = checkoutService;
    }

    [HttpGet("availability")]
    public async Task<ActionResult<IEnumerable<EquipmentAvailabilityDto>>> GetAvailability(
        [FromQuery] DateTimeOffset fromUtc, [FromQuery] DateTimeOffset toUtc)
    {
        try
        {
            // DateTimeOffset binds "...Z" strings exactly; plain DateTime query binding can shift
            // the value into local time, which would move the window by the server's UTC offset.
            var items = await _checkoutService.GetAvailabilityAsync(fromUtc.UtcDateTime, toUtc.UtcDateTime);
            return Ok(items.Select(a => new EquipmentAvailabilityDto(
                a.Equipment.Id,
                a.Equipment.Name,
                a.Equipment.Category,
                a.Equipment.IsFragile,
                a.Equipment.ConditionNotes,
                a.IsAvailable,
                a.BusyUntilUtc)));
        }
        catch (CheckoutConflictException ex)
        {
            return BadRequest(new ErrorResponseDto(ex.Reason));
        }
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<EquipmentResponseDto>>> GetAll([FromQuery] EquipmentCategory? category)
    {
        var query = _db.Equipment.AsQueryable();
        if (category.HasValue)
        {
            query = query.Where(e => e.Category == category.Value);
        }

        var items = await query
            .Select(e => new EquipmentResponseDto(e.Id, e.Name, e.Category, e.IsFragile, e.ConditionNotes))
            .ToListAsync();

        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EquipmentResponseDto>> GetById(int id)
    {
        var e = await _db.Equipment.FindAsync(id);
        if (e is null) return NotFound(new ErrorResponseDto($"Equipment {id} not found."));

        return Ok(new EquipmentResponseDto(e.Id, e.Name, e.Category, e.IsFragile, e.ConditionNotes));
    }

    [HttpPost]
    public async Task<ActionResult<EquipmentResponseDto>> Create(EquipmentCreateDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            return BadRequest(new ErrorResponseDto("Equipment name is required."));
        }

        var e = new Equipment
        {
            Name = dto.Name,
            Category = dto.Category,
            IsFragile = dto.IsFragile,
            ConditionNotes = dto.ConditionNotes
        };

        _db.Equipment.Add(e);
        await _db.SaveChangesAsync();

        var response = new EquipmentResponseDto(e.Id, e.Name, e.Category, e.IsFragile, e.ConditionNotes);
        return CreatedAtAction(nameof(GetById), new { id = e.Id }, response);
    }
}

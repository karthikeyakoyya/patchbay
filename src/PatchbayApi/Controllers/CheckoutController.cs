using PatchbayApi.Data;
using PatchbayApi.Dtos;
using PatchbayApi.Models;
using PatchbayApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatchbayApi.Controllers;

[ApiController]
[Route("api/checkouts")]
public class CheckoutController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICheckoutService _checkoutService;

    public CheckoutController(AppDbContext db, ICheckoutService checkoutService)
    {
        _db = db;
        _checkoutService = checkoutService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CheckoutResponseDto>>> GetAll(
        [FromQuery] CheckoutStatus? status, [FromQuery] int? memberId, [FromQuery] int? equipmentId)
    {
        var query = _db.Checkouts.Include(c => c.Equipment).Include(c => c.Member).AsQueryable();

        if (memberId.HasValue) query = query.Where(c => c.MemberId == memberId.Value);
        if (equipmentId.HasValue) query = query.Where(c => c.EquipmentId == equipmentId.Value);

        var checkouts = await query.ToListAsync();

        // Status is computed in C#, so the status filter is applied after
        // materializing — see the comment on AppDbContext.Ignore(c => c.Status).
        var result = checkouts
            .Select(ToDto)
            .Where(dto => !status.HasValue || dto.Status == status.Value)
            .ToList();

        return Ok(result);
    }

    [HttpGet("overdue")]
    public async Task<ActionResult<IEnumerable<CheckoutResponseDto>>> GetOverdue()
    {
        var overdue = await _checkoutService.GetOverdueAsync();
        return Ok(overdue.Select(ToDto));
    }

    [HttpPost]
    public async Task<ActionResult<CheckoutResponseDto>> Create(CheckoutCreateDto dto)
    {
        try
        {
            var checkout = await _checkoutService.CreateCheckoutAsync(
                dto.EquipmentId, dto.MemberId, dto.CheckedOutAtUtc, dto.DueAtUtc);

            await _db.Entry(checkout).Reference(c => c.Equipment).LoadAsync();
            await _db.Entry(checkout).Reference(c => c.Member).LoadAsync();

            return StatusCode(StatusCodes.Status201Created, ToDto(checkout));
        }
        catch (CheckoutConflictException ex)
        {
            return Conflict(new ErrorResponseDto(ex.Reason));
        }
    }

    [HttpPost("{id:int}/return")]
    public async Task<ActionResult<CheckoutResponseDto>> Return(int id)
    {
        try
        {
            var checkout = await _checkoutService.ReturnCheckoutAsync(id);
            await _db.Entry(checkout).Reference(c => c.Equipment).LoadAsync();
            await _db.Entry(checkout).Reference(c => c.Member).LoadAsync();
            return Ok(ToDto(checkout));
        }
        catch (CheckoutConflictException ex)
        {
            return Conflict(new ErrorResponseDto(ex.Reason));
        }
    }

    private static CheckoutResponseDto ToDto(Checkout c) => new(
        c.Id,
        c.EquipmentId,
        c.Equipment?.Name ?? string.Empty,
        c.MemberId,
        c.Member?.Name ?? string.Empty,
        c.CheckedOutAtUtc,
        c.DueAtUtc,
        c.ReturnedAtUtc,
        c.Status);
}

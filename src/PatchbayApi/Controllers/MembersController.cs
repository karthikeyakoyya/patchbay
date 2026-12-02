using PatchbayApi.Data;
using PatchbayApi.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatchbayApi.Controllers;

[ApiController]
[Route("api/members")]
public class MembersController : ControllerBase
{
    private readonly AppDbContext _db;

    public MembersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<MemberResponseDto>>> GetAll()
    {
        var members = await _db.Members
            .Select(m => new MemberResponseDto(m.Id, m.Name, m.Role, m.MaxConcurrentCheckouts))
            .ToListAsync();

        return Ok(members);
    }
}

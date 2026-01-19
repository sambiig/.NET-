using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MisterTicket1.Data;
using MisterTicket1.Models;

namespace MisterTicket1.Controllers;

[ApiController]
[Route("api/[controller]")]

public class VenuesController : ControllerBase
{
    private readonly AppDbContext _db;
    public VenuesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Venue>>> GetAll()
        => await _db.Venues.AsNoTracking().ToListAsync();

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<Venue>> Get(Guid id)
    {
        var v = await _db.Venues
            .Include(x => x.Zones)
            .Include(x => x.Seats)
            .FirstOrDefaultAsync(x => x.Id == id);
        return v is null ? NotFound() : v;
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<Venue>> Create(Venue v)
    {
        _db.Venues.Add(v);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = v.Id }, v);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, Venue v)
    {
        if (id != v.Id) return BadRequest();
        _db.Entry(v).State = EntityState.Modified;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]

    public async Task<IActionResult> Delete(Guid id)
    {
        var v = await _db.Venues.FindAsync(id);
        if (v is null) return NotFound();
        _db.Remove(v);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

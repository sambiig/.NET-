using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MisterTicket1.Data;
using MisterTicket1.Models;
using MisterTicket1.Dtos;
using MisterTicket1.Enums;
using Microsoft.AspNetCore.Authorization;



namespace MisterTicket.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SeatsController : ControllerBase
{
    private readonly AppDbContext _db;
    public SeatsController(AppDbContext db) => _db = db;

    // GET /api/Seats?venueId=...  (liste par salle)
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Seat>>> GetAll([FromQuery] Guid? venueId)
    {
        var q = _db.Seats.AsNoTracking();
        if (venueId.HasValue) q = q.Where(s => s.VenueId == venueId.Value);
        var list = await q.OrderBy(s => s.Row).ThenBy(s => s.Number).ToListAsync();
        return Ok(list);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Seat>> Get(Guid id)
    {
        var s = await _db.Seats.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return s is null ? NotFound() : Ok(s);
    }

    [HttpPost]
    
    public async Task<ActionResult<Seat>> Create(Seat seat)
    {
        var venueExists = await _db.Venues.AnyAsync(v => v.Id == seat.VenueId);
        if (!venueExists) return BadRequest("Venue inexistant.");

        if (seat.PricingZoneId.HasValue)
        {
            var zoneOk = await _db.PricingZones.AnyAsync(z => z.Id == seat.PricingZoneId && z.VenueId == seat.VenueId);
            if (!zoneOk) return BadRequest("Zone tarifaire inexistante pour cette salle.");
        }

        _db.Seats.Add(seat);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Index unique (VenueId, Row, Number)
            return Conflict("Un siège avec la même rangée et numéro existe déjà pour cette salle.");
        }

        return CreatedAtAction(nameof(Get), new { id = seat.Id }, seat);
    }

    [HttpPut("{id:guid}")]
   
    public async Task<IActionResult> Update(Guid id, Seat seat)
    {
        if (id != seat.Id) return BadRequest();
        var venueExists = await _db.Venues.AnyAsync(v => v.Id == seat.VenueId);
        if (!venueExists) return BadRequest("Venue inexistant.");

        if (seat.PricingZoneId.HasValue)
        {
            var zoneOk = await _db.PricingZones.AnyAsync(z => z.Id == seat.PricingZoneId && z.VenueId == seat.VenueId);
            if (!zoneOk) return BadRequest("Zone tarifaire inexistante pour cette salle.");
        }

        _db.Entry(seat).State = EntityState.Modified;
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict("Conflit d’unicité : (VenueId, Row, Number).");
        }

        return NoContent();
    }

    [HttpDelete("{id:guid}")]
   
    public async Task<IActionResult> Delete(Guid id)
    {
        var s = await _db.Seats.FindAsync(id);
        if (s is null) return NotFound();
        _db.Remove(s);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // POST /api/Seats/generate
    // Body: { "venueId": "...", "rows": "A-F", "seatsPerRow": 20, "pricingZoneId": "..." (optionnel) }
    public record GenerateSeatsRequest(Guid VenueId, string Rows, int SeatsPerRow, Guid? PricingZoneId);

    [HttpPost("generate")]
   

    public async Task<IActionResult> Generate(GenerateSeatsRequest req)
    {
        if (req.SeatsPerRow <= 0) return BadRequest("seatsPerRow doit être > 0.");

        var venue = await _db.Venues.FindAsync(req.VenueId);
        if (venue is null) return BadRequest("Venue inexistant.");

        if (req.PricingZoneId.HasValue)
        {
            var zoneOk = await _db.PricingZones.AnyAsync(z => z.Id == req.PricingZoneId && z.VenueId == req.VenueId);
            if (!zoneOk) return BadRequest("Zone tarifaire inexistante pour cette salle.");
        }

        // Parse "A-F" ou "A,B,C" ou "A-D,F"
        var rows = ParseRows(req.Rows);
        if (rows.Count == 0) return BadRequest("Rows invalide. Exemple: \"A-F\" ou \"A,B,C\".");

        var toAdd = new List<Seat>();
        foreach (var row in rows)
        {
            for (int num = 1; num <= req.SeatsPerRow; num++)
            {
                toAdd.Add(new Seat
                {
                    Row = row,
                    Number = num,
                    VenueId = req.VenueId,
                    PricingZoneId = req.PricingZoneId
                });
            }
        }

        _db.Seats.AddRange(toAdd);
        try
        {
            var created = await _db.SaveChangesAsync();
            return Ok(new { created, rows = rows.Count, perRow = req.SeatsPerRow });
        }
        catch (DbUpdateException)
        {
            return Conflict("Conflit d’unicité détecté (certains sièges existent déjà).");
        }
    }
    // 🔹 GET /api/Seats/for-event/{eventId}
    [HttpGet("for-event/{eventId:guid}")]
    public async Task<ActionResult<IEnumerable<SeatDto>>> GetForEvent(Guid eventId)
    {
        // On récupère l'événement pour connaître la salle
        var ev = await _db.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventId);

        if (ev is null)
            return NotFound("Événement introuvable.");

        // Tous les sièges de la salle de cet event
        var seats = await _db.Seats
            .Include(s => s.PricingZone)
            .Where(s => s.VenueId == ev.VenueId)
            .OrderBy(s => s.Row)
            .ThenBy(s => s.Number)
            .Select(s => new SeatDto
            {
                Id = s.Id,
                Row = s.Row,
                Number = s.Number,
                State = s.State,
                UnitPrice = s.PricingZone != null ? s.PricingZone.Price : (decimal?)null
            })
            .ToListAsync();

        return Ok(seats);
    }
    // MisterTicket/Controllers/SeatsController.cs

    [HttpDelete("by-venue/{venueId:guid}")]
    public async Task<IActionResult> DeleteByVenue(Guid venueId)
    {
        var seats = await _db.Seats.Where(s => s.VenueId == venueId).ToListAsync();

        if (seats.Count == 0)
            return NoContent(); // rien à supprimer, ce n'est pas une erreur

        _db.Seats.RemoveRange(seats);
        await _db.SaveChangesAsync();

        return NoContent();
    }


    // Helpers
    private static List<string> ParseRows(string rows)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(rows)) return result;

        foreach (var part in rows.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Contains('-') && part.Length >= 3)
            {
                var tokens = part.Split('-', StringSplitOptions.TrimEntries);
                if (tokens.Length == 2 && char.IsLetter(tokens[0][0]) && char.IsLetter(tokens[1][0]))
                {
                    var start = char.ToUpperInvariant(tokens[0][0]);
                    var end = char.ToUpperInvariant(tokens[1][0]);
                    if (start <= end)
                    {
                        for (char c = start; c <= end; c++) result.Add(c.ToString());
                    }
                }
            }
            else if (part.Length == 1 && char.IsLetter(part[0]))
            {
                result.Add(char.ToUpperInvariant(part[0]).ToString());
            }
        }
        return result.Distinct().ToList();
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MisterTicket1.Data;
using MisterTicket1.Models;

namespace MisterTicket.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PricingZonesController : ControllerBase
{
    private readonly AppDbContext _db;
    public PricingZonesController(AppDbContext db) => _db = db;

    // GET /api/PricingZones?venueId=...
    [HttpGet]
    public async Task<ActionResult<IEnumerable<PricingZone>>> GetAll([FromQuery] Guid? venueId)
    {
        var q = _db.PricingZones.AsNoTracking();
        if (venueId.HasValue) q = q.Where(z => z.VenueId == venueId.Value);
        var list = await q.OrderBy(z => z.Name).ToListAsync();
        return Ok(list);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PricingZone>> Get(Guid id)
    {
        var z = await _db.PricingZones.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return z is null ? NotFound() : Ok(z);
    }

    [HttpPost]
    public async Task<ActionResult<PricingZone>> Create(PricingZone zone)
    {
        var venueExists = await _db.Venues.AnyAsync(v => v.Id == zone.VenueId);
        if (!venueExists) return BadRequest("Venue inexistant.");

        _db.PricingZones.Add(zone);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = zone.Id }, zone);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, PricingZone zone)
    {
        if (id != zone.Id) return BadRequest();
        var venueExists = await _db.Venues.AnyAsync(v => v.Id == zone.VenueId);
        if (!venueExists) return BadRequest("Venue inexistant.");

        _db.Entry(zone).State = EntityState.Modified;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var z = await _db.PricingZones.FindAsync(id);
        if (z is null) return NotFound();
        _db.Remove(z);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // 🔹 NOUVEAU : créer une zone et l’appliquer à des rangées de sièges
    public sealed class CreateZoneForRowsRequest
    {
        public Guid VenueId { get; set; }
        public string Name { get; set; } = "";
        public decimal Price { get; set; }
        public string Rows { get; set; } = "";  // ex: "A-B" ou "A,B,C"
    }

    [HttpPost("by-rows")]
    public async Task<IActionResult> CreateZoneForRows([FromBody] CreateZoneForRowsRequest req)
    {
        if (req.VenueId == Guid.Empty) return BadRequest("VenueId manquant.");
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest("Nom de zone manquant.");
        if (req.Price <= 0) return BadRequest("Le prix doit être > 0.");
        if (string.IsNullOrWhiteSpace(req.Rows)) return BadRequest("Rangées manquantes.");

        var venue = await _db.Venues.FindAsync(req.VenueId);
        if (venue is null) return BadRequest("Salle inexistante.");

        // 1) Créer la zone tarifaire
        var zone = new PricingZone
        {
            VenueId = req.VenueId,
            Name = req.Name,
            Price = req.Price
        };
        _db.PricingZones.Add(zone);
        await _db.SaveChangesAsync();

        // 2) Déterminer les rangées (même logique que SeatsController.ParseRows)
        var rows = ParseRows(req.Rows);
        if (rows.Count == 0) return BadRequest("Format de rangées invalide.");

        // 3) Assigner la zone à tous les sièges de ces rangées dans cette salle
        var seats = await _db.Seats
            .Where(s => s.VenueId == req.VenueId && rows.Contains(s.Row))
            .ToListAsync();

        foreach (var s in seats)
        {
            s.PricingZoneId = zone.Id;
        }

        await _db.SaveChangesAsync();

        return Ok(new
        {
            zoneId = zone.Id,
            zone.Name,
            zone.Price,
            rows = rows,
            seatsUpdated = seats.Count
        });
    }

    // même parsing que dans SeatsController, recopié ici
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

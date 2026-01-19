using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using MisterTicket1.Data;
using MisterTicket1.Dtos;
using MisterTicket1.Models;
using Microsoft.Extensions.Logging;
using System.Security.Claims;


namespace MisterTicket.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EventsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<EventsController> _logger;

    public EventsController(AppDbContext db, IWebHostEnvironment env, ILogger<EventsController> logger)
    {
        _db = db;
        _env = env;
        _logger = logger;
    }

    // =========================================================
    // GET /api/Events   (liste publique) - ✅ PUBLIC
    // =========================================================
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<EventCardDto>>> GetAll(
        [FromQuery] string? q,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 24)
    {
        if (page <= 0) page = 1;
        if (pageSize <= 0 || pageSize > 100) pageSize = 24;

        var baseList = await _db.Events
            .AsNoTracking()
            .Include(e => e.Venue)
            .ToListAsync();

        var filtered = baseList
            .Where(e =>
                (string.IsNullOrWhiteSpace(q) || e.Name.Contains(q)) &&
                (!from.HasValue || e.Date >= from.Value))
            .OrderBy(e => e.Date.UtcDateTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new EventCardDto
            {
                Id = e.Id,
                Name = e.Name,
                Date = e.Date,
                VenueName = e.Venue?.Name ?? "(lieu à confirmer)",
                DescriptionPreview = e.Description != null && e.Description.Length > 140
                    ? e.Description.Substring(0, 140) + "…"
                    : e.Description,
                ImageUrl = e.ImageUrl
            })
            .ToList();

        return filtered;
    }

    // =========================================================
    // GET /api/Events/{id}   (détail public) - ✅ PUBLIC
    // =========================================================
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<EventDetailDto>> Get(Guid id)
    {
        var e = await _db.Events
            .AsNoTracking()
            .Include(x => x.Venue)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (e is null)
            return NotFound();

        return new EventDetailDto
        {
            Id = e.Id,
            Name = e.Name,
            Date = e.Date,
            Description = e.Description,
            VenueId = e.VenueId,
            VenueName = e.Venue?.Name ?? "(lieu à confirmer)",
            Address = e.Venue?.Address,
            ImageUrl = e.ImageUrl
        };
    }

    // =========================================================
    // POST /api/Events   (création) - 🔒 ADMIN + ORGANISATEUR
    // =========================================================
    [HttpPost]
    [Authorize(Roles = "Admin,Organisateur")]
    public async Task<ActionResult<Event>> Create([FromBody] Event e)
    {
        // 🔍 DEBUG AUTH (TEMPORAIRE)
        Console.WriteLine("AUTH=" + User.Identity?.IsAuthenticated);
        Console.WriteLine("ROLE=" + User.FindFirst(ClaimTypes.Role)?.Value);
        Console.WriteLine(
            string.Join(" | ", User.Claims.Select(c => $"{c.Type}={c.Value}"))
        );

        _logger.LogInformation($"=== CREATE EVENT by {User.Identity?.Name} ({GetUserRole()}) ===");

        if (e.VenueId == Guid.Empty)
            return BadRequest("VenueId obligatoire.");

        var venueExists = await _db.Venues.AnyAsync(v => v.Id == e.VenueId);
        if (!venueExists) return BadRequest("Venue inexistant.");

        _db.Events.Add(e);
        await _db.SaveChangesAsync();

        _logger.LogInformation($"✅ Event créé: {e.Name} ({e.Id})");

        return CreatedAtAction(nameof(Get), new { id = e.Id }, e);
    }

    // =========================================================
    // PUT /api/Events/{id}   (modification) - 🔒 ADMIN + ORGANISATEUR
    // =========================================================
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin,Organisateur")]
    public async Task<IActionResult> Update(Guid id, [FromBody] Event e)
    {
        _logger.LogInformation($"=== UPDATE EVENT {id} by {User.Identity?.Name} ===");

        if (id != e.Id)
            return BadRequest("Id incohérent.");

        if (e.VenueId == Guid.Empty)
            return BadRequest("VenueId obligatoire.");

        var venueExists = await _db.Venues.AnyAsync(v => v.Id == e.VenueId);
        if (!venueExists) return BadRequest("Venue inexistant.");

        // TODO: Si Organisateur, vérifier qu'il est propriétaire
        // Pour l'instant on autorise tous les Organisateurs

        _db.Entry(e).State = EntityState.Modified;
        await _db.SaveChangesAsync();

        _logger.LogInformation($"✅ Event mis à jour: {e.Id}");

        return NoContent();
    }

    // =========================================================
    // DELETE /api/Events/{id}   (suppression) - 🔒 ADMIN UNIQUEMENT
    // =========================================================
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        _logger.LogInformation($"=== DELETE EVENT {id} by {User.Identity?.Name} ===");

        var e = await _db.Events.FindAsync(id);
        if (e is null) return NotFound();

        _db.Events.Remove(e);
        await _db.SaveChangesAsync();

        _logger.LogInformation($"✅ Event supprimé: {id}");

        return NoContent();
    }

    // =========================================================
    // POST /api/Events/upload-image (multipart) - 🔒 ADMIN + ORGANISATEUR
    // =========================================================
    [HttpPost("upload-image")]
    [Authorize(Roles = "Admin,Organisateur")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> UploadImage(IFormFile file)
    {
        try
        {
            _logger.LogInformation($"=== UPLOAD IMAGE by {User.Identity?.Name} ===");
            _logger.LogInformation($"File: {file?.FileName}, Size: {file?.Length}");

            if (file == null || file.Length == 0)
            {
                _logger.LogWarning("❌ Aucun fichier reçu");
                return BadRequest("Aucun fichier reçu.");
            }

            var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();

            if (!allowed.Contains(ext))
            {
                _logger.LogWarning($"❌ Extension non autorisée: {ext}");
                return BadRequest("Format d'image non autorisé. Formats acceptés : jpg, jpeg, png, webp.");
            }

            if (file.Length > 10_000_000)
            {
                _logger.LogWarning($"❌ Fichier trop volumineux: {file.Length} bytes");
                return BadRequest("Fichier trop volumineux (max 10 Mo).");
            }

            if (string.IsNullOrEmpty(_env.WebRootPath))
            {
                _logger.LogWarning("⚠️ WebRootPath null, utilisation ContentRootPath");
                _env.WebRootPath = Path.Combine(_env.ContentRootPath, "wwwroot");
            }

            var folder = Path.Combine(_env.WebRootPath, "uploads", "events");

            if (!Directory.Exists(folder))
            {
                _logger.LogInformation("Création du dossier uploads/events");
                Directory.CreateDirectory(folder);
            }

            var filename = $"{Guid.NewGuid()}{ext}";
            var filepath = Path.Combine(folder, filename);

            using (var stream = new FileStream(filepath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var url = $"/uploads/events/{filename}";
            _logger.LogInformation($"✅ Image sauvegardée: {url}");

            return Ok(new { url });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur upload image");
            return StatusCode(500, $"Erreur serveur: {ex.Message}");
        }
    }

    // =========================================================
    // POST /api/Events/upload-image-base64 - 🔒 ADMIN + ORGANISATEUR
    // =========================================================
    [HttpPost("upload-image-base64")]
    [Authorize(Roles = "Admin,Organisateur")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> UploadImageBase64([FromBody] UploadImageBase64Request request)
    {
        try
        {
            _logger.LogInformation($"=== UPLOAD BASE64 by {User.Identity?.Name} ===");

            if (string.IsNullOrEmpty(request.FileData))
            {
                _logger.LogWarning("❌ Aucune donnée Base64");
                return BadRequest("Aucune donnée d'image reçue.");
            }

            byte[] imageBytes;
            try
            {
                imageBytes = Convert.FromBase64String(request.FileData);
                _logger.LogInformation($"✓ Décodé: {imageBytes.Length} bytes");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur décodage Base64");
                return BadRequest("Données Base64 invalides.");
            }

            var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            var ext = Path.GetExtension(request.FileName).ToLowerInvariant();

            if (!allowed.Contains(ext))
            {
                _logger.LogWarning($"❌ Extension non autorisée: {ext}");
                return BadRequest("Format d'image non autorisé.");
            }

            if (imageBytes.Length > 10_000_000)
            {
                _logger.LogWarning($"❌ Fichier trop volumineux: {imageBytes.Length}");
                return BadRequest("Fichier trop volumineux (max 10 Mo).");
            }

            if (string.IsNullOrEmpty(_env.WebRootPath))
            {
                _env.WebRootPath = Path.Combine(_env.ContentRootPath, "wwwroot");
            }

            var folder = Path.Combine(_env.WebRootPath, "uploads", "events");

            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var filename = $"{Guid.NewGuid()}{ext}";
            var filepath = Path.Combine(folder, filename);

            await System.IO.File.WriteAllBytesAsync(filepath, imageBytes);

            var url = $"/uploads/events/{filename}";
            _logger.LogInformation($"✅ Image Base64 sauvegardée: {url}");

            return Ok(new { url });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur upload Base64");
            return StatusCode(500, $"Erreur serveur: {ex.Message}");
        }
    }

    // =========================================================
    // Méthode utilitaire
    // =========================================================
    private string? GetUserRole()
    {
        return User.FindFirst(ClaimTypes.Role)?.Value;
    }

    // =========================================================
    // DTO pour Base64
    // =========================================================
    public class UploadImageBase64Request
    {
        public string FileName { get; set; } = "";
        public string ContentType { get; set; } = "";
        public string FileData { get; set; } = "";
    }
}

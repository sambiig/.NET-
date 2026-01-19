using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using MisterTicket1.Data;
using MisterTicket1.Dtos;
using MisterTicket1.Models;
using MisterTicket1.Models.MisterTicket1.Models;
using System.Security.Claims;

namespace MisterTicket1.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TicketsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<TicketsController> _logger;

    public TicketsController(AppDbContext db, ILogger<TicketsController> logger)
    {
        _db = db;
        _logger = logger;
    }

    // =========================================================
    // GET /api/Tickets - Liste de tous les tickets (EXISTANT)
    // =========================================================
    [HttpGet]
    public async Task<ActionResult<IEnumerable<TicketListItemDto>>> GetAll()
    {
        // On charge tout en mémoire SANS OrderBy SQL (SQLite n'aime pas DateTimeOffset en ORDER BY)
        var tickets = await _db.Tickets
            .Include(t => t.Reservation)!.ThenInclude(r => r.Event)!.ThenInclude(e => e.Venue)
            .Include(t => t.Reservation)!.ThenInclude(r => r.Lines)!.ThenInclude(l => l.Seat)
            .AsNoTracking()
            .ToListAsync();

        // Tri en mémoire + projection vers le DTO
        var result = tickets
            .OrderByDescending(t => t.IssuedAt)
            .Select(t =>
            {
                var res = t.Reservation;
                var ev = res?.Event;
                var venue = ev?.Venue;
                var seats = res?.Lines?
                    .Where(l => l.Seat != null)
                    .OrderBy(l => l.Seat!.Row)
                    .ThenBy(l => l.Seat!.Number)
                    .Select(l => $"{l.Seat!.Row}{l.Seat!.Number}")
                    .ToList()
                    ?? new List<string>();

                return new TicketListItemDto
                {
                    Id = t.Id,
                    ReservationId = t.ReservationId,
                    EventId = ev?.Id ?? Guid.Empty,
                    EventName = ev?.Name ?? "Événement inconnu",
                    EventDate = ev?.Date ?? DateTimeOffset.MinValue,
                    VenueName = venue?.Name ?? string.Empty,
                    Seats = seats,
                    Redeemed = t.Redeemed,
                    IssuedAt = t.IssuedAt
                };
            })
            .ToList();

        return Ok(result);
    }

    // =========================================================
    // GET /api/Tickets/{id} - Télécharger le PDF (EXISTANT)
    // =========================================================
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var t = await _db.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (t is null)
            return NotFound("Ticket introuvable.");

        if (string.IsNullOrWhiteSpace(t.PdfPath) || !System.IO.File.Exists(t.PdfPath))
            return NotFound("PDF introuvable pour ce ticket.");

        var bytes = await System.IO.File.ReadAllBytesAsync(t.PdfPath);
        var fileName = $"ticket_{t.Id}.pdf";

        return File(bytes, "application/pdf", fileName);
    }

    // =========================================================
    // GET /api/Tickets/my - MES tickets (NOUVEAU - SÉCURISÉ)
    // =========================================================
    [HttpGet("my")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<Ticket>>> GetMyTickets()
    {
        var userId = GetCurrentUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        _logger.LogInformation($"📥 GET My Tickets for user {userId}");

        var tickets = await _db.Tickets
            .Include(t => t.Reservation)
                .ThenInclude(r => r.Event)
                    .ThenInclude(e => e.Venue)
            .Include(t => t.Seat)
            .Where(t => t.Reservation!.UserId == userId)
            .AsNoTracking()
            .ToListAsync();

        // Tri en mémoire (SQLite + DateTimeOffset)
        tickets = tickets.OrderByDescending(t => t.IssuedAt).ToList();

        _logger.LogInformation($"✅ Found {tickets.Count} ticket(s)");

        return Ok(tickets);
    }

    // =========================================================
    // GET /api/Tickets/all - TOUS les tickets (ADMIN UNIQUEMENT)
    // =========================================================
    [HttpGet("all")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<Ticket>>> GetAllTickets()
    {
        _logger.LogInformation("📥 GET All Tickets (Admin)");

        var tickets = await _db.Tickets
            .Include(t => t.Reservation)
                .ThenInclude(r => r.Event)
                    .ThenInclude(e => e.Venue)
            .Include(t => t.Seat)
            .AsNoTracking()
            .ToListAsync();

        // Tri en mémoire (SQLite + DateTimeOffset)
        tickets = tickets.OrderByDescending(t => t.IssuedAt).ToList();

        _logger.LogInformation($"✅ Found {tickets.Count} ticket(s)");

        return Ok(tickets);
    }

    // =========================================================
    // GET /api/Tickets/by-reservation/{reservationId} (NOUVEAU - SÉCURISÉ)
    // =========================================================
    [HttpGet("by-reservation/{reservationId:guid}")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<Ticket>>> GetTicketsByReservation(Guid reservationId)
    {
        var userId = GetCurrentUserId();
        var userRole = GetCurrentUserRole();

        _logger.LogInformation($"📥 GET Tickets for reservation {reservationId} by user {userId}");

        // Vérifier que la réservation appartient à l'utilisateur (ou que c'est un Admin)
        var reservation = await _db.Reservations.FindAsync(reservationId);

        if (reservation == null)
        {
            return NotFound("Réservation introuvable");
        }

        if (reservation.UserId != userId && userRole != "Admin")
        {
            _logger.LogWarning($"❌ User {userId} tried to access tickets from reservation {reservationId} (owner: {reservation.UserId})");
            return Forbid();
        }

        var tickets = await _db.Tickets
            .Include(t => t.Reservation)
                .ThenInclude(r => r.Event)
                    .ThenInclude(e => e.Venue)
            .Include(t => t.Seat)
            .Where(t => t.ReservationId == reservationId)
            .AsNoTracking()
            .ToListAsync();

        _logger.LogInformation($"✅ Found {tickets.Count} ticket(s)");

        return Ok(tickets);
    }

    // =========================================================
    // GET /api/Tickets/details/{id} - Détails d'un ticket (NOUVEAU - SÉCURISÉ)
    // =========================================================
    [HttpGet("details/{id:guid}")]
    [Authorize]
    public async Task<ActionResult<Ticket>> GetTicketDetails(Guid id)
    {
        var userId = GetCurrentUserId();
        var userRole = GetCurrentUserRole();

        var ticket = await _db.Tickets
            .Include(t => t.Reservation)
                .ThenInclude(r => r.Event)
                    .ThenInclude(e => e.Venue)
            .Include(t => t.Seat)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null)
        {
            return NotFound();
        }

        // Vérifier que le ticket appartient à l'utilisateur (ou que c'est un Admin)
        if (ticket.Reservation?.UserId != userId && userRole != "Admin")
        {
            _logger.LogWarning($"❌ User {userId} tried to access ticket {id}");
            return Forbid();
        }

        return Ok(ticket);
    }

    // =========================================================
    // POST /api/Tickets/{id}/redeem - Valider un ticket (NOUVEAU - ADMIN/ORGA)
    // =========================================================
    [HttpPost("{id:guid}/redeem")]
    [Authorize(Roles = "Admin,Organisateur")]
    public async Task<IActionResult> RedeemTicket(Guid id)
    {
        var userId = GetCurrentUserId();

        _logger.LogInformation($"🎫 Redeeming ticket {id} by user {userId}");

        var ticket = await _db.Tickets
            .Include(t => t.Reservation)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null)
        {
            return NotFound("Ticket introuvable");
        }

        if (ticket.Redeemed)
        {
            return BadRequest("Ce ticket a déjà été utilisé");
        }

        ticket.Redeemed = true;
        ticket.RedeemedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        _logger.LogInformation($"✅ Ticket {id} redeemed successfully");

        return Ok(new { message = "Ticket validé avec succès", ticket });
    }

    // =========================================================
    // Helper methods
    // =========================================================
    private Guid? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
            return null;
        return userId;
    }

    private string? GetCurrentUserRole()
    {
        return User.FindFirst(ClaimTypes.Role)?.Value;
    }
}

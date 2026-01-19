using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using System.Security.Claims;

using MisterTicket1.Data;
using MisterTicket1.Enums;
using MisterTicket1.Models;

using QRCoder;
using System.Drawing;
using System.Drawing.Imaging;

using iTextSharp.text;
using iTextSharp.text.pdf;
using MisterTicket1.Models.MisterTicket1.Models;

namespace MisterTicket1.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReservationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ReservationsController> _logger;
    private static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(10);

    public ReservationsController(AppDbContext db, IWebHostEnvironment env, ILogger<ReservationsController> logger)
    {
        _db = db;
        _env = env;
        _logger = logger;
    }

    // ====== DTOs internes (forme du JSON de cette API) ======
    public sealed class CreateReservationRequest
    {
        public Guid EventId { get; set; }
        public List<Guid>? SeatIds { get; set; }
        public List<SeatPick>? Seats { get; set; }
    }

    public sealed class SeatPick
    {
        public string Row { get; set; } = "";
        public int Number { get; set; }
    }

    public sealed record ConfirmRequest(decimal AmountPaid);

    public sealed record ReservationSeatView(string Row, int Number, decimal UnitPrice);

    public sealed record ReservationView(
        Guid Id,
        Guid EventId,
        ReservationStatus Status,
        DateTimeOffset? ExpiresAt,
        IEnumerable<ReservationSeatView> Seats
    );

    // ========= LISTE / DETAILS =========

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ReservationView>>> List([FromQuery] Guid? eventId)
    {
        var q = _db.Reservations
            .Include(r => r.Lines).ThenInclude(l => l.Seat)
            .AsNoTracking();

        if (eventId.HasValue)
            q = q.Where(r => r.EventId == eventId.Value);

        var list = await q.ToListAsync();

        var data = list
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ReservationView(
                r.Id,
                r.EventId,
                r.Status,
                r.ExpiresAt,
                r.Lines.Select(l => new ReservationSeatView(
                    l.Seat != null ? l.Seat.Row : "?",
                    l.Seat?.Number ?? 0,
                    l.UnitPrice
                ))
            ))
            .ToList();

        return Ok(data);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ReservationView>> Get(Guid id)
    {
        var r = await _db.Reservations
            .Include(x => x.Lines).ThenInclude(l => l.Seat)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (r is null) return NotFound();

        var seats = r.Lines.Select(l => new ReservationSeatView(
            l.Seat != null ? l.Seat.Row : "?",
            l.Seat?.Number ?? 0,
            l.UnitPrice
        ));

        return new ReservationView(r.Id, r.EventId, r.Status, r.ExpiresAt, seats);
    }

    // ========= CRÉATION =========

    [HttpPost]
    [Authorize] // ✅ Maintenant authentifié
    public async Task<ActionResult<ReservationView>> Create([FromBody] CreateReservationRequest req)
    {
        var hasIds = req.SeatIds is { Count: > 0 };
        var hasRowNum = req.Seats is { Count: > 0 };

        if (!hasIds && !hasRowNum)
            return BadRequest("Aucun siège demandé.");

        if (req.EventId == Guid.Empty)
            return BadRequest("EventId manquant.");

        // ✅ Récupérer l'utilisateur connecté
        var userId = GetCurrentUserId();
        var userName = User.Identity?.Name ?? "Utilisateur";

        _logger.LogInformation($"📝 Création réservation pour user {userId} ({userName})");

        var evnt = await _db.Events
            .Include(e => e.Venue)
            .FirstOrDefaultAsync(e => e.Id == req.EventId);

        if (evnt is null)
            return BadRequest("Événement inexistant.");

        List<Guid> seatIds = new();

        if (hasIds)
            seatIds.AddRange(req.SeatIds!);

        if (hasRowNum)
        {
            var rowNums = req.Seats!;
            var allSeats = await _db.Seats
                .Where(s => s.VenueId == evnt.VenueId)
                .Select(s => new { s.Id, s.Row, s.Number })
                .ToListAsync();

            foreach (var pick in rowNums)
            {
                var match = allSeats.FirstOrDefault(s => s.Row == pick.Row && s.Number == pick.Number);
                if (match is null)
                    return BadRequest($"Siège {pick.Row}{pick.Number} introuvable pour ce lieu.");

                seatIds.Add(match.Id);
            }
        }

        var seatsList = await _db.Seats
            .Where(s => seatIds.Contains(s.Id))
            .Include(s => s.PricingZone)
            .ToListAsync();

        if (seatsList.Count != seatIds.Count)
            return BadRequest("Certains sièges n'existent pas.");

        if (seatsList.Any(s => s.VenueId != evnt.VenueId))
            return BadRequest("Des sièges ne correspondent pas au lieu de l'événement.");

        if (seatsList.Any(s => s.State == SeatState.Paid))
            return Conflict("Certains sièges sont déjà vendus.");

        decimal UnitPrice(Seat s) => s.PricingZone?.Price ?? 0m;

        using var trx = await _db.Database.BeginTransactionAsync();
        try
        {
            var reservation = new Reservation
            {
                EventId = evnt.Id,
                UserId = userId, // ✅ Lier à l'utilisateur
                Status = ReservationStatus.Pending,
                ExpiresAt = DateTimeOffset.UtcNow.Add(HoldDuration),
                CreatedAt = DateTimeOffset.UtcNow,
                Lines = seatsList.Select(s => new ReservationSeat
                {
                    SeatId = s.Id,
                    UnitPrice = UnitPrice(s)
                }).ToList()
            };

            _db.Reservations.Add(reservation);
            await _db.SaveChangesAsync();
            await trx.CommitAsync();

            var seatsView = reservation.Lines.Select(l =>
            {
                var seat = seatsList.First(s => s.Id == l.SeatId);
                return new ReservationSeatView(seat.Row, seat.Number, l.UnitPrice);
            });

            var view = new ReservationView(
                reservation.Id,
                reservation.EventId,
                reservation.Status,
                reservation.ExpiresAt,
                seatsView);

            return CreatedAtAction(nameof(Get), new { id = reservation.Id }, view);
        }
        catch
        {
            await trx.RollbackAsync();
            return StatusCode(500, "Échec de la réservation.");
        }
    }

    // ========= CONFIRMATION PAIEMENT =========

    [HttpPost("{id:guid}/confirm")]
    [Authorize] // ✅ Authentifié
    public async Task<IActionResult> Confirm(Guid id, [FromBody] ConfirmRequest body)
    {
        var userId = GetCurrentUserId();
        var userName = User.Identity?.Name ?? "Utilisateur";

        var r = await _db.Reservations
            .Include(x => x.Lines).ThenInclude(l => l.Seat)
            .Include(x => x.Event).ThenInclude(e => e.Venue)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (r is null) return NotFound("Réservation introuvable.");

        // ✅ Vérifier que la réservation appartient à l'utilisateur
        if (r.UserId != userId)
            return Forbid("Cette réservation ne vous appartient pas.");

        if (r.Status != ReservationStatus.Pending)
            return Conflict("Statut non confirmable.");

        r.Status = ReservationStatus.Paid;

        foreach (var l in r.Lines)
            if (l.Seat is not null)
                l.Seat.State = SeatState.Paid;

        await _db.SaveChangesAsync();

        // 🎟 Génération du ticket
        var ticketId = await GenerateTicketPdfAsync(r, userName);

        _logger.LogInformation($"✅ Ticket {ticketId} généré pour {userName}");

        return Ok(new
        {
            message = "Paiement confirmé, ticket généré.",
            ticketId
        });
    }

    // ========= ANNULATION =========

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var r = await _db.Reservations
            .Include(x => x.Lines).ThenInclude(l => l.Seat)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (r is null) return NotFound();
        if (r.Status == ReservationStatus.Paid)
            return Conflict("Impossible d'annuler une réservation payée.");

        r.Status = ReservationStatus.Cancelled;

        foreach (var l in r.Lines)
            if (l.Seat.State == SeatState.Reserved)
                l.Seat.State = SeatState.Free;

        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("sweep-expired")]
    public async Task<IActionResult> SweepExpired()
    {
        var now = DateTimeOffset.UtcNow;
        var expired = await _db.Reservations
            .Include(r => r.Lines).ThenInclude(l => l.Seat)
            .Where(r => r.Status == ReservationStatus.Pending &&
                        r.ExpiresAt != null &&
                        r.ExpiresAt < now)
            .ToListAsync();

        foreach (var r in expired)
        {
            r.Status = ReservationStatus.Expired;
            foreach (var l in r.Lines)
                if (l.Seat.State == SeatState.Reserved)
                    l.Seat.State = SeatState.Free;
        }

        var count = await _db.SaveChangesAsync();
        return Ok(new { updated = count, reservations = expired.Count });
    }

    // ========= GÉNÉRATION TICKET (QR + PDF) =========

    private async Task<Guid> GenerateTicketPdfAsync(Reservation r, string buyerName)
    {
        var firstLine = r.Lines.FirstOrDefault();
        var firstSeat = firstLine?.Seat;
        var seatLabel = firstSeat is null ? "N/A" : $"{firstSeat.Row}{firstSeat.Number}";

        // ✅ Code QR simplifié
        var code = $"TICKET-{r.Id.ToString().Substring(0, 8)}";

        _logger.LogInformation($"📱 Génération QR Code : {code}");

        using var qrGen = new QRCodeGenerator();
        using var qrData = qrGen.CreateQrCode(code, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new QRCode(qrData);
        using Bitmap qrBitmap = qrCode.GetGraphic(20);
        using var ms = new MemoryStream();
        qrBitmap.Save(ms, ImageFormat.Png);
        var qrBytes = ms.ToArray();

        var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        var ticketsDir = Path.Combine(webRoot, "tickets");
        Directory.CreateDirectory(ticketsDir);

        var ticket = new Ticket
        {
            ReservationId = r.Id,
            SeatId = firstSeat?.Id ?? Guid.Empty,
            Code = code, // ✅ Code court et lisible
            IssuedAt = DateTimeOffset.UtcNow,
            BuyerName = buyerName // ✅ Vrai nom de l'utilisateur
        };

        var pdfFileName = $"ticket_{ticket.Id}.pdf";
        var pdfPath = Path.Combine(ticketsDir, pdfFileName);

        using (var fs = new FileStream(pdfPath, FileMode.Create, FileAccess.Write))
        {
            var doc = new Document(PageSize.A5, 20, 20, 20, 20);
            PdfWriter.GetInstance(doc, fs);
            doc.Open();

            var fontTitle = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 18);
            var fontNormal = FontFactory.GetFont(FontFactory.HELVETICA, 12);

            doc.Add(new Paragraph("🎟️ MisterTicket", fontTitle));
            doc.Add(new Paragraph(" ", fontNormal));

            doc.Add(new Paragraph($"Titulaire  : {buyerName}", fontNormal));
            doc.Add(new Paragraph(" ", fontNormal));

            doc.Add(new Paragraph($"Événement : {r.Event?.Name}", fontNormal));
            doc.Add(new Paragraph($"Date      : {r.Event?.Date.LocalDateTime:dd/MM/yyyy HH:mm}", fontNormal));
            doc.Add(new Paragraph($"Lieu      : {r.Event?.Venue?.Name}", fontNormal));
            doc.Add(new Paragraph($"Siège     : {seatLabel}", fontNormal));
            doc.Add(new Paragraph(" ", fontNormal));

            doc.Add(new Paragraph("Code billet :", fontNormal));
            doc.Add(new Paragraph(code, fontNormal));
            doc.Add(new Paragraph(" ", fontNormal));
            doc.Add(new Paragraph("Présentez ce QR Code à l'entrée :", fontNormal));
            doc.Add(new Paragraph(" ", fontNormal));

            var qrImg = iTextSharp.text.Image.GetInstance(qrBytes);
            qrImg.ScaleAbsolute(120f, 120f);
            qrImg.Alignment = Element.ALIGN_CENTER;
            doc.Add(qrImg);

            doc.Close();
        }

        ticket.PdfPath = pdfPath;

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync();

        return ticket.Id;
    }

    // ========= HELPER =========

    private Guid? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
            return null;
        return userId;
    }
}

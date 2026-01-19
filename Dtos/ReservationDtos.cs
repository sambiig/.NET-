using MisterTicket1.Enums;
namespace MisterTicket1.Dtos;


public sealed class CreateReservationRequest
{
    public Guid EventId { get; set; }

    // Ancien format (toujours supporté)
    public List<Guid>? SeatIds { get; set; }

    // Nouveau format (ce que le front envoie)
    public List<SeatPick>? Seats { get; set; }
}

public sealed class SeatPick
{
    public string Row { get; set; } = "";
    public int Number { get; set; }
}

public sealed record ConfirmRequest(decimal AmountPaid);

// Réponse simple pour l’UI
public sealed record ReservationView(
    Guid Id,
    Guid EventId,
    MisterTicket1.Enums.ReservationStatus Status,
    DateTimeOffset? ExpiresAt,
    IEnumerable<object> Seats // { Row, Number, UnitPrice }
);

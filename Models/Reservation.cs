using MisterTicket1.Enums;


namespace MisterTicket1.Models;

public class Reservation
{
    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public AppUser? User { get; set; }
    public Guid EventId { get; set; }
    public Event Event { get; set; } = default!;
    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresAt { get; set; }

    public ICollection<ReservationSeat> Lines { get; set; } = [];
}

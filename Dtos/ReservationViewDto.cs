namespace MisterTicket1.Dtos;
using MisterTicket1.Enums;

public sealed class ReservationSeatDto
{
    public string Row { get; set; } = "";
    public int Number { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class ReservationViewDto
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public ReservationStatus Status { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public List<ReservationSeatDto> Seats { get; set; } = new();
}

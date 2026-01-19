using MisterTicket1.Enums;

namespace MisterTicket1.Dtos;

public sealed class SeatDto
{
    public Guid Id { get; set; }
    public string Row { get; set; } = "A";
    public int Number { get; set; }
    public SeatState State { get; set; }
 
    public Guid VenueId { get; set; }
 
    public decimal? UnitPrice { get; set; }
}

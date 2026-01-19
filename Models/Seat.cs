using MisterTicket1.Enums;

namespace MisterTicket1.Models;

public class Seat
{
    public Guid Id { get; set; }
    public string Row { get; set; } = default!;
    public int Number { get; set; }

    public SeatState State { get; set; } = SeatState.Free;

    public Guid VenueId { get; set; }
    public Venue? Venue { get; set; }

    public Guid? PricingZoneId { get; set; }     // nullable = siège sans zone possible
    public PricingZone? PricingZone { get; set; }
}

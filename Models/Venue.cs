namespace MisterTicket1.Models
{
    public class Venue // Stade/Salle
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = default!;
        public int Capacity { get; set; }
        public ICollection<PricingZone> Zones { get; set; } = [];
        public ICollection<Seat> Seats { get; set; } = [];
        public string? Address { get; set; }
    }
}

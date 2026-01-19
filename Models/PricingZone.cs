namespace MisterTicket1.Models
{
    public class PricingZone
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = default!;
        public string ColorHex { get; set; } = "#4CAF50";
        public decimal Price { get; set; }

        public Guid VenueId { get; set; }
        public Venue? Venue { get; set; }

        public ICollection<Seat> Seats { get; set; } = new List<Seat>(); // <- pour le .WithMany(z => z.Seats)
    }
}


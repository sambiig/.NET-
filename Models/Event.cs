namespace MisterTicket1.Models
{
    public class Event
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = default!;
        public DateTimeOffset Date { get; set; }
        public string? Description { get; set; }

        public Guid VenueId { get; set; }
        public Venue? Venue { get; set; }

        public string? ImageUrl { get; set; }
    }
}

using System;

namespace MisterTicket1.Dtos
{
    public class TicketListItemDto
    {
        public Guid Id { get; set; }
        public Guid ReservationId { get; set; }
        public Guid EventId { get; set; }

        public string EventName { get; set; } = string.Empty;
        public DateTimeOffset EventDate { get; set; }

        public string VenueName { get; set; } = string.Empty;

        // Ex: ["B5", "B6"]
        public List<string> Seats { get; set; } = new();

        public bool Redeemed { get; set; }
        public DateTimeOffset IssuedAt { get; set; }
    }
}

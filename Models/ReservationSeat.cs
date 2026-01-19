namespace MisterTicket1.Models
{
    public class ReservationSeat
    {
        public Guid ReservationId { get; set; }
        public Reservation Reservation { get; set; } = default!;
        public Guid SeatId { get; set; }
        public Seat Seat { get; set; } = default!;
        public decimal UnitPrice { get; set; }
    }
}

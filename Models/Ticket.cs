namespace MisterTicket1.Models
{
    namespace MisterTicket1.Models
    {
        public class Ticket
        {
            public Guid Id { get; set; } = Guid.NewGuid();

            // 🔗 Réservation liée
            public Guid ReservationId { get; set; }
            public Reservation? Reservation { get; set; }

            // Optionnel : si un ticket est lié à UN siège précis
            // Pour un ticket "par réservation", on peut le laisser nullable.
            public Guid? SeatId { get; set; }
            public Seat? Seat { get; set; }

            // 🔢 Contenu encodé dans le QR (par ex: "TICKET:{ReservationId}" ou "TICKET:{Id}")
            public string Code { get; set; } = string.Empty;

            // 🕒 Date d’émission
            public DateTimeOffset IssuedAt { get; set; } = DateTimeOffset.UtcNow;

            // ✅ Validé à l’entrée ?
            public bool Redeemed { get; set; }
            public DateTimeOffset? RedeemedAt { get; set; }

            // 🖼️ (optionnel) stockage brute du PNG QR si tu veux
            public string? QrImagePath { get; set; }

            // 📄 Chemin du PDF généré (ex: "tickets/ticket_xxx.pdf")
            public string? PdfPath { get; set; }

            // 👤 (optionnel) nom de l’acheteur si tu veux l’afficher dans le PDF
            public string BuyerName { get; set; } = "Inconnu";
        }
    }


}

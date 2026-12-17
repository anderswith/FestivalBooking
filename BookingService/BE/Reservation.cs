namespace BookingService.BE;

public class Reservation
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public ReservationStatus Status { get; set; }
    
    // Betalings-ID'et kendes først, når betalingsservicen har svaret.
    public Guid? PaymentId { get; set; }

    // Betalingen kan ændre status, selv om reservationen er udløbet.
    public PaymentStatus PaymentStatus { get; set; }
}
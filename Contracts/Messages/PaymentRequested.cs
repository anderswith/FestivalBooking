namespace Contracts.Messages;

// Bookingservicen sender denne besked for at starte en betaling.
public record PaymentRequested(
    Guid ReservationId,
    decimal Amount);
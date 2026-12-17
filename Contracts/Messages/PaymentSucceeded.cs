namespace Contracts.Messages;

// Betalingsservicen sender denne besked, når betalingen er gennemført.
public record PaymentSucceeded(
    Guid ReservationId,
    Guid PaymentId);
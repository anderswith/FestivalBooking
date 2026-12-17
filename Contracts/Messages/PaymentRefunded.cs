namespace Contracts.Messages;

// Betalingsservicen bekræfter, at betalingen er tilbagebetalt.
public record PaymentRefunded(
    Guid ReservationId,
    Guid PaymentId);
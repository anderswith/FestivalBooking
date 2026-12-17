namespace Contracts.Messages;

// Bookingservicen beder om at tilbagebetale en bestemt betaling.
public record RefundRequested(
    Guid ReservationId,
    Guid PaymentId);
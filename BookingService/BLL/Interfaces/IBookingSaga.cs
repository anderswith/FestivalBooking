using BookingService.BE;
using Contracts.Messages;

namespace BookingService.BLL.Interfaces;

public interface IBookingSaga
{
    Task<Reservation> StartAsync(
        Guid customerId,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken = default);
    
    Task HandlePaymentSucceededAsync(
        PaymentSucceeded message,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
    
    void HandlePaymentRefunded(PaymentRefunded message);
}
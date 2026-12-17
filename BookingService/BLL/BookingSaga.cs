using BookingService.BE;
using BookingService.BLL.Interfaces;
using Contracts.Messages;
using FestivalBooking.BookingService.BLL.Interfaces;

namespace FestivalBooking.BookingService.BLL;

public class BookingSaga : IBookingSaga
{
    private readonly IReservationLogic _reservationLogic;
    private readonly IMessagePublisher _messagePublisher;

    public BookingSaga(
        IReservationLogic reservationLogic,
        IMessagePublisher messagePublisher)
    {
        _reservationLogic = reservationLogic;
        _messagePublisher = messagePublisher;
    }

    public async Task<Reservation> StartAsync(
        Guid customerId,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken = default)
    {
        // Reservér først en billet.
        // Hvis der er udsolgt, stopper Create() med en exception.
        var reservation = _reservationLogic.Create(
            customerId, expiresAt);

        // Vi bruger en fast billetpris på 100 i vores simulation.
        var paymentRequest = new PaymentRequested(
            reservation.Id, 100m);

        // Reservationens ID følger med, så betalingssvar senere
        // kan forbindes med den rigtige reservation.
        await _messagePublisher.PublishAsync(
            paymentRequest, cancellationToken);

        return reservation;
    }
    
    
    public async Task HandlePaymentSucceededAsync(
        PaymentSucceeded message,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var reservation = _reservationLogic.GetById(message.ReservationId);

        if (reservation is null)
            throw new InvalidOperationException("Reservationen blev ikke fundet.");

        // Vores eksempel tillader kun én betaling pr. reservation.
        if (reservation.PaymentId.HasValue &&
            reservation.PaymentId.Value != message.PaymentId)
        {
            throw new InvalidOperationException(
                "Reservationen er knyttet til en anden betaling.");
        }

        // Et gentaget svar må ikke ændre en afsluttet betalingsbehandling.
        if (reservation.PaymentStatus == PaymentStatus.Paid ||
            reservation.PaymentStatus == PaymentStatus.Refunded)
        {
            return;
        }

        reservation.PaymentId = message.PaymentId;

        if (reservation.PaymentStatus != PaymentStatus.RefundPending)
        {
            // Confirm kontrollerer fristen under repository'ets lås.
            if (_reservationLogic.Confirm(reservation, now))
            {
                reservation.PaymentStatus = PaymentStatus.Paid;
                return;
            }

            // Betalingen kom for sent. Reservationen forbliver udløbet.
            reservation.PaymentStatus = PaymentStatus.RefundPending;
        }

        // Hvis en tidligere publicering fejlede, kan et genleveret
        // betalingssvar forsøge igen. PaymentLogic genkender gentagne refunds.
        await _messagePublisher.PublishAsync(
            new RefundRequested(reservation.Id, message.PaymentId),
            cancellationToken);
    }
    
    public void HandlePaymentRefunded(PaymentRefunded message)
    {
        var reservation = _reservationLogic.GetById(message.ReservationId);

        if (reservation is null)
            throw new InvalidOperationException("Reservationen blev ikke fundet.");

        // Bekræftelsen skal vedrøre den betaling, vi kender.
        if (reservation.PaymentId != message.PaymentId)
        {
            throw new InvalidOperationException(
                "Betalings-ID'et passer ikke til reservationen.");
        }

        // Gentagne bekræftelser ændrer ikke resultatet.
        if (reservation.PaymentStatus == PaymentStatus.Refunded)
            return;

        // Vi accepterer kun bekræftelsen, hvis en tilbagebetaling afventes.
        if (reservation.PaymentStatus != PaymentStatus.RefundPending)
        {
            throw new InvalidOperationException(
                "Reservationen afventer ikke tilbagebetaling.");
        }

        reservation.PaymentStatus = PaymentStatus.Refunded;
    }
}
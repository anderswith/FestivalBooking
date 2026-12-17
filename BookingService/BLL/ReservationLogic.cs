using BookingService.BE;
using FestivalBooking.BookingService.BLL.Interfaces;
using BookingService.DAL.Repositories.Interfaces;

namespace FestivalBooking.BookingService.BLL;

public class ReservationLogic : IReservationLogic
{
    private readonly IReservationRepository _repository;
    private const int TicketCapacity = 2;
    
    public ReservationLogic(IReservationRepository repository)
    {
        _repository = repository;
    }
    
    public Reservation Create(
        Guid customerId,
        DateTimeOffset expiresAt)
    {
        
        var reservation = new Reservation
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            ExpiresAt = expiresAt,
            Status = ReservationStatus.PendingPayment,
            PaymentStatus = PaymentStatus.Pending
        };
        
        // Repository'et kontrollerer plads og gemmer reservationen samlet.
        if (!_repository.TryAdd(reservation, TicketCapacity))
        {
            throw new InvalidOperationException(
                "Der er ingen ledige billetter.");
        }

        return reservation;
    }

    public bool Confirm(
        Reservation reservation,
        DateTimeOffset now)
    {
        return _repository.TryConfirm(reservation.Id, now);
    }

    public bool Expire(
        Reservation reservation,
        DateTimeOffset now)
    {
        if (reservation.Status != ReservationStatus.PendingPayment)
            return false;

        if (now < reservation.ExpiresAt)
            return false;

        reservation.Status = ReservationStatus.Expired;
        return true;
    }
    
    public Reservation? GetById(Guid id)
    {
        return _repository.GetById(id);
    }
    public int ExpirePending(DateTimeOffset now)
    {
        return _repository.ExpirePending(now);
    }
    
    
}
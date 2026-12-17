using BookingService.BE;

namespace FestivalBooking.BookingService.BLL.Interfaces;

public interface IReservationLogic
{
    Reservation Create(Guid customerId, DateTimeOffset expiresAt);
    bool Confirm(Reservation reservation, DateTimeOffset now);
    bool Expire(Reservation reservation, DateTimeOffset now);
    Reservation? GetById(Guid id);
    int ExpirePending(DateTimeOffset now);
}
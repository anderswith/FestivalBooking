using BookingService.BE;

namespace BookingService.DAL.Repositories.Interfaces;

public interface IReservationRepository
{
    bool TryAdd(Reservation reservation, int capacity);
    Reservation? GetById(Guid id);
    IReadOnlyList<Reservation> GetAll();
    int ExpirePending(DateTimeOffset now);
    bool TryConfirm(Guid reservationId, DateTimeOffset now);

}
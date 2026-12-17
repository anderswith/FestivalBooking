using BookingService.BE;
using BookingService.DAL.Repositories.Interfaces;

namespace BookingService.DAL.Repositories;

public class ReservationRepository : IReservationRepository
{
    private readonly List<Reservation> _reservations = [];
    private readonly object _lock = new();

    public bool TryAdd(Reservation reservation, int capacity)
    {
        lock (_lock)
        {
            // Både afventende og bekræftede reservationer optager en billet.
            // Udløbne reservationer optager ingen billet.
            var occupiedTickets = _reservations.Count(existing =>
                existing.Status == ReservationStatus.PendingPayment ||
                existing.Status == ReservationStatus.Confirmed);

            if (occupiedTickets >= capacity)
                return false;

            // Kontrol og tilføjelse sker under samme lås.
            // Et andet kald må først kontrollere beholdningen bagefter.
            _reservations.Add(reservation);

            return true;
        }
    }

    public Reservation? GetById(Guid id)
    {
        lock (_lock)
        {
            return _reservations.FirstOrDefault(
                reservation => reservation.Id == id);
        }
    }

    public IReadOnlyList<Reservation> GetAll()
    {
        lock (_lock)
        {
            // Returnér en kopi af listen, så den interne liste
            // ikke ændres, mens andre gennemgår resultatet.
            return _reservations.ToList();
        }
    }
    
    public int ExpirePending(DateTimeOffset now)
    {
        lock (_lock)
        {
            var expiredCount = 0;

            foreach (var reservation in _reservations)
            {
                // Bekræftede og allerede udløbne reservationer bevares.
                if (reservation.Status != ReservationStatus.PendingPayment)
                    continue;

                if (now < reservation.ExpiresAt)
                    continue;

                reservation.Status = ReservationStatus.Expired;
                expiredCount++;
            }

            return expiredCount;
        }
    }
    
    public bool TryConfirm(Guid reservationId, DateTimeOffset now)
    {
        lock (_lock)
        {
            var reservation = _reservations.FirstOrDefault(
                existing => existing.Id == reservationId);

            if (reservation is null)
                return false;

            if (reservation.Status != ReservationStatus.PendingPayment)
                return false;

            // Kontrollér selve fristen, også hvis baggrundsopgaven
            // endnu ikke har nået at markere reservationen som udløbet.
            if (now >= reservation.ExpiresAt)
            {
                reservation.Status = ReservationStatus.Expired;
                return false;
            }

            // Samme lås beskytter bekræftelse, automatisk udløb
            // og kontrollen af ledige billetter.
            reservation.Status = ReservationStatus.Confirmed;
            return true;
        }
    }
}
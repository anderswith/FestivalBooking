using BookingService.BE;
using FestivalBooking.BookingService.BLL;
using NUnit.Framework;
using BookingService.DAL.Repositories;

namespace Tests;

public class ReservationLogicTests
{
    [TestCase(-1, true, ReservationStatus.Confirmed)]
    [TestCase(0, false, ReservationStatus.Expired)]
    [TestCase(1, false, ReservationStatus.Expired)]
    public void Confirm_ChecksExpirationTime(
        int secondsFromExpiration,
        bool expectedResult,
        ReservationStatus expectedStatus)
    {
        // Arrange: Opret en reservation med et fast udløbstidspunkt.
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);
        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var reservation = logic.Create(Guid.NewGuid(), expiresAt);
        var now = expiresAt.AddSeconds(secondsFromExpiration);

        // Act: Forsøg at bekræfte reservationen.
        var result = logic.Confirm(reservation, now);

        // Assert: Kontrollér resultat og status.
        Assert.That(result, Is.EqualTo(expectedResult));
        Assert.That(reservation.Status, Is.EqualTo(expectedStatus));
    }
    
    
    [TestCase(-1, false, ReservationStatus.PendingPayment)]
    [TestCase(0, true, ReservationStatus.Expired)]
    [TestCase(1, true, ReservationStatus.Expired)]
    public void Expire_ChecksExpirationTime(
        int secondsFromExpiration,
        bool expectedResult,
        ReservationStatus expectedStatus)
    {
        // Arrange
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);
        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var reservation = logic.Create(Guid.NewGuid(), expiresAt);
        var now = expiresAt.AddSeconds(secondsFromExpiration);

        // Act
        var result = logic.Expire(reservation, now);

        // Assert
        Assert.That(result, Is.EqualTo(expectedResult));
        Assert.That(reservation.Status, Is.EqualTo(expectedStatus));
    }
    
    [Test]
    public void Expire_WhenReservationIsConfirmed_KeepsConfirmedStatus()
    {
        // Arrange
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);
        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var reservation = logic.Create(Guid.NewGuid(), expiresAt);
        // Bekræft reservationen før fristen, så kunden har sikret sin billet.
        logic.Confirm(reservation, expiresAt.AddSeconds(-1));

        // Act
        // Forsøg at udløbe den efter fristen.
        // En allerede bekræftet reservation skal beholde sin status.
        var result = logic.Expire(
            reservation,
            expiresAt.AddSeconds(1));

        // Assert
        Assert.That(result, Is.False);
        Assert.That(
            reservation.Status,
            Is.EqualTo(ReservationStatus.Confirmed));
    }
    
    [Test]
    public void Create_SavesReservationWithExpectedValues()
    {
        // Arrange
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);

        var customerId = Guid.NewGuid();
        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        // Act
        var reservation = logic.Create(customerId, expiresAt);

        // Hent reservationen gennem repository'et for at kontrollere lagringen.
        var savedReservation = repository.GetById(reservation.Id);

        // Assert
        Assert.That(savedReservation, Is.Not.Null);
        Assert.That(reservation.Id, Is.Not.EqualTo(Guid.Empty));
        Assert.That(savedReservation!.CustomerId, Is.EqualTo(customerId));
        Assert.That(savedReservation.ExpiresAt, Is.EqualTo(expiresAt));
        Assert.That(
            savedReservation.Status,
            Is.EqualTo(ReservationStatus.PendingPayment));

        Assert.That(repository.GetAll(), Has.Count.EqualTo(1));
    }
    
    [Test]
    public async Task Create_WhenThreeCustomersReserveConcurrently_OnlyTwoSucceed()
    {
        // Arrange: Alle kunder bruger samme lager, som i den kørende service.
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(5);

        // Hold forsøgene tilbage, indtil alle tre er oprettet.
        var startSignal = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<bool> TryReserveAsync()
        {
            await startSignal.Task;

            try
            {
                logic.Create(Guid.NewGuid(), expiresAt);
                return true;
            }
            catch (InvalidOperationException)
            {
                // Udsolgt er det forventede resultat for den tredje kunde.
                return false;
            }
        }

        var attempts = Enumerable.Range(0, 3)
            .Select(_ => Task.Run(TryReserveAsync))
            .ToArray();

        // Act: Frigiv alle tre forsøg, og vent på deres resultater.
        startSignal.SetResult(true);
        var results = await Task.WhenAll(attempts);

        // Assert: To kunder får en reservation, og én bliver afvist.
        Assert.That(results.Count(success => success), Is.EqualTo(2));
        Assert.That(results.Count(success => !success), Is.EqualTo(1));
        Assert.That(repository.GetAll(), Has.Count.EqualTo(2));
    }
    
    [Test]
    public void Create_WhenOneReservationHasExpired_AllowsAnotherReservation()
    {
        // Arrange: Reservér begge billetter.
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);

        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var firstReservation = logic.Create(Guid.NewGuid(), expiresAt);
        logic.Create(Guid.NewGuid(), expiresAt.AddMinutes(5));

        // Act: Lad den første reservation udløbe ved dens tidsfrist.
        var expired = logic.Expire(firstReservation, expiresAt);

        // Den frigivne billet kan nu reserveres af en anden kunde.
        var newCustomerId = Guid.NewGuid();
        var newReservation = logic.Create(
            newCustomerId,
            expiresAt.AddMinutes(5));

        // Assert
        Assert.That(expired, Is.True);
        Assert.That(
            firstReservation.Status,
            Is.EqualTo(ReservationStatus.Expired));

        Assert.That(newReservation.CustomerId, Is.EqualTo(newCustomerId));
        Assert.That(
            newReservation.Status,
            Is.EqualTo(ReservationStatus.PendingPayment));

        // Vi beholder den udløbne reservation som historik.
        // Derfor er der tre gemte reservationer, men kun to optagne billetter.
        var reservations = repository.GetAll();

        Assert.That(reservations, Has.Count.EqualTo(3));

        var occupiedTickets = reservations.Count(reservation =>
            reservation.Status == ReservationStatus.PendingPayment ||
            reservation.Status == ReservationStatus.Confirmed);

        Assert.That(occupiedTickets, Is.EqualTo(2));
    }
    
    [Test]
    public void ExpirePending_OnlyExpiresReservationsWhoseDeadlineHasPassed()
    {
        // Arrange: Den ene frist er nået, den anden ligger i fremtiden.
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);

        var now = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var firstReservation = logic.Create(Guid.NewGuid(), now);
        var secondReservation = logic.Create(
            Guid.NewGuid(), now.AddMinutes(1));

        // Act
        var expiredCount = logic.ExpirePending(now);

        // Assert: Kun reservationen med den nåede frist ændres.
        Assert.That(expiredCount, Is.EqualTo(1));
        Assert.That(
            firstReservation.Status,
            Is.EqualTo(ReservationStatus.Expired));
        Assert.That(
            secondReservation.Status,
            Is.EqualTo(ReservationStatus.PendingPayment));
    }
}
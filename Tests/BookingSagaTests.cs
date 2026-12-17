using BookingService.BE;
using BookingService.DAL.Repositories;
using Contracts.Messages;
using FestivalBooking.BookingService.BLL;
using FestivalBooking.BookingService.BLL.Interfaces;
using NUnit.Framework;

namespace Tests;

public class BookingSagaTests
{
    [TestCase(-1, ReservationStatus.Confirmed, PaymentStatus.Paid, 0)]
    [TestCase(0, ReservationStatus.Expired, PaymentStatus.RefundPending, 1)]
    [TestCase(1, ReservationStatus.Expired, PaymentStatus.RefundPending, 1)]
    public async Task HandlePaymentSucceeded_ChecksReservationDeadline(
        int secondsFromExpiration,
        ReservationStatus expectedReservationStatus,
        PaymentStatus expectedPaymentStatus,
        int expectedRefundRequests)
    {
        // Arrange
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);
        var publisher = new FakeMessagePublisher();
        var saga = new BookingSaga(logic, publisher);

        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var reservation = logic.Create(Guid.NewGuid(), expiresAt);
        var paymentId = Guid.NewGuid();

        var message = new PaymentSucceeded(reservation.Id, paymentId);
        var now = expiresAt.AddSeconds(secondsFromExpiration);

        // Act: Simulér modtagelsen af et betalingssvar.
        await saga.HandlePaymentSucceededAsync(message, now);

        // Assert
        Assert.That(reservation.Status, Is.EqualTo(expectedReservationStatus));
        Assert.That(reservation.PaymentStatus, Is.EqualTo(expectedPaymentStatus));
        Assert.That(reservation.PaymentId, Is.EqualTo(paymentId));

        var refunds = publisher.Messages
            .OfType<RefundRequested>()
            .ToList();

        Assert.That(refunds, Has.Count.EqualTo(expectedRefundRequests));

        // En tilbagebetaling skal pege på den oprindelige betaling.
        foreach (var refund in refunds)
        {
            Assert.That(refund.ReservationId, Is.EqualTo(reservation.Id));
            Assert.That(refund.PaymentId, Is.EqualTo(paymentId));
        }
    }
    
    [Test]
    public async Task LatePayment_AfterTicketIsReservedAgain_IsRefunded()
    {
        // Arrange: Reservér begge billetter.
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);
        var publisher = new FakeMessagePublisher();
        var saga = new BookingSaga(logic, publisher);

        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var originalReservation = logic.Create(Guid.NewGuid(), expiresAt);
        logic.Create(Guid.NewGuid(), expiresAt.AddMinutes(5));

        // Den første reservation udløber, og en ny kunde overtager pladsen.
        logic.ExpirePending(expiresAt);

        var replacementReservation = logic.Create(
            Guid.NewGuid(), expiresAt.AddMinutes(5));

        var paymentId = Guid.NewGuid();

        // Act: Betalingen til den udløbne reservation kommer for sent.
        await saga.HandlePaymentSucceededAsync(
            new PaymentSucceeded(originalReservation.Id, paymentId),
            expiresAt.AddSeconds(1));

        // Kontrollér anmodningen, før vi simulerer betalingsservicens svar.
        var refund = publisher.Messages.OfType<RefundRequested>().Single();

        Assert.That(refund.ReservationId, Is.EqualTo(originalReservation.Id));
        Assert.That(refund.PaymentId, Is.EqualTo(paymentId));
        Assert.That(
            originalReservation.PaymentStatus,
            Is.EqualTo(PaymentStatus.RefundPending));

        saga.HandlePaymentRefunded(
            new PaymentRefunded(refund.ReservationId, refund.PaymentId));

        // Assert: Den gamle kunde får pengene tilbage og ingen billet.
        Assert.That(
            originalReservation.Status,
            Is.EqualTo(ReservationStatus.Expired));
        Assert.That(
            originalReservation.PaymentStatus,
            Is.EqualTo(PaymentStatus.Refunded));

        // Den nye kundes reservation bliver ikke påvirket.
        Assert.That(
            replacementReservation.Status,
            Is.EqualTo(ReservationStatus.PendingPayment));

        var occupiedTickets = repository.GetAll().Count(reservation =>
            reservation.Status == ReservationStatus.PendingPayment ||
            reservation.Status == ReservationStatus.Confirmed);

        Assert.That(occupiedTickets, Is.EqualTo(2));
    }
    
    // Gentagne svar efter en afsluttet tilbagebetaling må ikke starte forløbet igen
    [Test]
    public async Task DuplicateReplies_AfterRefund_KeepCompletedState()
    {
        // Arrange
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);
        var publisher = new FakeMessagePublisher();
        var saga = new BookingSaga(logic, publisher);

        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var reservation = logic.Create(Guid.NewGuid(), expiresAt);
        var paymentId = Guid.NewGuid();

        var paymentReply = new PaymentSucceeded(
            reservation.Id, paymentId);

        var refundReply = new PaymentRefunded(
            reservation.Id, paymentId);

        // Gennemfør først hele forløbet med en forsinket betaling.
        await saga.HandlePaymentSucceededAsync(
            paymentReply, expiresAt.AddSeconds(1));

        saga.HandlePaymentRefunded(refundReply);

        // Act: Samme svar leveres igen, efter tilbagebetalingen er afsluttet.
        await saga.HandlePaymentSucceededAsync(
            paymentReply, expiresAt.AddSeconds(2));

        saga.HandlePaymentRefunded(refundReply);

        // Assert: Reservationen forbliver udløbet og betalingen tilbagebetalt.
        Assert.That(
            reservation.Status,
            Is.EqualTo(ReservationStatus.Expired));

        Assert.That(
            reservation.PaymentStatus,
            Is.EqualTo(PaymentStatus.Refunded));

        // Det gentagne betalingssvar må ikke udløse en ny refund-anmodning.
        var refundRequests = publisher.Messages
            .OfType<RefundRequested>()
            .ToList();

        Assert.That(refundRequests, Has.Count.EqualTo(1));
    }
    
     // Hvis betalingen allerede har bekræftet reservationen,
     // må et gentaget betalingssvar efter fristen ikke udløse tilbagebetaling.
    [Test]
    public async Task DuplicatePayment_AfterConfirmation_DoesNotRequestRefund()
    {
        // Arrange
        var repository = new ReservationRepository();
        var logic = new ReservationLogic(repository);
        var publisher = new FakeMessagePublisher();
        var saga = new BookingSaga(logic, publisher);

        var expiresAt = new DateTimeOffset(
            2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var reservation = logic.Create(Guid.NewGuid(), expiresAt);
        var paymentId = Guid.NewGuid();

        var message = new PaymentSucceeded(
            reservation.Id, paymentId);

        // Det første betalingssvar kommer i tide og bekræfter reservationen.
        await saga.HandlePaymentSucceededAsync(
            message, expiresAt.AddSeconds(-1));

        // Act: Samme svar kommer igen, efter den oprindelige frist er passeret.
        await saga.HandlePaymentSucceededAsync(
            message, expiresAt.AddSeconds(1));

        // Assert: Kunden beholder sin bekræftede billet.
        Assert.That(
            reservation.Status,
            Is.EqualTo(ReservationStatus.Confirmed));

        Assert.That(
            reservation.PaymentStatus,
            Is.EqualTo(PaymentStatus.Paid));

        Assert.That(reservation.PaymentId, Is.EqualTo(paymentId));

        // Dubletten må ikke starte en tilbagebetaling.
        Assert.That(
            publisher.Messages.OfType<RefundRequested>(),
            Is.Empty);
    }
    
    

    // Erstatter RabbitMQ-afsenderen i testen. Den gemmer beskederne i en liste,
    // så vi kan kontrollere, om sagaen bad om tilbagebetaling.
    private class FakeMessagePublisher : IMessagePublisher
    {
        public List<object> Messages { get; } = new();

        public Task PublishAsync<T>(
            T message,
            CancellationToken cancellationToken = default)
            where T : class
        {
            // Opsaml beskederne, så testen kan undersøge dem.
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
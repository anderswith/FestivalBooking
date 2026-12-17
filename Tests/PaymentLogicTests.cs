using Contracts.Messages;
using NUnit.Framework;
using PaymentService.BLL;

namespace Tests;

public class PaymentLogicTests
{
    [Test]
    public void Process_WhenRequestIsRepeated_ReturnsSamePayment()
    {
        // Arrange
        var logic = new PaymentLogic();
        var request = new PaymentRequested(Guid.NewGuid(), 100m);

        // Act: Behandl samme reservationsbetaling to gange.
        var firstResult = logic.Process(request);
        var secondResult = logic.Process(request);

        // Assert: Begge svar henviser til samme betaling.
        Assert.That(firstResult.PaymentId, Is.Not.EqualTo(Guid.Empty));
        Assert.That(
            secondResult.PaymentId,
            Is.EqualTo(firstResult.PaymentId));
        Assert.That(
            secondResult.ReservationId,
            Is.EqualTo(request.ReservationId));
    }

    [Test]
    public void Refund_WhenRequestIsRepeated_ReturnsSameConfirmation()
    {
        // Arrange: Opret først den betaling, der skal tilbagebetales.
        var logic = new PaymentLogic();
        var payment = logic.Process(
            new PaymentRequested(Guid.NewGuid(), 100m));

        var request = new RefundRequested(
            payment.ReservationId,
            payment.PaymentId);

        // Act: Simulér gentagen levering af tilbagebetalingsanmodningen.
        var firstResult = logic.Refund(request);
        var secondResult = logic.Refund(request);

        // Assert: Begge bekræftelser vedrører den oprindelige betaling.
        Assert.That(firstResult.PaymentId, Is.EqualTo(payment.PaymentId));
        Assert.That(secondResult, Is.EqualTo(firstResult));
    }

    [Test]
    public void Refund_WhenPaymentIdIsWrong_RejectsRequest()
    {
        // Arrange
        var logic = new PaymentLogic();
        var payment = logic.Process(
            new PaymentRequested(Guid.NewGuid(), 100m));

        // Reservations-ID'et er korrekt, men betalings-ID'et er forkert.
        var request = new RefundRequested(
            payment.ReservationId,
            Guid.NewGuid());

        // Act og Assert
        Assert.Throws<InvalidOperationException>(
            () => logic.Refund(request));
    }
}
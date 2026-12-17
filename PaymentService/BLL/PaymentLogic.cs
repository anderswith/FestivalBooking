using Contracts.Messages;
using PaymentService.BE;
using PaymentService.BLL.Interfaces;

namespace PaymentService.BLL;

public class PaymentLogic : IPaymentLogic
{
    private readonly Dictionary<Guid, Payment> _payments = new();
    private readonly object _lock = new();
    

    public PaymentSucceeded Process(PaymentRequested request)
    {
        if (request.Amount <= 0)
            throw new ArgumentException("Beløbet skal være større end nul.");

        lock (_lock)
        {
            // ReservationId bruges til at genkende gentagne anmodninger.
            if (_payments.TryGetValue(request.ReservationId, out var existing))
            {
                if (existing.Amount != request.Amount)
                {
                    throw new InvalidOperationException(
                        "Reservationen har allerede en betaling med et andet beløb.");
                }

                // Returnér samme betalings-ID ved gentagen behandling.
                return new PaymentSucceeded(
                    existing.ReservationId,
                    existing.Id);
            }

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                ReservationId = request.ReservationId,
                Amount = request.Amount,
                IsRefunded = false
            };

            _payments.Add(payment.ReservationId, payment);

            // I simulationen betragtes betalingen nu som gennemført.
            return new PaymentSucceeded(
                payment.ReservationId,
                payment.Id);
        }
    }
    public PaymentRefunded Refund(RefundRequested request)
    {
        lock (_lock)
        {
            // Begge ID'er skal passe, så vi tilbagebetaler den rigtige betaling.
            if (!_payments.TryGetValue(request.ReservationId, out var payment) ||
                payment.Id != request.PaymentId)
            {
                throw new InvalidOperationException(
                    "Betalingen blev ikke fundet.");
            }

            // En gentagen anmodning returnerer samme bekræftelse
            // uden at udføre tilbagebetalingen igen.
            if (payment.IsRefunded)
            {
                return new PaymentRefunded(
                    payment.ReservationId,
                    payment.Id);
            }

            // I simulationen repræsenterer denne ændring tilbagebetalingen.
            payment.IsRefunded = true;

            return new PaymentRefunded(
                payment.ReservationId,
                payment.Id);
        }
    }
}
using Contracts.Messages;

namespace PaymentService.BLL.Interfaces;

public interface IPaymentLogic
{
    PaymentSucceeded Process(PaymentRequested request);
    PaymentRefunded Refund(RefundRequested request);
}
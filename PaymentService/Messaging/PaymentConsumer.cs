using Contracts.Messages;
using EasyNetQ;
using PaymentService.BLL.Interfaces;

namespace PaymentService.Messaging;

public class PaymentConsumer : BackgroundService
{
    private readonly IBus _bus;
    private readonly IPaymentLogic _paymentLogic;
    private readonly IConfiguration _configuration;

    public PaymentConsumer(
        IBus bus,
        IPaymentLogic paymentLogic,
        IConfiguration configuration)
    {
        _bus = bus;
        _paymentLogic = paymentLogic;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        await _bus.PubSub.SubscribeAsync<PaymentRequested>(
            "festival-payment-service",
            async request =>
            {
                // Ventetiden gør det muligt at simulere en langsom betaling.
                var delaySeconds = _configuration.GetValue<int>(
                    "PaymentSimulation:DelaySeconds", 2);

                await Task.Delay(
                    TimeSpan.FromSeconds(delaySeconds),
                    stoppingToken);

                // Logikken genbruger betalingsresultatet ved dubletter.
                var result = _paymentLogic.Process(request);

                // Send resultatet tilbage gennem RabbitMQ.
                await _bus.PubSub.PublishAsync(result, stoppingToken);
            },
            stoppingToken);
        await _bus.PubSub.SubscribeAsync<RefundRequested>(
            "festival-payment-service",
            async request =>
            {
                // Logikken kontrollerer betalingen og genkender gentagne anmodninger.
                var result = _paymentLogic.Refund(request);

                // Bekræft tilbagebetalingen over for bookingservicen.
                await _bus.PubSub.PublishAsync(result, stoppingToken);
            },
            stoppingToken);

        try
        {
            // Hold baggrundsopgaven aktiv, mens abonnementet modtager beskeder.
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal afslutning, når betalingsservicen stoppes.
        }
    }
}
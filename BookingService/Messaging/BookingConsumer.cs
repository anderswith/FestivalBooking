using BookingService.BLL.Interfaces;
using Contracts.Messages;
using EasyNetQ;
using FestivalBooking.BookingService.BLL.Interfaces;

namespace BookingService.Messaging;

public class BookingConsumer : BackgroundService
{
    private readonly IBus _bus;
    private readonly IServiceScopeFactory _scopeFactory;

    // Begge abonnementer deler låsen, så betalingssvar
    // behandles ét ad gangen i denne serviceinstans.
    private readonly SemaphoreSlim _lock = new(1, 1);

    public BookingConsumer(
        IBus bus,
        IServiceScopeFactory scopeFactory)
    {
        _bus = bus;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        await _bus.PubSub.SubscribeAsync<PaymentSucceeded>(
            "festival-booking-service",
            async message =>
            {
                await _lock.WaitAsync(stoppingToken);

                try
                {
                    // Sagaen er scoped og hentes derfor i et nyt scope.
                    using var scope = _scopeFactory.CreateScope();

                    var saga = scope.ServiceProvider
                        .GetRequiredService<IBookingSaga>();

                    await saga.HandlePaymentSucceededAsync(
                        message,
                        DateTimeOffset.UtcNow,
                        stoppingToken);
                }
                finally
                {
                    // Frigiv også låsen, hvis behandlingen fejler.
                    _lock.Release();
                }
            },
            stoppingToken);

        await _bus.PubSub.SubscribeAsync<PaymentRefunded>(
            "festival-booking-service",
            async message =>
            {
                await _lock.WaitAsync(stoppingToken);

                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var saga = scope.ServiceProvider
                        .GetRequiredService<IBookingSaga>();

                    saga.HandlePaymentRefunded(message);
                }
                finally
                {
                    _lock.Release();
                }
            },
            stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal afslutning, når bookingservicen stoppes.
        }
    }
}
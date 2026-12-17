using EasyNetQ;
using FestivalBooking.BookingService.BLL.Interfaces;

namespace BookingService.Messaging;

public class EasyNetQMessagePublisher : IMessagePublisher
{
    private readonly IBus _bus;

    public EasyNetQMessagePublisher(IBus bus)
    {
        _bus = bus;
    }

    public async Task PublishAsync<T>(
        T message,
        CancellationToken cancellationToken = default)
        where T : class
    {
        // Send beskeden gennem EasyNetQ til RabbitMQ.
        // Vi afventer publiceringen, mens modtagerens arbejde sker separat.
        await _bus.PubSub.PublishAsync(message, cancellationToken);
    }
}
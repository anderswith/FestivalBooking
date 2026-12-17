namespace FestivalBooking.BookingService.BLL.Interfaces;

public interface IMessagePublisher
{
    // T er en klasse, der repræsenterer beskeden, der skal publiceres,
    // så metoden kan sende forskellige beskedtyper.
    Task PublishAsync<T>(
        T message,
        CancellationToken cancellationToken = default)
        where T : class;
}
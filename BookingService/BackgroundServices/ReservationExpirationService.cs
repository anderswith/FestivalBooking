using FestivalBooking.BookingService.BLL.Interfaces;

namespace BookingService.BackgroundServices;

public class ReservationExpirationService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ReservationExpirationService(
        IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                // ReservationLogic er registreret som scoped.
                // Opret derfor et scope til hver gennemgang.
                using var scope = _scopeFactory.CreateScope();

                var logic = scope.ServiceProvider
                    .GetRequiredService<IReservationLogic>();

                logic.ExpirePending(DateTimeOffset.UtcNow);
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal afslutning, når applikationen stoppes.
        }
    }
}
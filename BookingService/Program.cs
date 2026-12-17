using BookingService.BLL.Interfaces;
using System.Text.Json.Serialization;

namespace BookingService;
using DAL.Repositories;
using DAL.Repositories.Interfaces;
using FestivalBooking.BookingService.BLL;
using FestivalBooking.BookingService.BLL.Interfaces;
using BackgroundServices;
using EasyNetQ;
using Messaging;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        
        // Et fælles lager i hele servicens levetid.
        // Alle HTTP-kald skal kunne se de samme reservationer.
        builder.Services.AddSingleton<
            IReservationRepository, ReservationRepository>();
        
        // BLL bruger interfacet. Denne implementering sender via RabbitMQ.
        builder.Services.AddSingleton<
            IMessagePublisher, EasyNetQMessagePublisher>();
        
        builder.Services.AddScoped<IReservationLogic, ReservationLogic>();
        builder.Services.AddScoped<IBookingSaga, BookingSaga>();
        builder.Services.AddHostedService<BookingConsumer>();
        
        // Start automatisk kontrollen af udløb sammen med bookingservicen.
        builder.Services.AddHostedService<ReservationExpirationService>();
        
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddControllers()
            .AddJsonOptions(options =>
            {
                // Vis enum-værdier som tekst i API'ets JSON-svar.
                options.JsonSerializerOptions.Converters.Add(
                    new JsonStringEnumConverter());
            });
        var rabbitMqConnection =
            builder.Configuration.GetConnectionString("RabbitMq")
            ?? throw new InvalidOperationException(
                "RabbitMQ-forbindelsen mangler i konfigurationen.");

        // Registrér EasyNetQ, så klassen senere kan få IBus
        // leveret gennem dens konstruktør.
        builder.Services.AddEasyNetQ(rabbitMqConnection);

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();
        app.MapControllers();
        app.UseAuthorization();
        app.Run();
    }
}
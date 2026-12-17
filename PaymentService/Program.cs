using PaymentService.BLL;

namespace PaymentService;
using EasyNetQ;
using BLL.Interfaces;
using Messaging;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Samme instans bevarer betalingshistorikken på tværs af beskeder.
        builder.Services.AddSingleton<IPaymentLogic, PaymentLogic>();
        
        // Start abonnementet automatisk sammen med betalingsservicen.
        builder.Services.AddHostedService<PaymentConsumer>();
        
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        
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

        app.Run();
    }
}
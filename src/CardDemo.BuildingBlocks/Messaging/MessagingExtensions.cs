using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CardDemo.BuildingBlocks.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; set; } = "localhost";
    public ushort Port { get; set; } = 5672;
    public string VirtualHost { get; set; } = "/";
    public string Username { get; set; } = "carddemo";
    public string Password { get; set; } = string.Empty;
}

internal sealed class EventEntityNameFormatter(IEntityNameFormatter original) : IEntityNameFormatter
{
    public string FormatEntityName<T>()
    {
        if (!typeof(T).IsAbstract && !typeof(T).IsInterface && typeof(IEvent).IsAssignableFrom(typeof(T)))
        {
            return EventTypeRegistry.GetEventTypeName(typeof(T));
        }

        return original.FormatEntityName<T>();
    }
}

public static class MessagingServiceCollectionExtensions
{
    public static IServiceCollection AddCardDemoMessaging(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<IBusRegistrationConfigurator>? configureBus = null)
    {
        var rabbitOptions = configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>()
            ?? new RabbitMqOptions();

        services.AddMassTransit(x =>
        {
            x.SetKebabCaseEndpointNameFormatter();
            configureBus?.Invoke(x);

            x.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(rabbitOptions.Host, rabbitOptions.Port, rabbitOptions.VirtualHost, h =>
                {
                    h.Username(rabbitOptions.Username);
                    h.Password(rabbitOptions.Password);
                });

                cfg.MessageTopology.SetEntityNameFormatter(
                    new EventEntityNameFormatter(cfg.MessageTopology.EntityNameFormatter));

                cfg.UseMessageRetry(r => r.Exponential(
                    retryLimit: 5,
                    minInterval: TimeSpan.FromMilliseconds(200),
                    maxInterval: TimeSpan.FromSeconds(10),
                    intervalDelta: TimeSpan.FromMilliseconds(500)));

                cfg.ConfigureEndpoints(context);
            });
        });

        return services;
    }

    public static IServiceCollection AddCardDemoOutboxPublisher<TDbContext>(
        this IServiceCollection services,
        IConfiguration configuration)
        where TDbContext : DbContext, IMessagingDbContext
    {
        var options = configuration.GetSection(OutboxPublisherOptions.SectionName).Get<OutboxPublisherOptions>()
            ?? new OutboxPublisherOptions();
        services.AddSingleton(options);
        services.AddHostedService<OutboxPublisherService<TDbContext>>();
        return services;
    }
}

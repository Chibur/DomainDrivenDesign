using Domain.Messaging.Abstractions;
using Domain.Messaging.RabbitMq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Domain.Messaging.DependencyInjection.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRabbitMQ(this IServiceCollection services, IConfiguration configuration)
    {
        var rabbitMqConnectionString = configuration.GetSection("RabbitMQ:ConnectionString").Value ?? throw new InvalidOperationException("RabbitMQ:ConnectionString not found");

        return services
            .AddSingleton<IRabbitMqChannelFactory>(serviceProvider => new RabbitMqChannelFactory(rabbitMqConnectionString))
            .AddSingleton<IDomainEventSubscriber>(serviceProvider =>
            {
                var channelFactory = serviceProvider.GetRequiredService<IRabbitMqChannelFactory>();
                var channel = channelFactory.CreateChannel();
                return new DomainEventSubscriber(channel, serviceProvider);
            })
            .AddSingleton<IDomainEventPublisher>(serviceProvider =>
            {
                var channelFactory = serviceProvider.GetRequiredService<IRabbitMqChannelFactory>();
                var channel = channelFactory.CreateChannel();
                return new DomainEventPublisher(channel);
            });
    }
}

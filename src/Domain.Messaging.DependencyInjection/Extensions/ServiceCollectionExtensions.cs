using Domain.Messaging.Abstractions;
using Domain.Messaging.RabbitMq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Domain.Messaging.DependencyInjection.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRabbitMQ(this IServiceCollection services, IConfiguration configuration)
    {
        var rabbitMqUri = configuration.GetSection("Domain:RabbitMQ:Uri").Value ?? throw new InvalidOperationException("RabbitMQ:ConnectionString not found");

        return services
            .Configure<RabbitMqConfiguration>(configuration.GetSection("Domain:RabbitMq"))
            .AddSingleton<IRabbitMqConfiguration>(static serviceProvider =>
            {
                var options = serviceProvider.GetRequiredService<IOptions<RabbitMqConfiguration>>();
                return options.Value ?? throw new InvalidOperationException("Unable to load Domain RabbitMq configuration");
            })
            .AddSingleton<IRabbitMqChannelFactory, RabbitMqChannelFactory>()
            .AddSingleton<IDomainEventSubscriber>(static serviceProvider =>
            {
                var channelFactory = serviceProvider.GetRequiredService<IRabbitMqChannelFactory>();
                var rabbitMqConfiguration = serviceProvider.GetRequiredService<IRabbitMqConfiguration>();
                var channel = channelFactory.CreateChannel();
                return new DomainEventSubscriber(channel, serviceProvider, rabbitMqConfiguration);
            })
            .AddSingleton<IDomainEventPublisher>(static serviceProvider =>
            {
                var channelFactory = serviceProvider.GetRequiredService<IRabbitMqChannelFactory>();
                var rabbitMqConfiguration = serviceProvider.GetRequiredService<IRabbitMqConfiguration>();
                var channel = channelFactory.CreateChannel();
                return new DomainEventPublisher(channel, rabbitMqConfiguration);
            });
    }
}

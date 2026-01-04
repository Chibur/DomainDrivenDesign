using Domain.Messaging.Abstractions;
using Domain.Messaging.DependencyInjection.HostedServices;
using Domain.Messaging.RabbitMq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Domain.Messaging.DependencyInjection.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRabbitMQ(this IServiceCollection services, IConfiguration configuration)
    {
        return services
            .Configure<RabbitMqConfiguration>(configuration.GetSection("RabbitMq"))
            .AddSingleton<IRabbitMqConfiguration>(sp =>
            {
                var options = sp.GetRequiredService<IOptions<RabbitMqConfiguration>>().Value;
                if (options is null)
                {
                    throw new InvalidOperationException("Unable to load Domain RabbitMq configuration.");
                }

                return options;
            })
            .AddSingleton<IRabbitMqConnectionProvider, RabbitMqConnectionProvider>()
            .AddSingleton<DomainEventPublisher>()
            .AddSingleton<IDomainEventSubscriber>(sp =>
            {
                var connectionProvider = sp.GetRequiredService<IRabbitMqConnectionProvider>();
                var config = sp.GetRequiredService<IRabbitMqConfiguration>();
                var logger = sp.GetRequiredService<ILogger<DomainEventSubscriber>>();
                return new DomainEventSubscriber(connectionProvider, sp, config, logger);
            })
            .AddSingleton<IDomainEventPublisher>(sp => sp.GetRequiredService<DomainEventPublisher>())
            .AddHostedService<DomainEventPublisherInitializer>();
    }
}

using Domain.Messaging.Abstractions;
using Domain.Messaging.RabbitMq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Domain.Messaging.DependencyInjection.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRabbitMq(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddSingleton<IRabbitMqConfiguration>(sp =>
            {
                var configSection = configuration.GetSection("RabbitMq");
                var options = configSection.Get<RabbitMqConfiguration>();
                return options ?? throw new InvalidOperationException("Unable to load Domain RabbitMq configuration.");
            })
            .AddSingleton<IRabbitMqConnectionProvider, RabbitMqConnectionProvider>()
            .AddSingleton<IDomainEventPublisher, DomainEventPublisher>()
            .AddSingleton<IDomainEventSubscriber>(sp =>
            {
                var connectionProvider = sp.GetRequiredService<IRabbitMqConnectionProvider>();
                var config = sp.GetRequiredService<IRabbitMqConfiguration>();
                var logger = sp.GetRequiredService<ILogger<DomainEventSubscriber>>();
                return new DomainEventSubscriber(connectionProvider, sp, config, logger);
            });
}

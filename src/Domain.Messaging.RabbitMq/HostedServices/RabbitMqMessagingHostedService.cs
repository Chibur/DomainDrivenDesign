using Domain.Messaging.Abstractions;
using Domain.Messaging.RabbitMq.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Domain.Messaging.RabbitMq.HostedServices;

internal sealed class RabbitMqMessagingHostedService(
    IDomainEventPublisher publisher,
    IDomainEventSubscriptionManager subscriptionManager,
    ILogger<RabbitMqMessagingHostedService> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Starting RabbitMQ messaging.");

        await publisher.Connect(cancellationToken);
        await subscriptionManager.SubscribeDomainEvents(cancellationToken);

        logger.LogInformation("RabbitMQ messaging started.");
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Stopping RabbitMQ messaging.");
        return Task.CompletedTask;
    }
}

using System.Threading;
using System.Threading.Tasks;
using Domain.Messaging.RabbitMq;
using Microsoft.Extensions.Hosting;

namespace Domain.Messaging.DependencyInjection.HostedServices;

internal sealed class DomainEventPublisherInitializer : IHostedService
{
    private readonly DomainEventPublisher _publisher;

    public DomainEventPublisherInitializer(DomainEventPublisher publisher)
    {
        _publisher = publisher;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        return _publisher.Connect(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

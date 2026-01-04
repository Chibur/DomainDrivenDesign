namespace Domain.Messaging.RabbitMq.Abstractions;

public interface IDomainEventSubscriptionManager : IAsyncDisposable
{
    Task SubscribeDomainEvents(CancellationToken cancellationToken);
}

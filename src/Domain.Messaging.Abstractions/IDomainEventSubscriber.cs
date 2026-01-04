namespace Domain.Messaging.Abstractions;

public interface IDomainEventSubscriber : IAsyncDisposable
{
    Task Subscribe<TEvent>(string aggregateType, string eventType, CancellationToken cancellationToken);
}

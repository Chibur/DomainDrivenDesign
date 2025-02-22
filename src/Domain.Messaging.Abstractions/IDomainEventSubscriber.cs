namespace Domain.Messaging.Abstractions;

public interface IDomainEventSubscriber
{
    Task Subscribe<TEvent>(string aggregateType, string eventType, CancellationToken cancellationToken);
}

namespace Domain.Messaging.Abstractions;

public interface IEventSubscriber
{
    Task Subscribe<TEvent>(string aggregateType, string eventType, CancellationToken cancellationToken);
}

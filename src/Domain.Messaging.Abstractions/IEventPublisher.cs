namespace Domain.Messaging.Abstractions;

public interface IEventPublisher
{
    Task Publish<TEvent>(string aggregateType, string eventType, Envelope<TEvent> message, CancellationToken cancellationToken);
}

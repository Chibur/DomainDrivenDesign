namespace Domain.Messaging.Abstractions;

public interface IDomainEventPublisher
{
    Task Publish<TEvent>(string serviceName, string aggregateType, string eventType, Envelope<TEvent> message);
}

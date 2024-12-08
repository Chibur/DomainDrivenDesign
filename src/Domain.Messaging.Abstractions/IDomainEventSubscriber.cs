namespace Domain.Messaging.Abstractions;

public interface IDomainEventSubscriber
{
    Task Subscribe<TEvent>(string serviceName, string aggregateType, string eventType);
}

namespace Domain.Messaging.Abstractions;

public interface IDomainEventPublisher : IAsyncDisposable
{
    Task Connect(CancellationToken cancellationToken);
    Task Publish<TEvent>(string aggregateType, string eventType, Envelope<TEvent> message, CancellationToken cancellationToken);
}

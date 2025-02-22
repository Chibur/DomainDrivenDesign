using Domain.Abstractions;
using Domain.Abstractions.ValueObjects;
using Domain.Messaging.Abstractions;
using Domain.Persistence.Abstractions;
using Newtonsoft.Json;

namespace Domain;

internal class AggregateDispatcher(IAggregateUnitOfWork aggregateUnitOfWork, IDomainEventPublisher domainEventPublisher) : IAggregateDispatcher
{
    private readonly IAggregateUnitOfWork _aggregateUnitOfWork = aggregateUnitOfWork;
    private readonly IDomainEventPublisher _domainEventPublisher = domainEventPublisher;

    public async Task Dispatch(IAggregateRoot<BaseAggregateId> aggregate)
    {
        var aggregateState = JsonConvert.SerializeObject(aggregate);
        var aggregateStoreEntry = new AggregateStoreEntry(aggregate.AggregateId, aggregate.AggregateType, aggregateState, DateTimeOffset.Now, aggregate.LatestSequence);
        var unpublishedEvents = aggregate.UncommittedEvents.Select(e =>
        {
            var unpublishedEventPayload = JsonConvert.SerializeObject(e);
            return new UnpublishedEvent(aggregate.AggregateId, aggregate.AggregateType, e.EventMetadata.Sequence, e.DomainEvent.Type, unpublishedEventPayload, e.EventMetadata.EventDate);
        });

        await _aggregateUnitOfWork.DoWork(aggregateStoreEntry, unpublishedEvents);

        foreach (var uncommitedEvent in aggregate.UncommittedEvents)
        {
            await Publish(uncommitedEvent, aggregate.AggregateType, CancellationToken.None);
        }
    }

    private async Task Publish(EventWithMetadata eventWithMetadata, AggregateType aggregateType, CancellationToken cancellationToken)
    {
        var envelop = new Envelope<IDomainEvent>(eventWithMetadata.DomainEvent, new Metadata(eventWithMetadata.EventMetadata.Sequence, eventWithMetadata.EventMetadata.EventDate));
        await _domainEventPublisher.Publish(aggregateType, eventWithMetadata.DomainEvent.Type, envelop, cancellationToken);
    }
}

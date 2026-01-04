using Domain.Abstractions;
using Domain.Abstractions.ValueObjects;
using Domain.Messaging.Abstractions;
using Domain.Persistence.Abstractions;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace Domain;

internal class AggregateDispatcher(
    IAggregateUnitOfWork aggregateUnitOfWork,
    IDomainEventPublisher domainEventPublisher,
    ILogger<AggregateDispatcher> logger) : IAggregateDispatcher
{
    private readonly IAggregateUnitOfWork _aggregateUnitOfWork = aggregateUnitOfWork;
    private readonly IDomainEventPublisher _domainEventPublisher = domainEventPublisher;
    private readonly ILogger<AggregateDispatcher> _logger = logger;

    public async Task Dispatch(IAggregateRoot<BaseAggregateId> aggregate)
    {
        _logger.LogInformation(
            "Dispatching aggregate: aggregateType={AggregateType} aggregateId={AggregateId} uncommittedEvents={UncommittedEventCount}.",
            aggregate.AggregateType,
            aggregate.AggregateId,
            aggregate.UncommittedEvents.Count
        );

        var aggregateState = JsonConvert.SerializeObject(aggregate);
        var aggregateStoreEntry = new AggregateStoreEntry(aggregate.AggregateId, aggregate.AggregateType, aggregateState, DateTimeOffset.Now, aggregate.LatestSequence);
        var unpublishedEvents = aggregate.UncommittedEvents.Select(e =>
        {
            var unpublishedEventPayload = JsonConvert.SerializeObject(e);
            return new UnpublishedEvent(aggregate.AggregateId, aggregate.AggregateType, e.EventMetadata.Sequence, e.DomainEvent.Type, unpublishedEventPayload, e.EventMetadata.EventDate);
        });

        await _aggregateUnitOfWork.DoWork(aggregateStoreEntry, unpublishedEvents);

        _logger.LogInformation(
            "Aggregate persisted: aggregateType={AggregateType} aggregateId={AggregateId}.",
            aggregate.AggregateType,
            aggregate.AggregateId
        );

        foreach (var uncommitedEvent in aggregate.UncommittedEvents)
        {
            _logger.LogDebug(
                "Publishing event: aggregateType={AggregateType} aggregateId={AggregateId} eventType={EventType} sequence={Sequence}.",
                aggregate.AggregateType,
                aggregate.AggregateId,
                uncommitedEvent.DomainEvent.Type,
                uncommitedEvent.EventMetadata.Sequence
            );

            await Publish(uncommitedEvent, aggregate.AggregateType, CancellationToken.None);
        }

        _logger.LogInformation(
            "Aggregate dispatch completed: aggregateType={AggregateType} aggregateId={AggregateId}.",
            aggregate.AggregateType,
            aggregate.AggregateId
        );
    }

    private async Task Publish(EventWithMetadata eventWithMetadata, AggregateType aggregateType, CancellationToken cancellationToken)
    {
        var envelop = new Envelope<IDomainEvent>(eventWithMetadata.DomainEvent, new Metadata(eventWithMetadata.EventMetadata.Sequence, eventWithMetadata.EventMetadata.EventDate));
        await _domainEventPublisher.Publish(aggregateType, eventWithMetadata.DomainEvent.Type, envelop, cancellationToken);
    }
}

using EasyNetQ;
using Newtonsoft.Json;
using NotificationService.Infrastructure.Domain.Public;
using NotificationService.Infrastructure.Domain.Public.ValueObjects;
using NotificationService.Infrastructure.Messaging.Public;
using NotificationService.Infrastructure.Messaging.Public.Extensions;
using NotificationService.Infrastructure.SqlPersistance.Public;

namespace NotificationService.Infrastructure.Domain
{
    internal class AggregateDispatcher(IAggregateUnitOfWork aggregateUnitOfWork, IBus bus) : IAggregateDispatcher
    {
        private readonly IAggregateUnitOfWork _aggregateUnitOfWork = aggregateUnitOfWork;
        private readonly IBus _bus = bus;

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
            var exchangeName = $"NotificationService.{aggregateType}";
            var routingKey = eventWithMetadata.DomainEvent.Type;
            var metaDataDto = new Metadata(eventWithMetadata.EventMetadata.Sequence, eventWithMetadata.EventMetadata.EventDate);
            var mesageToPublish = new { Message = eventWithMetadata.DomainEvent, Metadata = metaDataDto };
            var serizlizedMessage = JsonConvert.SerializeObject(mesageToPublish);

            await _bus.Publish(serizlizedMessage, exchangeName, routingKey, cancellationToken);
        }
    }
}

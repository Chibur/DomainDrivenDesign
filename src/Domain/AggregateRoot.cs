using Newtonsoft.Json;
using NotificationService.Infrastructure.Domain.Public.ValueObjects;

namespace NotificationService.Infrastructure.Domain.Public
{
    public abstract class AggregateRoot<TId> : IAggregateRoot<TId>
    {
        [JsonIgnore]
        public ICollection<EventWithMetadata> UncommittedEvents { get; private set; } = [];

        public Sequence LatestSequence { get; private set; }

        public TId AggregateId { get; private init; }

        public AggregateType AggregateType { get; private init; }

        public AggregateRoot()
        {
        }

        protected AggregateRoot(TId baseAggregateId, AggregateType aggregateType)
        {
            AggregateId = baseAggregateId;
            AggregateType = aggregateType;
        }

        public void AddEvent(params IDomainEvent[] domainEvents)
        {
            var eventDate = DateTimeOffset.Now;
            foreach (var domainEvent in domainEvents)
            {
                LatestSequence = LatestSequence == null ? 0 : ++LatestSequence;
                var eventMetadata = new EventMetadata(LatestSequence, eventDate);
                var eventWithMetadata = new EventWithMetadata(domainEvent, eventMetadata);
                UncommittedEvents.Add(eventWithMetadata);
            }
        }
    }
}

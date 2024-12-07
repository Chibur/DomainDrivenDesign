using Domain.Abstractions.ValueObjects;

namespace Domain.Abstractions
{
    public interface IAggregateRoot<out TId>
    {
        ICollection<EventWithMetadata> UncommittedEvents { get; }

        Sequence LatestSequence { get; }

        TId AggregateId { get; }

        AggregateType AggregateType { get; }

        void AddEvent(params IDomainEvent[] domainEvents);
    }
}

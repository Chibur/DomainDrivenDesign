using NotificationService.Infrastructure.Domain.Public.ValueObjects;

namespace NotificationService.Infrastructure.Domain.Public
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

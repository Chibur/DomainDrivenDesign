namespace NotificationService.Infrastructure.SqlPersistance.Public
{
    public record AggregateStoreEntry(Guid AggregateId, string AggregateType, string AggregateState, DateTimeOffset LastModified, int LastDomainEventSequence);

    public record UnpublishedEvent(Guid AggregateId, string AggregateType, int Sequence, string EventType, string Payload, DateTimeOffset Timestamp);
}

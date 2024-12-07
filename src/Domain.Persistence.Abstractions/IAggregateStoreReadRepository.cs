using Domain.Persistence.Abstractions;

public interface IAggregateStoreReadRepository
{
    Task<AggregateStoreEntry?> Select(Guid aggregateId, string aggregateType);
}

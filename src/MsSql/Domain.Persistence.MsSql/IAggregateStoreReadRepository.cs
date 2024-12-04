using NotificationService.Infrastructure.SqlPersistance.Public;

public interface IAggregateStoreReadRepository
{
    Task<AggregateStoreEntry?> Select(Guid aggregateId, string aggregateType);
}

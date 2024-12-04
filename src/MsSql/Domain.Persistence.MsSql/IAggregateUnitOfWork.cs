namespace NotificationService.Infrastructure.SqlPersistance.Public
{
    public interface IAggregateUnitOfWork : IDisposable
    {
        Task BeginTransaction();
        Task CommitTransaction();
        Task Rollback();
        Task DoWork(AggregateStoreEntry aggregateStoreEntry, IEnumerable<UnpublishedEvent> unpublishedEvents);
    }
}

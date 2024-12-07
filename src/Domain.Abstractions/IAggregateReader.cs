namespace NotificationService.Infrastructure.Domain.Public
{
    public interface IAggregateReader<TAggregate, TAggregateId>
    {
        Task<TAggregate?> Select(TAggregateId aggregateId);
    }
}

namespace Domain.Abstractions
{
    public interface IAggregateReader<TAggregate, TAggregateId>
    {
        Task<TAggregate?> Select(TAggregateId aggregateId);
    }
}

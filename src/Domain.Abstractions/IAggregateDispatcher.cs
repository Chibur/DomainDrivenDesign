using Domain.Abstractions.ValueObjects;

namespace Domain.Abstractions
{
    public interface IAggregateDispatcher
    {
        Task Dispatch(IAggregateRoot<BaseAggregateId> aggregate);
    }
}

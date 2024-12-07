using NotificationService.Infrastructure.Domain.Public.ValueObjects;

namespace NotificationService.Infrastructure.Domain.Public
{
    public interface IAggregateDispatcher
    {
        Task Dispatch(IAggregateRoot<BaseAggregateId> aggregate);
    }
}

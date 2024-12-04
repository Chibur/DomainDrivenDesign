using NotificationService.Infrastructure.Domain.Public.ValueObjects;

namespace NotificationService.Infrastructure.Domain.Public
{
    public interface IDomainEvent
    {
        public EventType Type { get; }
    }
}

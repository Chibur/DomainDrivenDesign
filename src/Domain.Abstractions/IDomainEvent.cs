using Domain.Abstractions.ValueObjects;

namespace Domain.Abstractions
{
    public interface IDomainEvent
    {
        public EventType Type { get; }
    }
}

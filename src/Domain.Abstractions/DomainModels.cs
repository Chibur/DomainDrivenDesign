using Domain.Abstractions.ValueObjects;

namespace Domain.Abstractions
{
    public record EventWithMetadata(IDomainEvent DomainEvent, EventMetadata EventMetadata) { }

    public record EventMetadata(Sequence Sequence, EventDate EventDate) { }
}

using NotificationService.Infrastructure.Domain.Public.ValueObjects;

namespace NotificationService.Infrastructure.Domain.Public
{
    public record EventWithMetadata(IDomainEvent DomainEvent, EventMetadata EventMetadata) { }

    public record EventMetadata(Sequence Sequence, EventDate EventDate) { }
}

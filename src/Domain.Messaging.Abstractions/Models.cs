namespace Domain.Messaging.Abstractions
{
    public record Envelope<TMessage>(TMessage Message, Metadata Metadata) { }

    public record Metadata(int? Sequence, DateTimeOffset Timestamp) { }
}

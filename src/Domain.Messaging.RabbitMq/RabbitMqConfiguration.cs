namespace Domain.Messaging.RabbitMq;

public sealed record RabbitMqConfiguration : IRabbitMqConfiguration
{
    public required IReadOnlyList<RabbitMqNode> Nodes { get; init; }
    public required string Username { get; init; }
    public required string Password { get; init; }
    public required string VirtualHost { get; init; }
    public required string BoundedContext { get; init; }
}

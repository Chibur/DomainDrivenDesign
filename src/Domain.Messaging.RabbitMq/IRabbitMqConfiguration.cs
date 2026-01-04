namespace Domain.Messaging.RabbitMq;

public sealed class RabbitMqNode
{
    public required string Host { get; init; }
    public required int Port { get; init; }
}

public interface IRabbitMqConfiguration
{
    IReadOnlyList<RabbitMqNode> Nodes { get; }
    string Username { get; }
    string Password { get; }
    string VirtualHost { get; }
    string BoundedContext { get; }
}

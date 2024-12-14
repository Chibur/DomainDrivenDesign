namespace Domain.Messaging.RabbitMq;

internal class RabbitMqConfiguration : IRabbitMqConfiguration
{
    public string? Uri { get; init; }

    public string? BoundedContext { get; init; }
}

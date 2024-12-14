namespace Domain.Messaging.RabbitMq;

public interface IRabbitMqConfiguration
{
    string? Uri { get; }
    string? BoundedContext { get; }
}

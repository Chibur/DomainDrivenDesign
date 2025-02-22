using System.Text;
using Domain.Messaging.Abstractions;
using Newtonsoft.Json;
using RabbitMQ.Client;

namespace Domain.Messaging.RabbitMq;

internal class DomainEventPublisher(IChannel channel, IRabbitMqConfiguration rabbitMqConfiguration) : IDomainEventPublisher, IAsyncDisposable
{
    private readonly IChannel _channel = channel;
    private readonly IRabbitMqConfiguration _rabbitMqConfiguration = rabbitMqConfiguration;

    public async Task Publish<TEvent>(string aggregateType, string eventType, Envelope<TEvent> message, CancellationToken cancellationToken)
    {
        var exchange = $"{_rabbitMqConfiguration.BoundedContext}.{aggregateType}";
        await _channel.ExchangeDeclareAsync(exchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);

        var props = new BasicProperties { ContentType = "text/plain", DeliveryMode = DeliveryModes.Persistent };
        var body = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(message));

        var routingKey = eventType;
        await _channel.BasicPublishAsync(exchange, routingKey, true, props, body, cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel == null)
        {
            return;
        }

        await _channel.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}

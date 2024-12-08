using System.Text;
using Domain.Messaging.Abstractions;
using Newtonsoft.Json;
using RabbitMQ.Client;

namespace Domain.Messaging.RabbitMq;

public class DomainEventPublisher : IDomainEventPublisher, IAsyncDisposable
{
    private readonly IChannel _channel;

    public DomainEventPublisher(IChannel channel) => _channel = channel;

    public async Task Publish<TEvent>(string serviceName, string aggregateType, string eventType, Envelope<TEvent> message)
    {
        var exchange = $"{serviceName}.{aggregateType}";
        await _channel.ExchangeDeclareAsync(exchange, ExchangeType.Direct, durable: true);

        var props = new BasicProperties { ContentType = "text/plain", DeliveryMode = DeliveryModes.Persistent };
        var body = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(message));

        var routingKey = eventType;
        await _channel.BasicPublishAsync(exchange, routingKey, true, props, body);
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

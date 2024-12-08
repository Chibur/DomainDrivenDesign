using System.Text;
using System.Text.Json;
using Domain.Messaging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Domain.Messaging.RabbitMq;

public class DomainEventSubscriber : IDomainEventSubscriber, IAsyncDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IChannel _channel;

    public DomainEventSubscriber(IChannel channel, IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _channel = channel;
    }

    public async Task Subscribe<TEvent>(string serviceName, string aggregateType, string eventType)
    {
        var exchangeAndQueueName = $"{serviceName}.{aggregateType}";
        var routingKey = eventType;
        await _channel.ExchangeDeclareAsync(exchangeAndQueueName, ExchangeType.Direct, durable: true);
        await _channel.QueueDeclareAsync(exchangeAndQueueName, durable: true, exclusive: false, autoDelete: false);
        await _channel.QueueBindAsync(exchangeAndQueueName, exchangeAndQueueName, routingKey);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (model, ea) =>
        {
            try
            {
                var body = ea.Body.ToArray();
                var messageString = Encoding.UTF8.GetString(body);
                var envelope = JsonSerializer.Deserialize<Envelope<TEvent>>(messageString) ?? throw new InvalidOperationException("Unable to proccess message with empty body");
                var handlers = _serviceProvider.GetServices<IMessageHandler<TEvent>>();
                foreach (var handler in handlers)
                {
                    await handler.Handle(envelope);
                }

                await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing message: {ex}");
            }
        };

        await _channel.BasicConsumeAsync(queue: exchangeAndQueueName, autoAck: false, consumer);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel == null)
        {
            return;
        }
        await _channel.CloseAsync();
        await _channel.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}

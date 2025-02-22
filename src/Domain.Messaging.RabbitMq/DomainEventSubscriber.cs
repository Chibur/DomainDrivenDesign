using System.Text;
using System.Text.Json;
using Domain.Messaging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Domain.Messaging.RabbitMq;

public class DomainEventSubscriber(IChannel channel, IServiceProvider serviceProvider, IRabbitMqConfiguration rabbitMqConfiguration) : IDomainEventSubscriber, IAsyncDisposable
{
    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private readonly IChannel _channel = channel;
    private readonly IRabbitMqConfiguration _rabbitMqConfiguration = rabbitMqConfiguration;

    public async Task Subscribe<TEvent>(string aggregateType, string eventType, CancellationToken cancellationToken)
    {
        var exchangeAndQueueName = $"{_rabbitMqConfiguration.BoundedContext}.{aggregateType}";
        var routingKey = eventType;
        await _channel.ExchangeDeclareAsync(exchangeAndQueueName, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await _channel.QueueDeclareAsync(exchangeAndQueueName, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await _channel.QueueBindAsync(exchangeAndQueueName, exchangeAndQueueName, routingKey, cancellationToken: cancellationToken);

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

        await _channel.BasicConsumeAsync(queue: exchangeAndQueueName, autoAck: false, consumer, cancellationToken: cancellationToken);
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

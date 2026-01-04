using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Messaging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Domain.Messaging.RabbitMq;

public sealed class DomainEventSubscriber : IDomainEventSubscriber, IAsyncDisposable
{
    private readonly IRabbitMqConnectionProvider _connectionProvider;
    private readonly IServiceProvider _serviceProvider;
    private readonly IRabbitMqConfiguration _configuration;
    private readonly ILogger<DomainEventSubscriber> _logger;
    private bool _disposed;
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly ConcurrentDictionary<string, ConsumerRegistration> _registrations = new();

    public DomainEventSubscriber(
        IRabbitMqConnectionProvider connectionProvider,
        IServiceProvider serviceProvider,
        IRabbitMqConfiguration configuration,
        ILogger<DomainEventSubscriber> logger)
    {
        _connectionProvider = connectionProvider;
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task Subscribe<TEvent>(string aggregateType, string eventType, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(DomainEventSubscriber));

        var exchange = $"{_configuration.BoundedContext}.{aggregateType}";
        var routingKey = eventType;
        var queue = $"{exchange}.{eventType}";

        var subscriptionKey = queue;
        _logger.LogInformation(
            "Subscribing: key={SubscriptionKey} exchange={Exchange} routingKey={RoutingKey} queue={Queue}.",
            subscriptionKey,
            exchange,
            routingKey,
            queue
        );

        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        var registration = new ConsumerRegistration(
            subscriptionKey,
            linkedCts,
            _connectionProvider,
            (channel, token) => StartConsumer<TEvent>(channel, exchange, routingKey, queue, token));

        if (!_registrations.TryAdd(subscriptionKey, registration))
        {
            _logger.LogDebug("Subscription already exists: key={SubscriptionKey}.", subscriptionKey);
            await registration.DisposeAsync();
            return;
        }
        await registration.StartConsumer(linkedCts.Token);
    }

    private async Task<string> StartConsumer<TEvent>(
        IChannel channel,
        string exchange,
        string routingKey,
        string queue,
        CancellationToken cancellationToken)
    {
        channel.CallbackExceptionAsync += OnChannelCallbackException;
        channel.ChannelShutdownAsync += OnChannelShutdown;

        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);

        var queueArgs = new Dictionary<string, object?>
        {
            { "x-queue-type", "quorum" }
        };

        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments: queueArgs, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(queue, exchange, routingKey, cancellationToken: cancellationToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.RegisteredAsync += OnConsumerRegistered;
        consumer.UnregisteredAsync += OnConsumerUnregistered;
        consumer.ShutdownAsync += OnConsumerShutdown;
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                var body = eventArgs.Body.ToArray();
                var messageString = Encoding.UTF8.GetString(body);
                var envelope = JsonSerializer.Deserialize<Envelope<TEvent>>(messageString)
                    ?? throw new InvalidOperationException("Unable to process message with empty body.");

                var handlers = _serviceProvider.GetServices<IMessageHandler<TEvent>>();
                await Task.WhenAll(handlers.Select(handler => handler.Handle(envelope)));

                await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Message handling failed: exchange={Exchange} routingKey={RoutingKey} deliveryTag={DeliveryTag}.",
                    exchange,
                    routingKey,
                    eventArgs.DeliveryTag
                );

                try
                {
                    await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false, cancellationToken: cancellationToken);
                }
                catch
                {
                    // If the channel is already closed, there's nothing sensible we can do here.
                }
            }
        };

        var consumerTag = await channel.BasicConsumeAsync(queue: queue, autoAck: false, consumer, cancellationToken: cancellationToken);
        _logger.LogInformation(
            "Consumer started: tag={ConsumerTag} exchange={Exchange} routingKey={RoutingKey} queue={Queue}.",
            consumerTag,
            exchange,
            routingKey,
            queue
        );
        return consumerTag;

        Task OnChannelCallbackException(object? sender, CallbackExceptionEventArgs eventArgs)
        {
            _logger.LogError(eventArgs.Exception, "Subscriber channel callback exception.");
            return Task.CompletedTask;
        }

        Task OnChannelShutdown(object? sender, ShutdownEventArgs eventArgs)
        {
            _logger.LogWarning(
                "Subscriber channel shutdown: replyCode={ReplyCode} replyText={ReplyText} initiator={Initiator}.",
                eventArgs.ReplyCode,
                eventArgs.ReplyText,
                eventArgs.Initiator
            );
            return Task.CompletedTask;
        }

        Task OnConsumerRegistered(object? sender, ConsumerEventArgs eventArgs)
        {
            _logger.LogInformation("Consumer registered: tags={ConsumerTags}.", string.Join(",", eventArgs.ConsumerTags));
            return Task.CompletedTask;
        }

        Task OnConsumerUnregistered(object? sender, ConsumerEventArgs eventArgs)
        {
            _logger.LogInformation("Consumer unregistered: tags={ConsumerTags}.", string.Join(",", eventArgs.ConsumerTags));
            return Task.CompletedTask;
        }

        Task OnConsumerShutdown(object? sender, ShutdownEventArgs eventArgs)
        {
            _logger.LogWarning(
                "Consumer shutdown: replyCode={ReplyCode} replyText={ReplyText} initiator={Initiator}.",
                eventArgs.ReplyCode,
                eventArgs.ReplyText,
                eventArgs.Initiator
            );
            return Task.CompletedTask;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        await _disposeCts.CancelAsync();
        _disposeCts.Dispose();

        foreach (var registration in _registrations.Values)
        {
            await registration.DisposeAsync();
        }

        _registrations.Clear();

        GC.SuppressFinalize(this);
    }

    private sealed class ConsumerRegistration : IAsyncDisposable
    {
        private readonly string _key;
        private readonly Func<IChannel, CancellationToken, Task<string>> _consume;
        private readonly SemaphoreSlim _startSemaphore = new(1, 1);
        private readonly IRabbitMqConnectionProvider _connectionProvider;
        private readonly CancellationTokenSource _lifetimeCts;
        private IChannel? _channel;
        private bool _disposed;

        public ConsumerRegistration(
            string key,
            CancellationTokenSource lifetimeCts,
            IRabbitMqConnectionProvider connectionProvider,
            Func<IChannel, CancellationToken, Task<string>> consume)
        {
            _key = key;
            _lifetimeCts = lifetimeCts;
            _connectionProvider = connectionProvider;
            _consume = consume;
        }

        public async Task StartConsumer(CancellationToken cancellationToken)
        {
            await _startSemaphore.WaitAsync(cancellationToken);
            try
            {
                if (_disposed)
                {
                    return;
                }

                if (_channel is { IsOpen: true })
                {
                    return;
                }

                if (_channel is not null)
                {
                    try
                    {
                        await _channel.DisposeAsync();
                    }
                    catch
                    {
                    }

                    _channel = null;
                }

                var connection = await _connectionProvider.GetConnection(cancellationToken);
                var newChannel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(
                        publisherConfirmationsEnabled: false,
                        publisherConfirmationTrackingEnabled: false,
                        outstandingPublisherConfirmationsRateLimiter: null,
                        consumerDispatchConcurrency: 1),
                    cancellationToken);
                await _consume(newChannel, cancellationToken);
                _channel = newChannel;
            }
            finally
            {
                _startSemaphore.Release();
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            try
            {
                _lifetimeCts.Cancel();
                _lifetimeCts.Dispose();
            }
            catch
            {
            }

            try
            {
                if (_channel is not null)
                {
                    await _channel.CloseAsync();
                    await _channel.DisposeAsync();
                }
            }
            catch
            {
            }

            _startSemaphore.Dispose();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Domain.Messaging.Abstractions;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Domain.Messaging.RabbitMq;

internal sealed class DomainEventPublisher : IDomainEventPublisher, IAsyncDisposable
{
    private readonly IRabbitMqConnectionProvider _connectionProvider;
    private readonly IRabbitMqConfiguration _configuration;
    private readonly ILogger<DomainEventPublisher> _logger;
    private readonly SemaphoreSlim _connectSemaphore = new(1, 1);
    private readonly SemaphoreSlim _publishSemaphore = new(1, 1);
    private IChannel? _channel;
    private readonly object _pendingSync = new();
    private PendingPublish? _pending;

    public DomainEventPublisher(
        IRabbitMqConnectionProvider connectionProvider,
        IRabbitMqConfiguration configuration,
        ILogger<DomainEventPublisher> logger)
    {
        _connectionProvider = connectionProvider;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task Connect(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return;
        }

        await _connectSemaphore.WaitAsync(cancellationToken);
        try
        {
            if (_channel is { IsOpen: true })
            {
                return;
            }

            if (_channel is not null)
            {
                _logger.LogWarning("Reconnecting publisher channel.");
                DetachChannelHandlers(_channel);
                await _channel.DisposeAsync();
                FailPending(new InvalidOperationException("Publisher channel was reconnected."));
            }

            _logger.LogInformation("Creating publisher channel.");
            var connection = await _connectionProvider.GetConnection(cancellationToken);
            _channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true,
                    outstandingPublisherConfirmationsRateLimiter: null,
                    consumerDispatchConcurrency: null),
                cancellationToken);
            AttachChannelHandlers(_channel);
            _logger.LogInformation("Publisher channel created.");
        }
        finally
        {
            _connectSemaphore.Release();
        }
    }

    public async Task Publish<TEvent>(string aggregateType, string eventType, Envelope<TEvent> message, CancellationToken cancellationToken)
    {
        if (_channel is not { IsOpen: true })
        {
            throw new InvalidOperationException("Publisher channel is not connected.");
        }

        await _publishSemaphore.WaitAsync(cancellationToken);
        try
        {
            await InternalPublish(aggregateType, eventType, message, cancellationToken);
        }
        finally
        {
            _publishSemaphore.Release();
        }
    }

    private async Task InternalPublish<TEvent>(string aggregateType, string eventType, Envelope<TEvent> message, CancellationToken cancellationToken)
    {
        if (_channel is not { IsOpen: true })
        {
            throw new InvalidOperationException("Publisher channel is not connected.");
        }

        var exchange = $"{_configuration.BoundedContext}.{aggregateType}";
        var body = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(message));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        var publishSequenceNumber = await _channel.GetNextPublishSequenceNumberAsync(cancellationToken);

        _logger.LogDebug(
            "Publishing message: exchange={Exchange} routingKey={RoutingKey} publishSequenceNumber={PublishSequenceNumber}.",
            exchange,
            eventType,
            publishSequenceNumber
        );

        properties.Headers ??= new Dictionary<string, object?>();
        properties.Headers[Constants.PublishSequenceNumberHeader] = publishSequenceNumber;

        var completionSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        SetPending(publishSequenceNumber, completionSource);

        await using var cancellationRegistration = cancellationToken.Register(() =>
        {
            TryCancelPending(publishSequenceNumber, cancellationToken);
        });

        try
        {
            await _channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
            await _channel.BasicPublishAsync(exchange, eventType, mandatory: true, properties, body, cancellationToken: cancellationToken);
            await completionSource.Task.WaitAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            TryFailPending(publishSequenceNumber, ex);

            throw;
        }
        finally
        {
            ClearPending(publishSequenceNumber);
        }
    }

    private void AttachChannelHandlers(IChannel channel)
    {
        channel.BasicAcksAsync += OnAck;
        channel.BasicNacksAsync += OnNack;
        channel.BasicReturnAsync += OnReturn;
        channel.CallbackExceptionAsync += OnCallbackException;
        channel.ChannelShutdownAsync += OnChannelShutdown;
    }

    private void DetachChannelHandlers(IChannel channel)
    {
        channel.BasicAcksAsync -= OnAck;
        channel.BasicNacksAsync -= OnNack;
        channel.BasicReturnAsync -= OnReturn;
        channel.CallbackExceptionAsync -= OnCallbackException;
        channel.ChannelShutdownAsync -= OnChannelShutdown;
    }

    private Task OnAck(object? sender, BasicAckEventArgs eventArgs)
    {
        _logger.LogDebug(
            "Publisher confirm ack: deliveryTag={DeliveryTag} multiple={Multiple}.",
            eventArgs.DeliveryTag,
            eventArgs.Multiple
        );
        TryCompletePendingFromAck(eventArgs);

        return Task.CompletedTask;
    }

    private Task OnNack(object? sender, BasicNackEventArgs eventArgs)
    {
        _logger.LogWarning(
            "Publisher confirm nack: deliveryTag={DeliveryTag} multiple={Multiple}.",
            eventArgs.DeliveryTag,
            eventArgs.Multiple
        );
        TryFailPendingFromNack(eventArgs);

        return Task.CompletedTask;
    }

    private Task OnReturn(object? sender, BasicReturnEventArgs eventArgs)
    {
        _logger.LogWarning(
            "Publisher message returned: replyCode={ReplyCode} replyText={ReplyText} exchange={Exchange} routingKey={RoutingKey}.",
            eventArgs.ReplyCode,
            eventArgs.ReplyText,
            eventArgs.Exchange,
            eventArgs.RoutingKey
        );
        var exception = new InvalidOperationException(
            $"Message returned from broker: replyCode={eventArgs.ReplyCode}, replyText={eventArgs.ReplyText}, exchange={eventArgs.Exchange}, routingKey={eventArgs.RoutingKey}."
        );

        if (TryGetPublishSequenceNumber(eventArgs, out var publishSequenceNumber))
        {
            TryFailPending(publishSequenceNumber, exception);
            return Task.CompletedTask;
        }

        FailPending(exception);
        return Task.CompletedTask;
    }

    private Task OnCallbackException(object? sender, CallbackExceptionEventArgs eventArgs)
    {
        var exception = eventArgs.Exception ?? new InvalidOperationException("Channel callback exception.");
        _logger.LogError(exception, "Publisher channel callback exception.");
        FailPending(exception);
        if (sender is IChannel channel)
        {
            Interlocked.CompareExchange(ref _channel, null, channel);
        }

        return Task.CompletedTask;
    }

    private Task OnChannelShutdown(object? sender, ShutdownEventArgs eventArgs)
    {
        _logger.LogWarning(
            "Publisher channel shutdown: replyCode={ReplyCode} replyText={ReplyText} initiator={Initiator}.",
            eventArgs.ReplyCode,
            eventArgs.ReplyText,
            eventArgs.Initiator
        );
        FailPending(new InvalidOperationException($"Channel shutdown: {eventArgs.ReplyCode} {eventArgs.ReplyText}."));
        if (sender is IChannel channel)
        {
            Interlocked.CompareExchange(ref _channel, null, channel);
        }

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _connectSemaphore.Dispose();
        _publishSemaphore.Dispose();

        if (_channel is not null)
        {
            DetachChannelHandlers(_channel);
            await _channel.DisposeAsync();
        }

        FailPending(new ObjectDisposedException(nameof(DomainEventPublisher)));
    }

    private static bool TryGetPublishSequenceNumber(BasicReturnEventArgs eventArgs, out ulong publishSequenceNumber)
    {
        publishSequenceNumber = 0;

        var headers = eventArgs.BasicProperties?.Headers;
        if (headers is null)
        {
            return false;
        }

        if (!headers.TryGetValue(Constants.PublishSequenceNumberHeader, out var value) || value is null)
        {
            return false;
        }

        return value switch
        {
            ulong u => Set(u, out publishSequenceNumber),
            long l when l >= 0 => Set((ulong)l, out publishSequenceNumber),
            int i when i >= 0 => Set((ulong)i, out publishSequenceNumber),
            _ => false
        };

        static bool Set(ulong value, out ulong target)
        {
            target = value;
            return true;
        }
    }

    private void SetPending(ulong publishSequenceNumber, TaskCompletionSource completionSource)
    {
        lock (_pendingSync)
        {
            _pending = new PendingPublish(publishSequenceNumber, completionSource);
        }
    }

    private void ClearPending(ulong publishSequenceNumber)
    {
        lock (_pendingSync)
        {
            if (_pending?.PublishSequenceNumber == publishSequenceNumber)
            {
                _pending = null;
            }
        }
    }

    private void TryCompletePendingFromAck(BasicAckEventArgs eventArgs)
    {
        TaskCompletionSource? completionSource = null;
        lock (_pendingSync)
        {
            if (_pending is null)
            {
                return;
            }

            var matches = eventArgs.Multiple
                ? eventArgs.DeliveryTag >= _pending.PublishSequenceNumber
                : eventArgs.DeliveryTag == _pending.PublishSequenceNumber;

            if (!matches)
            {
                return;
            }

            completionSource = _pending.CompletionSource;
            _pending = null;
        }

        completionSource.TrySetResult();
    }

    private void TryFailPendingFromNack(BasicNackEventArgs eventArgs)
    {
        var exception = new InvalidOperationException($"Publish not confirmed (nack) for delivery tag {eventArgs.DeliveryTag}.");

        TaskCompletionSource? completionSource = null;
        lock (_pendingSync)
        {
            if (_pending is null)
            {
                return;
            }

            var matches = eventArgs.Multiple
                ? eventArgs.DeliveryTag >= _pending.PublishSequenceNumber
                : eventArgs.DeliveryTag == _pending.PublishSequenceNumber;

            if (!matches)
            {
                return;
            }

            completionSource = _pending.CompletionSource;
            _pending = null;
        }

        completionSource.TrySetException(exception);
    }

    private void TryFailPending(ulong publishSequenceNumber, Exception exception)
    {
        TaskCompletionSource? completionSource = null;
        lock (_pendingSync)
        {
            if (_pending?.PublishSequenceNumber != publishSequenceNumber)
            {
                return;
            }

            completionSource = _pending.CompletionSource;
            _pending = null;
        }

        completionSource.TrySetException(exception);
    }

    private void TryCancelPending(ulong publishSequenceNumber, CancellationToken cancellationToken)
    {
        TaskCompletionSource? completionSource = null;
        lock (_pendingSync)
        {
            if (_pending?.PublishSequenceNumber != publishSequenceNumber)
            {
                return;
            }

            completionSource = _pending.CompletionSource;
            _pending = null;
        }

        completionSource.TrySetCanceled(cancellationToken);
    }

    private void FailPending(Exception exception)
    {
        TaskCompletionSource? completionSource = null;
        lock (_pendingSync)
        {
            completionSource = _pending?.CompletionSource;
            _pending = null;
        }

        completionSource?.TrySetException(exception);
    }

    private sealed record PendingPublish(ulong PublishSequenceNumber, TaskCompletionSource CompletionSource);
}

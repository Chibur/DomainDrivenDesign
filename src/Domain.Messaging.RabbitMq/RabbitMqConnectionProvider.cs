using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Domain.Messaging.RabbitMq;

internal sealed class RabbitMqConnectionProvider(
    IRabbitMqConfiguration configuration,
    ILogger<RabbitMqConnectionProvider> logger) : IRabbitMqConnectionProvider, IDisposable
{
    private readonly SemaphoreSlim _sync = new(1, 1);
    private IConnection? _connection;
    private bool _disposed;

    public async Task<IConnection> GetConnection(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(RabbitMqConnectionProvider));
        }

        var current = _connection;
        if (current is { IsOpen: true })
        {
            return current;
        }

        await _sync.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                DetachConnectionHandlers(_connection);
                _connection.Dispose();
            }

            logger.LogInformation("Creating RabbitMQ connection.");
            var newConnection = await CreateConnection(cancellationToken);
            AttachConnectionHandlers(newConnection);
            _connection = newConnection;
            logger.LogInformation("RabbitMQ connection created.");
            return newConnection;
        }
        finally
        {
            _sync.Release();
        }
    }

    private async Task<IConnection> CreateConnection(CancellationToken cancellationToken)
    {
        if (configuration.Nodes.Count == 0)
        {
            throw new InvalidOperationException("No RabbitMQ nodes configured.");
        }

        var factory = new ConnectionFactory
        {
            UserName = configuration.Username,
            Password = configuration.Password,
            VirtualHost = configuration.VirtualHost,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            ClientProvidedName = $"app:{Environment.MachineName}"
        };

        var endpoints = new List<AmqpTcpEndpoint>(configuration.Nodes.Count);
        foreach (var node in configuration.Nodes)
        {
            endpoints.Add(new AmqpTcpEndpoint(node.Host, node.Port));
        }

        logger.LogInformation(
            "Connecting to RabbitMQ endpoints: {Endpoints}.",
            string.Join(",", endpoints)
        );

        return await factory.CreateConnectionAsync(endpoints, cancellationToken);
    }

    private void AttachConnectionHandlers(IConnection connection)
    {
        connection.CallbackExceptionAsync += OnCallbackException;
        connection.ConnectionShutdownAsync += OnConnectionShutdown;
        connection.ConnectionBlockedAsync += OnConnectionBlocked;
        connection.ConnectionUnblockedAsync += OnConnectionUnblocked;
        connection.RecoverySucceededAsync += OnRecoverySucceeded;
        connection.ConnectionRecoveryErrorAsync += OnConnectionRecoveryError;
        connection.ConsumerTagChangeAfterRecoveryAsync += OnConsumerTagChangeAfterRecovery;
        connection.QueueNameChangedAfterRecoveryAsync += OnQueueNameChangedAfterRecovery;
        connection.RecoveringConsumerAsync += OnRecoveringConsumer;
    }

    private void DetachConnectionHandlers(IConnection connection)
    {
        connection.CallbackExceptionAsync -= OnCallbackException;
        connection.ConnectionShutdownAsync -= OnConnectionShutdown;
        connection.ConnectionBlockedAsync -= OnConnectionBlocked;
        connection.ConnectionUnblockedAsync -= OnConnectionUnblocked;
        connection.RecoverySucceededAsync -= OnRecoverySucceeded;
        connection.ConnectionRecoveryErrorAsync -= OnConnectionRecoveryError;
        connection.ConsumerTagChangeAfterRecoveryAsync -= OnConsumerTagChangeAfterRecovery;
        connection.QueueNameChangedAfterRecoveryAsync -= OnQueueNameChangedAfterRecovery;
        connection.RecoveringConsumerAsync -= OnRecoveringConsumer;
    }

    private Task OnConnectionShutdown(object? sender, ShutdownEventArgs eventArgs)
    {
        logger.LogWarning(
            "RabbitMQ connection shutdown: replyCode={ReplyCode} replyText={ReplyText} initiator={Initiator}.",
            eventArgs.ReplyCode,
            eventArgs.ReplyText,
            eventArgs.Initiator
        );
        return Task.CompletedTask;
    }

    private Task OnCallbackException(object? sender, CallbackExceptionEventArgs eventArgs)
    {
        logger.LogError(eventArgs.Exception, "RabbitMQ connection callback exception.");
        return Task.CompletedTask;
    }

    private Task OnConnectionBlocked(object? sender, ConnectionBlockedEventArgs eventArgs)
    {
        logger.LogWarning("RabbitMQ connection blocked: {Reason}.", eventArgs.Reason);
        return Task.CompletedTask;
    }

    private Task OnConnectionUnblocked(object? sender, AsyncEventArgs eventArgs)
    {
        logger.LogInformation("RabbitMQ connection unblocked.");
        return Task.CompletedTask;
    }

    private Task OnRecoverySucceeded(object? sender, AsyncEventArgs eventArgs)
    {
        logger.LogInformation("RabbitMQ connection recovery succeeded.");
        return Task.CompletedTask;
    }

    private Task OnConnectionRecoveryError(object? sender, ConnectionRecoveryErrorEventArgs eventArgs)
    {
        logger.LogError(eventArgs.Exception, "RabbitMQ connection recovery error.");
        return Task.CompletedTask;
    }

    private Task OnConsumerTagChangeAfterRecovery(object? sender, ConsumerTagChangedAfterRecoveryEventArgs eventArgs)
    {
        logger.LogInformation(
            "RabbitMQ consumer tag changed after recovery: oldTag={OldTag} newTag={NewTag}.",
            eventArgs.TagBefore,
            eventArgs.TagAfter
        );
        return Task.CompletedTask;
    }

    private Task OnQueueNameChangedAfterRecovery(object? sender, QueueNameChangedAfterRecoveryEventArgs eventArgs)
    {
        logger.LogInformation(
            "RabbitMQ queue name changed after recovery: oldName={OldName} newName={NewName}.",
            eventArgs.NameBefore,
            eventArgs.NameAfter
        );
        return Task.CompletedTask;
    }

    private Task OnRecoveringConsumer(object? sender, RecoveringConsumerEventArgs eventArgs)
    {
        logger.LogInformation("RabbitMQ recovering consumer: tag={Tag}.", eventArgs.ConsumerTag);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            if (_connection is not null)
            {
                DetachConnectionHandlers(_connection);
                _connection.Dispose();
            }
        }
        catch
        {
            // swallow on dispose
        }

        _sync.Dispose();
    }
}

using RabbitMQ.Client;

namespace Domain.Messaging.RabbitMq;

public class RabbitMqChannelFactory : IAsyncDisposable, IRabbitMqChannelFactory
{
    private readonly IConnection _connection;

    public RabbitMqChannelFactory(string uri)
    {
        var factory = new ConnectionFactory { Uri = new Uri(uri) };

        _connection = factory.CreateConnectionAsync().GetAwaiter().GetResult();
    }

    public IChannel CreateChannel() => _connection.CreateChannelAsync().GetAwaiter().GetResult();

    public async ValueTask DisposeAsync()
    {
        if (_connection == null)
        {
            return;
        }

        await _connection.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}

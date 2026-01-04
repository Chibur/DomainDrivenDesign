using System.Threading;
using System.Threading.Tasks;
using RabbitMQ.Client;

namespace Domain.Messaging.RabbitMq;

public interface IRabbitMqConnectionProvider
{
    Task<IConnection> GetConnection(CancellationToken cancellationToken = default);
}

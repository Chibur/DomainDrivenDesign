using RabbitMQ.Client;

namespace Domain.Messaging.RabbitMq;

public interface IRabbitMqChannelFactory
{
    IChannel CreateChannel();
}

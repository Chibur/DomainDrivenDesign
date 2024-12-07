using System.Globalization;
using System.Text;
using Domain.Messaging.Abstractions;
using EasyNetQ;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;

namespace Domain.Messaging.RabbitMq.Extensions
{
    public static class BusExtensions
    {
        public static async Task<IBus> Subscribe<T>(
            this IBus bus,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken,
            string serviceName,
            params string[] additionalQueueNameParameters
        )
        {
            var queueNameBuilder = new StringBuilder();
            queueNameBuilder.Append(serviceName);

            foreach (var parameter in additionalQueueNameParameters)
            {
                queueNameBuilder.Append('.');
                queueNameBuilder.Append(parameter);
            }

            var exchangeName = queueNameBuilder.ToString();

            queueNameBuilder.AppendFormat(CultureInfo.InvariantCulture, $".{typeof(T).Name}");
            var queueName = queueNameBuilder.ToString();

            var exchange = await bus.Advanced.ExchangeDeclareAsync(exchangeName, ExchangeType.Direct);
            var queue = await bus.Advanced.QueueDeclareAsync(queueName);
            await bus.Advanced.BindAsync(exchange, queue, typeof(T).Name);

            bus.Advanced.Consume(c =>
                c.ForQueue<string>(
                    queue,
                    async (message, messageInfo) =>
                    {
                        var envelope = JsonConvert.DeserializeObject<Envelope<T>>(message.Body);
                        var handlers = serviceProvider.GetServices<IMessageHandler<T>>();
                        foreach (var handler in handlers)
                        {
                            await handler.Handle(envelope);
                        }
                    }
                )
            );

            return bus;
        }

        public static async Task Publish(this IBus bus, string message, string exchangeName, string routingKey, CancellationToken cancellationToken)
        {
            var wrappedMessage = new Message<string>(message);
            await bus.Advanced.PublishAsync(exchangeName, routingKey, null, null, wrappedMessage, cancellationToken);
        }
    }
}

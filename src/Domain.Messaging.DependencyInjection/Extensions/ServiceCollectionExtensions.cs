using EasyNetQ;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Domain.Messaging.DependencyInjection.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddRabbitMQ(this IServiceCollection services, IConfiguration configuration)
        {
            var rabbitMqConnectionString = configuration.GetSection("RabbitMQ:ConnectionString").Value;
            services.AddEasyNetQ(rabbitMqConnectionString!);
            return services;
        }
    }
}

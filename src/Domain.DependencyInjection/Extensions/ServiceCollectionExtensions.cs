using Domain.Abstractions;
using Domain.Messaging.DependencyInjection.Extensions;
using Domain.Persistence.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Domain.DependencyInjection.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddDomain(this IServiceCollection services, IConfiguration configuration) =>
            services
                .AddSqlPersistence(configuration)
                .AddRabbitMQ(configuration)
                .AddTransient<IAggregateDispatcher, AggregateDispatcher>()
                .AddTransient(typeof(IAggregateReader<,>), typeof(AggregateReader<,>));
    }
}

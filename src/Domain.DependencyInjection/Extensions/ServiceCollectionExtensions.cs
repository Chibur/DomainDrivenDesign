using Domain.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NotificationService.Infrastructure.Messaging.Public.Extensions;
using NotificationService.Infrastructure.SqlPersistance.Public.Extensions;

namespace Domain.DependencyInjection.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddDomain(this IServiceCollection services, IConfiguration configuration) =>
            services.AddSqlPersistence(configuration).AddRabbitMQ(configuration).AddTransient<IAggregateDispatcher, AggregateDispatcher>().AddTransient(typeof(IAggregateReader<,>), typeof(AggregateReader<,>));
    }
}

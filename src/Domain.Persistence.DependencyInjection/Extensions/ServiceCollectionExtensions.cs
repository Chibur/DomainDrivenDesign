using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace NotificationService.Infrastructure.SqlPersistance.Public.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddSqlPersistence(this IServiceCollection services, IConfiguration configuration) =>
            services
                .AddTransient<IAggregateUnitOfWork>(s => new AggregateUnitOfWork(configuration["SqlDatabase:ConnectionString"]!))
                .AddTransient<IAggregateStoreReadRepository>(s => new AggregateStoreReadRepository(configuration["SqlDatabase:ConnectionString"]!));
    }
}

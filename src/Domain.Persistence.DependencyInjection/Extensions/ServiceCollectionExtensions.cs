using Domain.Persistence.Abstractions;
using Domain.Persistence.MsSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Domain.Persistence.DependencyInjection.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddSqlPersistence(this IServiceCollection services, IConfiguration configuration) =>
            services
                .AddTransient<IAggregateUnitOfWork>(s => new AggregateUnitOfWork(configuration["SqlDatabase:ConnectionString"]!))
                .AddTransient<IAggregateStoreReadRepository>(s => new AggregateStoreReadRepository(configuration["SqlDatabase:ConnectionString"]!));
    }
}

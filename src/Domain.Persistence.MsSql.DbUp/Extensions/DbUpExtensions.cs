using DbUp.Reboot.Builder;

namespace Domain.Persistence.MsSql.DbUp.Extensions
{
    public static class DbUpExtensions
    {
        public static UpgradeEngineBuilder WithDomainPersistence(this UpgradeEngineBuilder builder)
        {
            return builder
                .WithScriptsEmbeddedInAssembly(typeof(DbUpExtensions).Assembly);
        }
    }
}

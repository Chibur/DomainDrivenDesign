using DbUp.Reboot.Builder;

namespace NotificationService.Infrastructure.SqlDbUp.Extensions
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

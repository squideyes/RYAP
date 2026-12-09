using Microsoft.Extensions.DependencyInjection;
using RYAP.Core;

namespace RYAP.Data;

public static class DataServiceCollectionExtensions
{
    public static IServiceCollection AddRyapData(
        this IServiceCollection services, Func<IServiceProvider, string> connectionString)
    {
        ArgumentNullException.ThrowIfNull(connectionString);

        services.AddSingleton(sp => new SqliteConnectionFactory(connectionString(sp)));
        services.AddSingleton<IJokeRepository, SqliteJokeRepository>();
        services.AddSingleton<DatabaseMigrator>();
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}

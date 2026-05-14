using Application;
using Microsoft.Extensions.DependencyInjection;
using Neo4j.Driver;

namespace Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers all Infrastructure services into the DI container.
    /// Called from Api/Program.cs so the Api project never references Neo4j directly.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string neo4jUri,
        string neo4jUser,
        string neo4jPassword)
    {
        services.AddSingleton<IDriver>(_ =>
            GraphDatabase.Driver(neo4jUri, AuthTokens.Basic(neo4jUser, neo4jPassword)));

        services.AddScoped<IGraphRepository, Neo4jGraphRepository>();
        services.AddScoped<IEntitlementService, Neo4jEntitlementService>();
        services.AddScoped<ISeedService, SeedService>();

        return services;
    }
}

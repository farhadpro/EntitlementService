using Application;
using Domain;
using Microsoft.Extensions.Logging;
using Neo4j.Driver;

namespace Infrastructure;

/// <summary>
/// Implements entitlement checks by traversing a Neo4j property graph.
///
/// Graph model (BIAN-aligned):
///
///   (:Party)-[:HAS_ROLE]->(:PartyRole)
///              -[:HAS_PERMISSION]->(:Permission)
///                  -[:ON_RESOURCE]->(:Resource)
///
/// A single Cypher path-match is the entire check — no joins, no N+1.
/// </summary>
public sealed class Neo4jEntitlementService : IEntitlementService
{
    private readonly IDriver _driver;
    private readonly ILogger<Neo4jEntitlementService> _logger;

    public Neo4jEntitlementService(IDriver driver, ILogger<Neo4jEntitlementService> logger)
    {
        _driver = driver;
        _logger = logger;
    }

    public async Task<EntitlementCheckResult> CheckAsync(
        EntitlementCheckRequest request,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Checking entitlement: subject={Subject} permission={Permission} resource={Resource}",
            request.SubjectId, request.Permission, request.ResourceId);

        // Walk the full 4-hop path in a single Cypher statement.
        // LIMIT 1 is intentional — we only need to know *whether* a path exists
        // and which role granted it; we don't need every matching path.
        const string cypher = @"
            MATCH (p:Party {id: $subjectId})
                  -[:HAS_ROLE]->(r:PartyRole)
                  -[:HAS_PERMISSION]->(pm:Permission {name: $permission})
                  -[:ON_RESOURCE]->(res:Resource {id: $resourceId})
            RETURN r.name  AS roleName,
                   pm.name AS permission
            LIMIT 1
        ";

        await using var session = _driver.AsyncSession();

        var result = await session.ExecuteReadAsync(async tx =>
        {
            var cursor = await tx.RunAsync(cypher, new
            {
                subjectId  = request.SubjectId,
                permission = request.Permission,
                resourceId = request.ResourceId
            });

            // FetchAsync returns false when there are no rows
            if (!await cursor.FetchAsync())
                return null;

            return new
            {
                RoleName   = cursor.Current["roleName"].As<string>(),
                Permission = cursor.Current["permission"].As<string>()
            };
        });

        if (result is null)
        {
            _logger.LogInformation("Decision: DENY — no matching entitlement path found");
            return new EntitlementCheckResult(Decision.Deny, "No matching entitlement found", null, null);
        }

        _logger.LogInformation("Decision: ALLOW — granted via role {Role}", result.RoleName);
        return new EntitlementCheckResult(
            Decision.Allow,
            $"Granted via role {result.RoleName}",
            result.RoleName,
            result.Permission);
    }
}

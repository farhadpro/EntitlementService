using Application;
using Domain;
using Neo4j.Driver;

namespace Infrastructure;

/// <summary>
/// Neo4j implementation of IGraphRepository.
/// Each public method issues a MERGE statement so calls are idempotent.
/// The session is opened per-call; for bulk operations (seed) the caller
/// should use SeedAsync which batches everything in one transaction.
/// </summary>
public sealed class Neo4jGraphRepository : IGraphRepository
{
    private readonly IDriver _driver;

    public Neo4jGraphRepository(IDriver driver) => _driver = driver;

    public async Task ClearAsync(CancellationToken ct = default)
    {
        await WriteAsync("MATCH (n) DETACH DELETE n", new { });
    }

    public async Task UpsertPartyAsync(Party party, CancellationToken ct = default)
    {
        await WriteAsync(@"
            MERGE (p:Party {id: $id})
            SET   p.name     = $name,
                  p.partyType = $partyType",
            new { id = party.PartyId, name = party.PartyName, partyType = party.PartyType });
    }

    public async Task UpsertPartyRoleAsync(PartyRole role, CancellationToken ct = default)
    {
        await WriteAsync(@"
            MERGE (r:PartyRole {id: $id})
            SET   r.name             = $name,
                  r.roleType         = $roleType,
                  r.accountReference = $accountReference",
            new { id = role.RoleId, name = role.RoleName,
                  roleType = role.RoleType, accountReference = role.AccountReference });
    }

    public async Task UpsertEntitlementAsync(Entitlement entitlement, CancellationToken ct = default)
    {
        await WriteAsync(@"
            MERGE (pm:Permission {id: $id})
            SET   pm.name         = $name,
                  pm.resourceType = $resourceType
            MERGE (res:Resource   {id: $resourceId})
            MERGE (pm)-[:ON_RESOURCE]->(res)",
            new { id            = entitlement.EntitlementId,
                  name          = entitlement.PermissionName,
                  resourceType  = entitlement.ResourceType,
                  resourceId    = entitlement.ResourceId ?? "*" });
    }

    public async Task AssignRoleToPartyAsync(string partyId, string roleId, CancellationToken ct = default)
    {
        await WriteAsync(@"
            MATCH (p:Party    {id: $partyId})
            MATCH (r:PartyRole {id: $roleId})
            MERGE (p)-[:HAS_ROLE]->(r)",
            new { partyId, roleId });
    }

    public async Task AssignEntitlementToRoleAsync(string roleId, string entitlementId, CancellationToken ct = default)
    {
        await WriteAsync(@"
            MATCH (r:PartyRole  {id: $roleId})
            MATCH (pm:Permission {id: $entitlementId})
            MERGE (r)-[:HAS_PERMISSION]->(pm)",
            new { roleId, entitlementId });
    }

    // ── Helper ─────────────────────────────────────────────────────────────

    private async Task WriteAsync(string cypher, object parameters)
    {
        await using var session = _driver.AsyncSession();
        await session.ExecuteWriteAsync(tx => tx.RunAsync(cypher, parameters));
    }
}

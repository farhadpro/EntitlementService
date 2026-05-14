using Domain;

namespace Application;

/// <summary>
/// Core entitlement-check contract.
/// Infrastructure implements this; Api consumes it.
/// </summary>
public interface IEntitlementService
{
    Task<EntitlementCheckResult> CheckAsync(EntitlementCheckRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// Loads demo graph data so the service is immediately exercisable.
/// </summary>
public interface ISeedService
{
    Task SeedAsync(CancellationToken ct = default);
}

/// <summary>
/// Low-level graph write operations used by the seed pipeline.
/// Each method maps to one node type or relationship in the graph schema.
/// Implementations run all operations inside a single transaction.
/// </summary>
public interface IGraphRepository
{
    Task ClearAsync(CancellationToken ct = default);
    Task UpsertPartyAsync(Party party, CancellationToken ct = default);
    Task UpsertPartyRoleAsync(PartyRole role, CancellationToken ct = default);
    Task UpsertEntitlementAsync(Entitlement entitlement, CancellationToken ct = default);
    Task AssignRoleToPartyAsync(string partyId, string roleId, CancellationToken ct = default);
    Task AssignEntitlementToRoleAsync(string roleId, string entitlementId, CancellationToken ct = default);
}


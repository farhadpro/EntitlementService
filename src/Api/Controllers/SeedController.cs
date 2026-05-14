using Application;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/seed")]
[Produces("application/json")]
public sealed class SeedController : ControllerBase
{
    private readonly ISeedService _seed;

    public SeedController(ISeedService seed) => _seed = seed;

    /// <summary>
    /// Load demo graph data. Safe to call multiple times (idempotent — clears first).
    /// </summary>
    /// <remarks>
    /// After seeding, try these checks against <c>POST /api/entitlements/check</c>:
    ///
    /// | subjectId | permission       | resourceId | expected |
    /// |-----------|------------------|------------|----------|
    /// | cust-1    | VIEW_ACCOUNT     | acc-1      | Allow    |
    /// | cust-1    | INITIATE_PAYMENT | acc-1      | Allow    |
    /// | cust-2    | VIEW_ACCOUNT     | acc-2      | Allow    |
    /// | cust-2    | VIEW_ACCOUNT     | acc-1      | Deny     |
    /// | cust-1    | VIEW_ACCOUNT     | acc-2      | Deny     |
    /// | cust-3    | VIEW_ACCOUNT     | acc-1      | Deny     |
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(typeof(SeedResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Seed(CancellationToken ct)
    {
        await _seed.SeedAsync(ct);
        return Ok(new SeedResponse(
            "Demo data loaded",
            new[]
            {
                new Scenario("cust-1", "VIEW_ACCOUNT",     "acc-1", "Allow",  "cust-1 owns acc-1 via AccountOwner role"),
                new Scenario("cust-1", "INITIATE_PAYMENT", "acc-1", "Allow",  "AccountOwner role also grants INITIATE_PAYMENT"),
                new Scenario("cust-2", "VIEW_ACCOUNT",     "acc-2", "Allow",  "cust-2 owns acc-2 via ReadOnlyCustomer role"),
                new Scenario("cust-2", "VIEW_ACCOUNT",     "acc-1", "Deny",   "cust-2's role is only linked to acc-2"),
                new Scenario("cust-1", "VIEW_ACCOUNT",     "acc-2", "Deny",   "cust-1's role is only linked to acc-1"),
                new Scenario("cust-3", "VIEW_ACCOUNT",     "acc-1", "Deny",   "cust-3 does not exist in the graph"),
            }));
    }

    public record SeedResponse(string Message, Scenario[] Scenarios);
    public record Scenario(string SubjectId, string Permission, string ResourceId,
                           string Expected, string Why);
}

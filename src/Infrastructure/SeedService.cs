using Application;
using Domain;
using Microsoft.Extensions.Logging;


namespace Infrastructure;

/// <summary>
/// Loads BIAN-aligned demo data into the graph.
///
/// Intentionally readable: domain objects are declared first so any developer
/// can understand the scenario without reading Cypher.
///
/// Parties
/// ───────
///   cust-1  Farhad Abaei   — standard retail customer, owns acc-1
///   cust-2  Sara Abaei     — read-only customer, owns acc-2
///   cust-3  James O'Brien   — wealth customer with two roles (acc-3 + joint acc-1)
///   emp-1   Layla Hosseini  — internal advisor, cross-customer read access
///
/// Graph
/// ─────
///   cust-1 → AccountOwner       → VIEW_ACCOUNT     → acc-1
///                                → INITIATE_PAYMENT → acc-1
///                                → VIEW_STATEMENT   → acc-1
///
///   cust-2 → ReadOnlyCustomer   → VIEW_ACCOUNT     → acc-2
///
///   cust-3 → WealthCustomer     → VIEW_ACCOUNT     → acc-3
///                                → INITIATE_PAYMENT → acc-3
///                                → VIEW_INVESTMENT  → inv-1
///
///   emp-1  → WealthAdvisor      → VIEW_ACCOUNT     → acc-3  (advisor read on client account)
///                                → VIEW_INVESTMENT  → inv-1
///
/// Key interview scenarios
/// ───────────────────────
///   cust-1 / VIEW_ACCOUNT     / acc-1  → Allow  (basic ownership)
///   cust-1 / INITIATE_PAYMENT / acc-1  → Allow  (payment on own account)
///   cust-1 / VIEW_INVESTMENT  / inv-1  → Deny   (retail has no investment access)
///   cust-2 / VIEW_ACCOUNT     / acc-2  → Allow  (read-only own account)
///   cust-2 / INITIATE_PAYMENT / acc-2  → Deny   (read-only cannot initiate)
///   cust-2 / VIEW_ACCOUNT     / acc-1  → Deny   (wrong resource)
///   cust-3 / VIEW_ACCOUNT     / acc-3  → Allow  (wealth customer own account)
///   cust-3 / VIEW_INVESTMENT  / inv-1  → Allow  (wealth customer has investment access)
///   cust-3 / INITIATE_PAYMENT / acc-1  → Deny   (joint holder is view-only on acc-1)
///   emp-1  / VIEW_ACCOUNT     / acc-3  → Allow  (advisor read on assigned client)
///   emp-1  / VIEW_ACCOUNT     / acc-1  → Deny   (advisor not assigned to acc-1)
///   emp-1  / INITIATE_PAYMENT / acc-3  → Deny   (advisors cannot initiate payments)
/// </summary>
public sealed class SeedService : ISeedService
{
    private readonly IGraphRepository _repository;
    private readonly ILogger<SeedService> _logger;

    public SeedService(IGraphRepository repository, ILogger<SeedService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Clearing existing graph data…");
        await _repository.ClearAsync(ct);

        // ── Parties ────────────────────────────────────────────────────────
        var parties = new[]
        {
            new Party("cust-1", "Farhad Abaei",  "Customer"),
            new Party("cust-2", "Sara Abaei",    "Customer"),
            new Party("cust-3", "James O'Brien",  "Customer"),  
            new Party("emp-1",  "Layla Hosseini", "Employee"),  // internal advisor
        };

        // ── Party Roles ────────────────────────────────────────────────────
        var roles = new[]
        {
            new PartyRole("role-account-owner",    "AccountOwner",       "CustomerRole", null),
            new PartyRole("role-readonly-customer", "ReadOnlyCustomer",   "CustomerRole", null),
            new PartyRole("role-wealth-customer",   "WealthCustomer",     "CustomerRole", null),
            new PartyRole("role-joint-holder",      "JointAccountHolder", "CustomerRole", null),
            new PartyRole("role-wealth-advisor",    "WealthAdvisor",      "EmployeeRole", null),
        };

        // ── Entitlements ───────────────────────────────────────────────────

        // AccountOwner on acc-1
        var entitlements = new[]
        {
            new Entitlement("ent-owner-view-acc1",     "VIEW_ACCOUNT",     "CurrentAccount", "acc-1", true),
            new Entitlement("ent-owner-payment-acc1",  "INITIATE_PAYMENT", "Payment",        "acc-1", true),
            new Entitlement("ent-owner-statement-acc1","VIEW_STATEMENT",   "CurrentAccount", "acc-1", true),

            // ReadOnlyCustomer on acc-2
            new Entitlement("ent-ro-view-acc2",        "VIEW_ACCOUNT",     "CurrentAccount", "acc-2", true),

            // WealthCustomer on acc-3 and inv-1
            new Entitlement("ent-wealth-view-acc3",    "VIEW_ACCOUNT",     "CurrentAccount", "acc-3", true),
            new Entitlement("ent-wealth-payment-acc3", "INITIATE_PAYMENT", "Payment",        "acc-3", true),
            new Entitlement("ent-wealth-investment",   "VIEW_INVESTMENT",  "Investment",     "inv-1", true),

            // JointAccountHolder on acc-1 — view only, no payment
            new Entitlement("ent-joint-view-acc1",     "VIEW_ACCOUNT",     "CurrentAccount", "acc-1", true),

            // WealthAdvisor — read access to client account and investments
            new Entitlement("ent-advisor-view-acc3",   "VIEW_ACCOUNT",     "CurrentAccount", "acc-3", true),
            new Entitlement("ent-advisor-investment",  "VIEW_INVESTMENT",  "Investment",     "inv-1", true),
        };

        // ── Insert nodes ───────────────────────────────────────────────────
        foreach (var party in parties) await _repository.UpsertPartyAsync(party, ct);
        foreach (var role in roles) await _repository.UpsertPartyRoleAsync(role, ct);
        foreach (var entitlement in entitlements) await _repository.UpsertEntitlementAsync(entitlement, ct);

        // ── Party → Role assignments ───────────────────────────────────────
        await _repository.AssignRoleToPartyAsync("cust-1", "role-account-owner", ct);
        await _repository.AssignRoleToPartyAsync("cust-2", "role-readonly-customer", ct);
        await _repository.AssignRoleToPartyAsync("cust-3", "role-wealth-customer", ct);
        await _repository.AssignRoleToPartyAsync("emp-1", "role-wealth-advisor", ct);

        // ── Role → Entitlement assignments ────────────────────────────────
        await _repository.AssignEntitlementToRoleAsync("role-account-owner", "ent-owner-view-acc1", ct);
        await _repository.AssignEntitlementToRoleAsync("role-account-owner", "ent-owner-payment-acc1", ct);
        await _repository.AssignEntitlementToRoleAsync("role-account-owner", "ent-owner-statement-acc1", ct);

        await _repository.AssignEntitlementToRoleAsync("role-readonly-customer", "ent-ro-view-acc2", ct);

        await _repository.AssignEntitlementToRoleAsync("role-wealth-customer", "ent-wealth-view-acc3", ct);
        await _repository.AssignEntitlementToRoleAsync("role-wealth-customer", "ent-wealth-payment-acc3", ct);
        await _repository.AssignEntitlementToRoleAsync("role-wealth-customer", "ent-wealth-investment", ct);

        await _repository.AssignEntitlementToRoleAsync("role-joint-holder", "ent-joint-view-acc1", ct);

        await _repository.AssignEntitlementToRoleAsync("role-wealth-advisor", "ent-advisor-view-acc3", ct);
        await _repository.AssignEntitlementToRoleAsync("role-wealth-advisor", "ent-advisor-investment", ct);

        _logger.LogInformation(
            "Seed complete — {Parties} parties, {Roles} roles, {Entitlements} entitlements",
            parties.Length, roles.Length, entitlements.Length);
    }
}


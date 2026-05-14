namespace Domain;

// ─────────────────────────────────────────────────────────────────────────────
// BIAN-aligned domain models
// Reference: BIAN Service Domains — "Party Role" and "Access Management"
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// A Party is any individual or organisation that participates in the
/// financial ecosystem. BIAN treats Party as a first-class domain concept
/// owned by the Party service domain — entitlements reference it by ID only.
/// </summary>
public record Party(
    string PartyId,
    string PartyName,
    string PartyType);   // e.g. Customer, Employee, ThirdParty

/// <summary>
/// A Party Role assigns a named role to a party, optionally scoped to a
/// specific account (BIAN: Party Role → Party Role Type).
/// </summary>
public record PartyRole(
    string  RoleId,
    string  RoleName,           // e.g. AccountOwner, ReadOnlyCustomer
    string  RoleType,           // BIAN role type classifier
    string? AccountReference);  // optional scope — limits role to one account

/// <summary>
/// An Entitlement is a single granted or denied capability.
/// The lowest-level access unit in the BIAN Access Management service domain.
/// </summary>
public record Entitlement(
    string  EntitlementId,
    string  PermissionName,     // e.g. VIEW_ACCOUNT, INITIATE_PAYMENT
    string  ResourceType,       // e.g. CurrentAccount, Payment
    string? ResourceId,         // null = wildcard (any resource); set = specific resource
    bool    IsGranted);         // false = explicit deny

/// <summary>
/// The access decision. An enum rather than bool so future values
/// (e.g. Delegated, Pending, Expired) can be added without breaking callers.
/// </summary>
public enum Decision { Allow, Deny }

/// <summary>
/// Input to an entitlement check.
/// The subjectId is a Party Reference — a pointer owned by the Party service domain.
/// </summary>
public record EntitlementCheckRequest(
    string SubjectId,       // partyId, e.g. "cust-1"
    string Permission,      // e.g. "VIEW_ACCOUNT"
    string ResourceId);     // e.g. "acc-1"

/// <summary>
/// Result of an entitlement evaluation.
/// </summary>
public record EntitlementCheckResult(
    Decision Decision,
    string   Reason,
    string?  GrantedVia,        // role name that granted access, null on deny
    string?  GrantedPermission);

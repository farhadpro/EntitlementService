# Entitlement Service

A graph-backed centralised entitlement check service for financial organisations,
modelled on [BIAN](https://bian.org) (Banking Industry Architecture Network) standards.

---

## Overview

The service answers one question for any application in the organisation:

> **Does subject X have permission Y on resource Z?**

Access is modelled as a property graph in Neo4j. A Cypher path traversal is the
entire check.

---
## Running the Service

### Option A — Docker Compose (recommended)

```bash
docker compose up --build
```

- Swagger UI:    http://localhost:8080
- Neo4j Browser: http://localhost:7474 (Username: neo4j / Password: password)

### Option B — Local

```bash
# 1. Start Neo4j
docker run -d --name neo4j -p 7474:7474 -p 7687:7687 \
  -e NEO4J_AUTH=neo4j/password neo4j:5

# 2. Run the API
dotnet run --project src/Api
```

- Swagger UI:    Follow the link mentioned in Console app output
- Neo4j Browser: http://localhost:7474 (Username: neo4j / Password: password)

---
## Why Neo4j?

Entitlement and access-control systems are inherently relationship-driven.
Neo4j allows the access check to be modelled as a natural graph traversal:

Party → Role → Permission → Resource

This removes the need for complex join tables and keeps the evaluation logic
simple, explainable, and extensible.

---

## Architecture

```
src/
├── Domain/         Pure records — Party, PartyRole, Entitlement, Decision
│                   EntitlementCheckRequest, EntitlementCheckResult
├── Application/    Interfaces — IEntitlementService, ISeedService, IGraphRepository
├── Infrastructure/ Neo4j implementations — Neo4jEntitlementService,
│                   Neo4jGraphRepository, SeedService, DependencyInjection
└── Api/            Controllers, Swagger, Program.cs

tests/
└── EntitlementService.Tests/   xUnit + Moq + FluentAssertions (no Neo4j required)
```

Dependency flow — inner layers never reference outer:

```
Api → Application ← Infrastructure
        ↓
      Domain
```

The `Api` project has no reference to `Neo4j.Driver`. It only knows about
`Application` interfaces. If Neo4j were replaced tomorrow, only `Infrastructure` changes.

---

## API
![alt text](image.png)

### `POST /api/entitlements/check`

```bash
curl -X POST http://localhost:8080/api/entitlements/check \
  -H "Content-Type: application/json" \
  -d '{"subjectId":"cust-1","permission":"VIEW_ACCOUNT","resourceId":"acc-1"}'
```

**Response — allow:**

```json
{
  "decision": "Allow",
  "reason": "Granted via role AccountOwner",
  "grantedVia": "AccountOwner",
  "grantedPermission": "VIEW_ACCOUNT"
}
```

**Response — deny:**

```json
{
  "decision": "Deny",
  "reason": "No matching entitlement found",
  "grantedVia": null,
  "grantedPermission": null
}
```

HTTP is always `200`. The `decision` field carries the result.
A `400` is returned only for malformed requests.


---

## Graph Model

```
(:Party)-[:HAS_ROLE]->(:PartyRole)
           -[:HAS_PERMISSION]->(:Permission)
               -[:ON_RESOURCE]->(:Resource)
```

BIAN alignment:

| BIAN concept      | Implementation                                   |
|-------------------|--------------------------------------------------|
| Party             | `:Party {id, name, partyType}`                   |
| Party Role        | `:PartyRole {id, name, roleType}`                |
| Party Role Type   | `roleType` property — CustomerRole, EmployeeRole |
| Access Management | Cypher 4-hop path traversal                      |
| Entitlement       | `:Permission {name}` → `:Resource {id}`          |

A party can hold multiple roles. Each role carries its own set of permissions
scoped to specific resources. The graph traversal naturally handles all combinations —
no special logic required.

---

## Seed Demo Data

```bash
curl -X POST http://localhost:8080/api/seed
```

Loads the following graph:

```
cust-1  Farhad Abaei   → AccountOwner     → VIEW_ACCOUNT     → acc-1
                                            → INITIATE_PAYMENT → acc-1
                                            → VIEW_STATEMENT   → acc-1

cust-2  Sara Ahmadi     → ReadOnlyCustomer → VIEW_ACCOUNT     → acc-2

emp-1   Layla Hosseini  → WealthAdvisor    → VIEW_ACCOUNT     → acc-3
                                            → VIEW_INVESTMENT  → inv-1
```

The seed response includes the full scenario table so you can copy-paste
requests directly into Swagger.

---

## Core Cypher Query

The entire entitlement check is one graph traversal:

```cypher
MATCH (p:Party {id: $subjectId})
      -[:HAS_ROLE]->(r:PartyRole)
      -[:HAS_PERMISSION]->(pm:Permission {name: $permission})
      -[:ON_RESOURCE]->(res:Resource {id: $resourceId})
RETURN r.name  AS roleName,
       pm.name AS permission
LIMIT 1
```

If a path exists → **Allow**. No path → **Deny**.

---

## Security Considerations

The current implementation is scoped to the core entitlement logic. Production
hardening would include:

- **Identity verification** — `subjectId` should be extracted from a validated JWT claim, not trusted from the request body. The caller's identity must be proven before the graph is queried
- **mTLS or JWT on the endpoint** — the check endpoint should only be callable by internal services, not end users directly
- **Deny response hardening** — the current reason `"No matching entitlement found"`
  reveals aspects of the entitlement graph structure. Production responses should return `"Access denied"` only; full detail belongs in the internal audit log
- **Seed endpoint removal** — `POST /api/seed` wipes all entitlement data and must not exist in production
- **Rate limiting** — the check endpoint could be abused to enumerate permissions by brute-forcing permission names
- **Audit log** — every decision should be written to an immutable store with
  timestamp, caller identity, and full decision context for regulatory compliance
- **Cypher injection** — already handled; all inputs are parameterised

---

## Tradeoffs & Future Enhancements

This implementation prioritises **simplicity and readability** — the core policy evaluation logic remains intentionally small and auditable, with no external policy engine.

Future enhancements:

- **Entitlement expiry** — add `validFrom` / `validTo` timestamps to the Permission node and filter them in the WHERE clause
- **Role inheritance** — add `(:PartyRole)-[:INHERITS]->(:PartyRole)` and use
  `[:INHERITS*0..]` in the Cypher path to traverse the hierarchy. Shared permissions defined once on a parent role instead of duplicated across children
- **Multiple roles per party** — already supported by the graph model; a party
  can be assigned any number of roles and the traversal handles all of them naturally
- **Caching** — short-TTL Redis layer keyed on `(subjectId, permission, resourceId)`; a short cache duration (for example 30 seconds) may be acceptable depending on the organisation's revocation and risk requirements
- **Audit log** — append every Allow and Deny decision to an immutable store
  (Kafka / Postgres) for regulatory compliance and forensic investigation

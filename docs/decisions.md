# Architecture Decision Log

A lightweight record of architectural decisions. Newest first.
Each entry: **what** we decided, **why**, and the **alternative** we rejected.

---

## 2026-12-04 — Domain foundation: entities, keys, and encapsulation

**Decision.** Added the Domain layer: `Entity` base (with `Id`), the
`ITenantEntity` and `IAuditableEntity` marker interfaces, a `DomainException`,
the enums (`TenantRole`, `PlanType`, `ProjectStatus`, `TaskItemStatus`), and the
first entities (`Tenant`, `Membership`, `Project`, `TaskItem`). Four choices
worth recording:

1. **`Guid` primary keys.** Non-sequential, non-guessable ids support the
   "return 404, not 403" isolation rule (ids can't be enumerated). *Alternative:*
   `int` identity keys — simpler and better for SQL Server's clustered index, but
   enumerable. *Follow-up:* to avoid index fragmentation, configure sequential
   GUIDs (`NEWSEQUENTIALID()` / a sequential-GUID value generator) at the EF
   mapping step.

2. **Light-rich entities.** Private setters + constructors/methods that guard
   basic invariants (non-empty name, non-empty ids). Heavier *business policy*
   (plan limits, permission checks) lives in Application services, per CLAUDE.md
   ("keep business logic in services so the agent can call them as tools").
   *Alternative:* anemic entities with public setters and all rules in services —
   rejected because basic invariants are cheapest to enforce where the state
   lives.

3. **`TenantId` denormalized onto every tenant-owned entity**, including
   `TaskItem` (a child of `Project`). Lets the global query filter scope each
   entity directly without a join, and is defense-in-depth for tenant isolation.
   *Cost:* the persistence layer must keep a task's `TenantId` consistent with
   its project's — enforced by the SaveChanges interceptor and covered by tests.

4. **`Membership.UserId` is a plain `Guid`, not a navigation** to the ASP.NET
   Identity user. The Identity user type will live in Infrastructure; keeping
   only the id in Domain preserves "Domain depends on nothing." The EF mapping
   wires the relationship.

Tests: 23 unit tests cover the domain guards and state transitions (plain xUnit
`Assert` — FluentAssertions deferred until approved).

---

## 2026-12-04 — Solution file format: .slnx

**Decision.** The solution is a `TaskFlow.slnx` (the new XML-based solution format),
which is what `dotnet new sln` produces by default on the .NET 10 SDK.

**Why.** It is the SDK default, is human-readable/diff-friendly, and builds fine
with the installed toolchain (`dotnet build TaskFlow.slnx`).

**Caveat / alternative.** The classic `.sln` format is understood by *all* tooling,
including the .NET 8 SDK and older Visual Studio; `.slnx` needs the .NET 9+ SDK or
VS 17.13+. **Action for CI/deploy:** pin a .NET 9+ SDK (e.g. in `global.json`), or
convert to classic `.sln` with `dotnet sln TaskFlow.slnx migrate`. Flagged for the
owner to decide.

---

## 2026-12-04 — Solution scaffold and project layout

**Decision.** Created a .NET solution with six projects under `/src`, matching the
layout in `CLAUDE.md`:

- `TaskFlow.Domain` — entities, enums, domain rules. References nothing.
- `TaskFlow.Application` — services, DTOs, validators, interfaces. → Domain.
- `TaskFlow.Infrastructure` — EF Core, Stripe, email, storage. → Application, Domain.
- `TaskFlow.Api` — controllers, middleware, DI. → Application, Infrastructure.
- `TaskFlow.Tests.Unit` — → Domain, Application.
- `TaskFlow.Tests.Integration` — → Api, Application, Infrastructure.

**Why.** Enforces the dependency direction `Api → Application → Domain` and
`Infrastructure → Application/Domain`, with Domain at the center depending on
nothing. Keeping business logic in Application (not controllers) is what lets the
Phase-2 AI agent reuse it as tools later.

**Alternative considered.** A single-project ("modular monolith in one assembly")
layout. Rejected because separate assemblies make the dependency rules
*compiler-enforced* — e.g. Domain physically cannot reference EF Core — which is
more teachable and harder to violate by accident.

---

## 2026-12-04 — Api references Infrastructure (composition root)

**Decision.** `TaskFlow.Api` references `TaskFlow.Infrastructure` directly, in
addition to `TaskFlow.Application`.

**Why.** The API project is the *composition root*: it is the one place allowed to
know about concrete implementations so it can wire them into the DI container
(e.g. `services.AddInfrastructure(...)`). Controllers and services still depend
only on Application interfaces, so the direction of *logical* dependencies is
preserved.

**Alternative considered.** Keep Api → Application only and load Infrastructure by
reflection/plugin. Rejected as over-engineered for a learning project; the
composition-root pattern is the conventional, readable choice.

---

## 2026-12-04 — Target framework: net8.0 (built with the .NET 10 SDK)

**Decision.** All projects target `net8.0`, as specified in `CLAUDE.md`, even
though only the .NET 10 SDK is installed on this machine.

**Why.** The .NET 8 runtime and targeting packs (8.0.31) are installed alongside
the SDK, so the .NET 10 SDK can build and run `net8.0` projects. Honoring the
documented stack keeps the project aligned with its stated target and with any
.NET 8 deployment environment.

**Alternative considered.** Target `net10.0` to match the SDK. Rejected because it
would silently diverge from the documented stack; revisit only as a deliberate,
recorded upgrade.

---

## 2026-12-04 — Build conventions in Directory.Build.props

**Decision.** A root `Directory.Build.props` sets, for every project:
`Nullable=enable`, `ImplicitUsings=enable`, `LangVersion=latest`,
`TreatWarningsAsErrors=true`, `Deterministic=true`.

**Why.** Centralizes conventions so they can't drift per project.
`TreatWarningsAsErrors` makes the "builds with no warnings" definition-of-done
rule a hard gate rather than a hope.

**Alternative considered.** Set these per-csproj. Rejected as duplicative and
easy to forget on a new project.

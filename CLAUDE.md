# CLAUDE.md

Guidance for Claude Code when working in this repository.

## Project overview

**TaskFlow-Saas-App** (working name): a multi-tenant SaaS for task and project management.
Each tenant (organization) has its own users, projects, and tasks. Tenants subscribe to a plan (Free / Pro) billed through Stripe.

This is a portfolio and learning project. The owner is a backend engineer (C#, .NET, SQL Server, React) who wants to **understand every part of the code**. Optimize for clarity and teachability, not cleverness.

A later phase will add an AI agent (meeting notes to tasks, weekly summaries). Keep business logic in services so the agent can call it later as tools.

## Tech stack

- **Backend:** .NET 8, ASP.NET Core Web API, EF Core, FluentValidation
- **Database:** SQL Server (shared database, shared schema, `TenantId` column on every tenant-owned table)
- **Auth:** JWT access tokens + refresh tokens, ASP.NET Core Identity
- **Frontend:** React + TypeScript (Vite), React Query, React Router
- **Billing:** Stripe (test mode only)
- **Infra:** Docker, docker-compose for local dev, GitHub Actions for CI, AWS for deploy
- **Tests:** xUnit, FluentAssertions, Testcontainers (real SQL Server for integration tests)

## Repository layout

```
/src
  /TaskFlow.Api              # controllers, middleware, DI setup
  /TaskFlow.Application      # services, DTOs, validators, interfaces
  /TaskFlow.Domain           # entities, enums, domain rules (no dependencies)
  /TaskFlow.Infrastructure   # EF Core, Stripe, email, storage
  /TaskFlow.Tests.Unit
  /TaskFlow.Tests.Integration
/web                         # React app
/infra                       # docker-compose, Terraform
/docs                        # architecture, decisions.md, diagrams
```

Dependency direction: `Api -> Application -> Domain`, `Infrastructure -> Application/Domain`. Domain depends on nothing.

## Commands

```bash
docker compose up -d                      # SQL Server + dependencies
dotnet build
dotnet test
dotnet ef migrations add <Name> -p src/TaskFlow.Infrastructure -s src/TaskFlow.Api
dotnet ef database update -p src/TaskFlow.Infrastructure -s src/TaskFlow.Api
cd web && npm install && npm run dev
cd web && npm run lint && npm test
```

Run `dotnet build` and `dotnet test` before saying a task is done.

## Multi-tenancy rules (critical)

A tenant data leak is the worst bug this app can have. Follow these rules without exception:

1. Every tenant-owned entity has a non-nullable `TenantId` and implements `ITenantEntity`.
2. `TenantId` comes **only** from the authenticated user's token claim via `ITenantContext`. Never accept `TenantId` from a request body, query string, or route.
3. EF Core **global query filters** enforce `TenantId == currentTenant` on all tenant-owned entities. Do not call `IgnoreQueryFilters()` without a comment explaining why and a test covering it.
4. `SaveChanges` must set `TenantId` automatically on new entities and reject changes to `TenantId` on existing ones.
5. Every new tenant-owned endpoint needs an integration test proving tenant A cannot read, update, or delete tenant B's data (expect 404, not 403, to avoid leaking existence).
6. Raw SQL must include a `TenantId` filter and be parameterized.

## Roles and permissions

- Tenant roles: `Owner`, `Admin`, `Member`, `Viewer`.
- Use policy-based authorization (`[Authorize(Policy = "...")]`), not role-string checks scattered in code.
- Plan limits (e.g. Free = 3 projects, 5 users) are enforced in the Application layer, not in the UI only.

## Billing rules

- Stripe **test mode only**. Never commit keys; use user-secrets or environment variables.
- Webhooks must verify the Stripe signature and be **idempotent** (store processed event IDs).
- The database is the source of truth for the tenant's plan, updated only from verified webhook events.

## Coding conventions

- Async all the way; pass `CancellationToken` through.
- Controllers stay thin: validate, call a service, map the result. No business logic in controllers.
- Services return result objects or throw domain exceptions handled by one global exception middleware. Return RFC 7807 `ProblemDetails` for errors.
- Use DTOs at the API boundary. Never expose EF entities.
- No magic strings: use constants or enums for roles, policies, and claim types.
- Use `ILogger` with structured logging. Never log tokens, passwords, or Stripe secrets.
- Keep methods small and names descriptive. Add a short comment only where the *why* is not obvious.
- Frontend: TypeScript strict mode, no `any`, server state through React Query, forms validated with a schema (zod).

## Testing expectations

- Unit tests for domain rules and services (plan limits, permission checks).
- Integration tests with Testcontainers for endpoints, especially **tenant isolation** and **auth**.
- Name tests as `Method_Scenario_ExpectedResult`.
- A feature is not done without tests.

## Security checklist

- Validate all input; use parameterized queries.
- Hash passwords with Identity defaults; lock out after repeated failures.
- Short-lived access tokens, rotating refresh tokens.
- CORS restricted to known origins.
- Rate-limit auth and public endpoints.
- No secrets in the repo or in logs.

## How to work with me (workflow rules)

The owner is learning, so:

1. **Plan before coding.** For any non-trivial task, propose a short plan (files to change, approach, trade-offs) and wait for approval.
2. **Work in small steps.** One feature or one layer at a time, then stop for review. Do not generate the whole project in one go.
3. **Explain decisions.** After each step, summarize what you did, why, and one alternative you considered.
4. **Point out risks.** If something affects tenant isolation, security, or billing, say so explicitly.
5. **Ask when unsure.** Do not guess requirements or silently choose a different library.
6. **Leave core logic to the owner when asked.** If the owner says "I will write this part", provide only the interface and tests.
7. **Do not add dependencies** without explaining why and getting approval.
8. **Commit-sized changes.** Keep each change small enough to review as one commit, with a clear message.
9. **Update `/docs/decisions.md`** with a short entry whenever an architectural decision is made.

## Definition of done

- Builds with no warnings, tests pass.
- New endpoints have validation, authorization, and tenant-isolation tests.
- Migrations included and reviewed.
- Relevant doc or `decisions.md` entry updated.
- No TODOs left without a tracked reason.

## Phase 2 (AI agent), for later

- The agent will call existing Application services as tools, using the same tenant and permission checks as a normal user.
- Treat all user-supplied text sent to an LLM as untrusted input (prompt-injection safe).
- Put the LLM behind an `ILlmClient` interface so providers can be swapped and mocked in tests.
- Log every agent action to an audit table.

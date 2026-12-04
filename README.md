# TaskFlow

A multi-tenant SaaS for task and project management — a portfolio & learning project.
Each tenant (organization) has its own users, projects, and tasks, and subscribes to a
plan (Free / Pro) billed through Stripe.

> See [`CLAUDE.md`](CLAUDE.md) for the full project rules and conventions, and
> [`docs/decisions.md`](docs/decisions.md) for the architecture decision log.

## Tech stack

- **Backend:** .NET 8, ASP.NET Core Web API, EF Core, FluentValidation
- **Database:** SQL Server (shared DB, shared schema, `TenantId` per tenant-owned table)
- **Auth:** JWT access + refresh tokens, ASP.NET Core Identity
- **Frontend:** React + TypeScript (Vite), React Query *(not scaffolded yet)*
- **Billing:** Stripe (test mode only)
- **Tests:** xUnit, FluentAssertions, Testcontainers

## Solution layout

```
/src
  TaskFlow.Domain            # entities, enums, domain rules — depends on nothing
  TaskFlow.Application       # services, DTOs, validators, interfaces
  TaskFlow.Infrastructure    # EF Core, Stripe, email, storage
  TaskFlow.Api               # controllers, middleware, DI (composition root)
  TaskFlow.Tests.Unit        # domain + service unit tests
  TaskFlow.Tests.Integration # endpoint / tenant-isolation tests
/docs                        # decisions.md and architecture notes
```

Dependency direction: `Api → Application → Domain`, `Infrastructure → Application/Domain`.

## Getting started

```bash
dotnet build
dotnet test
dotnet run --project src/TaskFlow.Api
```

Database, Docker, and the React frontend are added in later steps.

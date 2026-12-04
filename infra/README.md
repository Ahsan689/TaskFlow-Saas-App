# Local infrastructure

Local development dependencies, run with Docker.

## SQL Server

```bash
cd infra
cp .env.example .env          # then edit .env: set a strong MSSQL_SA_PASSWORD
docker compose up -d          # starts SQL Server 2022 on localhost:1433
docker compose ps             # check the container is healthy
```

Stop it with `docker compose down` (data is kept in the `taskflow-sqldata`
volume). To wipe the database too: `docker compose down -v`.

> The SA password is **not** committed. It lives in `infra/.env` (gitignored).
> `.env.example` is only a template.

## Point the API at the database

The API reads the connection string from configuration key
`ConnectionStrings:Default`. Supply the real one locally with user-secrets
(so no password is written to a tracked file):

```bash
cd ../src/TaskFlow.Api
dotnet user-secrets init        # first time only
dotnet user-secrets set "ConnectionStrings:Default" \
  "Server=localhost,1433;Database=TaskFlow;User Id=sa;Password=<same as .env>;Encrypt=False;TrustServerCertificate=True"
```

## Apply migrations

EF Core migrations live in `src/TaskFlow.Infrastructure/Migrations`. Apply them
with the pinned local EF tool (restored via `dotnet tool restore`):

```bash
# from the repo root
export ConnectionStrings__Default="Server=localhost,1433;Database=TaskFlow;User Id=sa;Password=<same as .env>;Encrypt=False;TrustServerCertificate=True"
dotnet ef database update -p src/TaskFlow.Infrastructure -s src/TaskFlow.Api
```

To add a new migration later:

```bash
dotnet ef migrations add <Name> -p src/TaskFlow.Infrastructure -s src/TaskFlow.Api
```

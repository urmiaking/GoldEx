# GoldEx Development Tools

## Run locally

Use the .NET 10 SDK and a reachable development SQL Server. Configure `ConnectionStrings:GoldEx` for the host in local configuration or through the `ConnectionStrings__GoldEx` environment variable. Both hosts apply migrations on startup. Use a development database.

From the repository root, the enterprise HTTPS profile listens at `https://localhost:7013` and `http://localhost:5111`.

```powershell
dotnet run --project src/App/Server/GoldEx.Server/GoldEx.Server.csproj --launch-profile https
```

When a current build is already available, add `--no-build --no-restore`. Mini runs from `src/Calculator/Server/GoldEx.Calculator.Server/GoldEx.Calculator.Server.csproj` and needs its own effective database configuration.

## Build and test

```bash
dotnet build GoldEx.sln
dotnet test src/Tests/GoldEx.Tests.Server/GoldEx.Tests.Server.csproj
dotnet test src/Tests/GoldEx.Mcp.Tests/GoldEx.Mcp.Tests.csproj
```

`GoldEx.sln` uses repository-relative paths. The checked-in `GoldEx.slnx` currently uses paths under `D:/source/GoldEx`.

Follow the [AI build policy](../../AGENTS.md#ai-build-execution-policy). See [browser behavior tests](../../scripts/tests/README.md) and [deployment tests](DEPLOYMENT.md#verification) for targeted checks.

## EF Migration

Run from the repository root. Pass a descriptive migration name and use the enterprise host as the startup project.

```powershell
dotnet tool restore
dotnet ef migrations add AddExampleField --context GoldExDbContext --project src/App/Server/GoldEx.Server.Infrastructure --startup-project src/App/Server/GoldEx.Server
```

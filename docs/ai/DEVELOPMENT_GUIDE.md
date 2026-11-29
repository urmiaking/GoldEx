# GoldEx Development Guide

## Technology Stack

- .NET 10
- ASP.NET Core
- Blazor Web App with route-specific rendering
- MudBlazor
- Entity Framework Core
- SQL Server
- Serilog
- Docker

---

## Frontend Standards

- Use MudBlazor for application pages and follow the native shell and dialog exceptions in [AGENTS.md](../../AGENTS.md).
- Prefer reusable components
- Avoid duplicated layouts
- Keep UI responsive
- Use strongly typed models

---

## Backend Standards

- Keep controllers thin
- Use validators for input validation
- Use async database operations
- Respect separation of concerns

---

## Performance Priorities

Optimize:
- Large inventory queries
- Reporting operations
- Pricing updates
- Dashboard rendering
- Barcode scanning workflows

---

## Security Requirements

Use:
- ASP.NET Core Identity
- 2FA
- Passkeys

---

## AI Workflow & Build Policy

Follow the [build execution policy in AGENTS.md](../../AGENTS.md#ai-build-execution-policy). Use targeted local checks for documentation and minor presentation changes. See [Development tools](TOOLS.md) for build and test commands.

---

## Enterprise release notes

Follow the [release notes policy in AGENTS.md](../../AGENTS.md#enterprise-release-notes). Write one plain-Persian line per completed feature or meaningful bug fix in the enterprise app. Group related work and keep Docker deployments independent. A fix that makes the mobile print button usable qualifies. A spacing adjustment on the same screen does not.

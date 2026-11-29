# GitHub Copilot / AI Coding Assistant Instructions

Read the repository's [AGENTS.md](../AGENTS.md), including its enterprise release notes policy. Add a release entry only for a completed enterprise feature or a verified fix that matters to users. Group related changes and describe the outcome in plain Persian. Routine edits, builds and deployments do not require an entry.

## Project Context

GoldEx is an enterprise-grade jewelry store ERP and gold accounting platform.

Focus areas:
- Financial correctness
- Clean Architecture
- DDD
- High precision calculations
- Maintainability
- Performance

---

## Preferred Patterns

### Use
- Dependency Injection
- Repository pattern
- Specification pattern
- Value Objects
- Strong typing
- Async APIs
- Immutable DTOs where appropriate

### Avoid
- Anemic domain models
- Static mutable state
- Business logic in controllers
- Direct DbContext usage from UI
- Circular dependencies
- Magic strings

---

## UI Guidelines

- Use MudBlazor for application pages and follow the native shell and dialog exceptions in AGENTS.md
- Keep components modular
- Avoid deeply nested components
- Prefer typed parameters
- Keep rendering performant

---

## Financial Logic Constraints

Never simplify:
- Gold weight calculations
- Invoice totals
- Currency exchange logic
- Accounting entries

Precision and auditability are mandatory.

---

## Naming Conventions

Prefer:
- InvoiceAggregate
- CustomerLedger
- GoldTransaction
- PricingProvider
- ProductBarcode

Use meaningful domain terminology.

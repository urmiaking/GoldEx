# GoldEx Architecture Guide

## Architectural Style

GoldEx follows:
- Clean Architecture
- Domain-Driven Design (DDD)
- Modular layered organization

---

## Layer Responsibilities

### Domain Layer
Contains:
- Aggregates
- Entities
- Value Objects
- Domain Events

Must remain framework-independent.

### Application Layer
Contains:
- Use cases
- Validation
- Orchestration
- Background jobs
- Transaction coordination

### Infrastructure Layer
Contains:
- EF Core
- SQL Server persistence
- External APIs
- Price providers
- SMS integrations

### Presentation Layer
Contains:
- Controllers
- API endpoints
- Authentication setup
- Swagger
- Middleware
- Dependency injection

---

## Client Architecture

Enterprise GoldEx is an ASP.NET Core Blazor Web App. Ordinary workspace and demo pages use interactive WebAssembly with prerendering disabled. Non-demo `/ssr` routes use interactive server rendering. Vitrine and account routes use static server rendering at the app root, with interactive account components where explicitly declared. See [Service architecture](SERVICE_ARCHITECTURE.md) for service resolution by render mode.

Application pages are in `GoldEx.Client`. Shared MudBlazor components and the native navigation shell are in `GoldEx.Client.Components`. The shell serves both applications. The public vitrine has its own theme and layout.

---

## Calculator App Philosophy

GoldEx Mini is hosted separately by `GoldEx.Calculator.Server`. Its PWA can run cached calculator tools offline. Store profile, invoice basket and invoice history live in browser local storage. First load, sign-in and fresh market rates use the network. Invoice access follows the signed-in workspace rules. Clearing site data removes the local invoice archive.

The Mini server itself requires `ConnectionStrings:GoldEx` for the shared database and data-protection keys. It checks and applies migrations at startup. Both apps share the calculator components and some server dependencies. See [Deployment](DEPLOYMENT.md#github-deploy-only-affected-applications) for rebuild scope.

---

## Persistence Principles

SQL Server + EF Core.

Requirements:
- Transaction safety
- Optimistic consistency
- Financial correctness
- High precision decimal handling

---

## Logging & Monitoring

Uses:
- Serilog
- SQL sink
- Health Checks
- Serilog.UI

Monitor:
- Pricing providers
- Database health
- External APIs
- Background jobs

---

## Multi-Tenancy Architecture (Shared Database)

GoldEx has transitioned to a shared database multi-tenancy model:
- **Tenant Scope:** Tenants are represented by the `Store` aggregate root.
- **Tenancy Scoping:** Partitioned entities implement `IStoreFiltered` and have a `StoreId` property.
- **Resolution:** A scoped `IStoreContext` holds the active tenant's `StoreId` and `StoreSlug`. The enterprise host resolves the store for signed-in users, public showcase requests and pinned [demo sessions](DEMO.md).
- **Global Filters:** EF Core applies dynamic global query filters to enforce isolation: `e.StoreId == CurrentStoreId`. To prevent LINQ translation exceptions against relational databases, the filter must reference a property on the `DbContext` class itself (e.g. `CurrentStoreId`) rather than inline constructor instantiations (like `new StoreId(...)`). EF Core evaluates this property at query execution time and applies the registered `StoreIdConverter` to the parameter.
- **Automatic Assignment:** `GoldExDbContext.SaveChangesAsync` automatically assigns `StoreId` for new entities if not explicitly provided.
- **Unique indexes:** Include `StoreId` when a key is unique within a store, such as invoice numbers by invoice type. Keep explicit global keys, such as browser push subscription endpoint hashes, global.
- **Global prices:** `PriceUnit`, `Price` and default `PriceHistory` are shared across stores. `StorePriceProviderOverride` optionally selects an alternate provider per StoreId/PriceId; `ProviderPriceQuote` stores one latest quote per provider and normalized symbol. The effective resolver overlays detached reads only. Missing override quotes do not fall back silently to a different provider. The background worker batches by provider across defaults and active stores. SignalR invalidates effective snapshots instead of broadcasting rates. Public/Mini use global prices; storefronts pass a verified store ID. Historic accounting values are untouched.
- **Store assets:** Store app logos are stored as `logo_{storeSlug}.png`.

## Enterprise invoice printing

The invoice list, editor and other print actions open the standalone HTML preview at `/invoices/print/{id}`. The authorized preview loads the active store's invoice and uses stored item values and aggregate totals. Select a layout and color in the preview, then print or save as PDF from the browser's print dialog. The sheet uses A5 landscape.

Customer QR links open `/invoices/shared/{token}`. The protected token identifies the store and invoice. A QR link is a read-only bearer credential: anyone possessing the link can see the same invoice content as the authenticated print, including customer contact/code, payment references and historical ledger balances. Both previews separate the invoice-only remaining amount (including any informational exchange-rate equivalent) from historical previous and final customer ledger balances, grouped by native price unit. The final ledger scope includes transactions posted before the invoice plus all entries linked to this invoice (including later settlements and transfers); unrelated later entries are excluded. Previous balances exclude linked entries even if backdated. Legacy shared QR links redirect to the protected preview, while legacy invoice-number previews still require authentication and a store-scoped lookup. Demo users can print the pinned demo store's invoices without a public share QR. Former `.repx` templates remain archived.


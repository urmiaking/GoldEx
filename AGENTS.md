# GoldEx AI Agent Instructions

Enterprise bulk SMS: see [module guard, delivery semantics and local QA](docs/ai/BULK_SMS.md). Never use the live gateway for verification.

Read these documents before generating code:

- ./docs/ai/ARCHITECTURE.md
- ./docs/ai/SERVICE_ARCHITECTURE.md
- ./docs/ai/DOMAIN_KNOWLEDGE.md
- ./docs/ai/DEVELOPMENT_GUIDE.md
- ./docs/ai/TOOLS.md

Every time that you learn something new about the project update the AGENTS.md file with the new information.
This file should be the single source of truth for all AI agents working on the project. Always refer to this file before generating code or making architectural decisions.

### Enterprise release notes

- Update `src/App/Server/GoldEx.Server/releases.json` only when a complete enterprise feature is ready for users or a fix resolves a concrete problem they can experience. A shared-code change qualifies when it delivers that result in enterprise GoldEx. Mini-only and SDK-only changes are outside this history.
- Write one bullet per complete feature or bug fix as a string in the `changes` array. Combine its implementation steps and follow-up polish into that bullet. A single version can cover several qualifying changes shipped together. If the same change already has a bullet in the pending release, update it in place and keep that version number.
- Leave the file unchanged for routine builds, deployments and redeployments, documentation, tests, internal refactoring, and small spacing, color, typography or wording tweaks. A visual bug fix qualifies when it restores a usable workflow, such as making a clipped mobile print button reachable.
- Use plain Persian that a shop owner can understand. Name the workflow and the practical outcome, as in «در موبایل می‌توانید دکمهٔ چاپ فاکتور را ببینید و استفاده کنید». Store the date in `releasedAt` as `yyyy-MM-dd` and use a unique, increasing numeric `major.minor.patch` in `version`.
- The release history was cleared on 2026-11-29 with `[]`. Keep it empty until the first qualifying change and continue after the previous version `1.0.127`, starting at `1.0.128` for a patch. The home page compares the newest version against the browser's `LastSeenReleaseVersion`, so reusing a lower number would suppress the new-version dialog for existing users. Previous entries are available in Git history.

### Manual rates in calculators and invoices

- Track manual edits per editable rate, including explicitly cleared values. Check the override after awaiting a quote, since a refresh or lookup can already be running when the user edits. Resume automatic rates for an explicitly changed denomination or currency pair. Mark in-progress edits before committing rates on blur in invoice fields that need to preserve fractional typing. Mini coin prices track overrides independently for each coin and both reference rates. Quick-invoice rows retain the rate and total captured when added to the basket. Enterprise invoice rows use their saved rates and only look up new defaults when the user changes the relevant rate unit or selection.

### Grouped monetary inputs

- Use the shared live numeric grouping opted in by data-live-grouping for fields that already have a grouped monetary Format. Preserve fractional scale, culture, and validation; opt in money only (e.g. Fixed wage, not percentage wage). Test while the input still has focus, with Persian/Arabic digits, paste, caret edits, and the value that is persisted.

### Browser runtime compatibility
- Keep both apps on .NET 10 LTS while older Chromium/Firefox users need the WebAssembly and offline workflows. .NET 11's default exnref startup requirement is incompatible with Chromium 109 and Firefox 115 ESR. Read [runtime compatibility](docs/ai/DOTNET11_UPGRADE.md) before changing SDK/runtime. Preserve the no-op migration history and test PWA offline in Mini.

### AI Build Execution Policy
- After every implementation change in GoldEx, including UI/Razor/CSS changes, build and run the affected application locally and verify its readiness before handing it back for user testing. This is the user's explicit standing instruction (2026-11-30). Use the existing primary project directory, restart only the affected local development host, and do not require a separate run request.
- Pure documentation changes do not require an application restart. Do not push, merge or deploy to production without authorization.

- Local enterprise verification uses `GoldEx.Server.csproj` with launch profile `https` (`https://localhost:7013` and `http://localhost:5111`). After a user-authorized build, `dotnet run --no-build --no-restore --project src/App/Server/GoldEx.Server/GoldEx.Server.csproj --launch-profile https` runs the compiled host. Verify the fingerprinted appearance stylesheet linked by the returned page, as well as the unfingerprinted CSS URL, when checking whether theme edits are being served.

### Docker Build Versioning and Publishing

- Docker image versions are independent from the application release notes in `releases.json`. Do not increment or recreate the old tracked `.version` file.
- `scripts/docker-version.py` is the shared allocator used by `deploy.ps1`, GitHub Actions, and GitLab CI. Tags use `1.2.<UTC days since 2026-06-01>.<milliseconds within that UTC day>`, following the time-based approach of ITAM's Agent build script. The `1.2` family sorts above legacy `1.0` local/GitHub and `1.1` GitLab tags.
- Ignored `.docker-build-version` stores the last local allocation under a file lock. The allocator also reads the version label of each selected registry `latest` image and advances past the highest known build, even if the machine clock has moved backwards. Registry inspection errors must stop publication.
- Both Dockerfiles accept `APP_VERSION` and `APP_REVISION`, storing them as OCI image labels; these Docker build numbers must not be passed as assembly/file versions or replace user-facing release notes.
- Use the dedicated `ir.goldex.build.version` label for registry comparisons. Legacy images inherit `org.opencontainers.image.version = 24.04` from Ubuntu, so the generic OCI version alone must never be interpreted as a GoldEx version.
- Publish the numbered images first and check published versions again before promoting `latest`. GitHub concurrency and GitLab `resource_group` serialize their respective production jobs. This is not a distributed lock across local/CI machines; the accepted operating assumption is that those publish paths do not run simultaneously. See `docs/ai/DEPLOYMENT.md` for prerequisites and limits.
- Both CI pipelines validate Nginx with `nginx -t` before a graceful `nginx -s reload`. GitHub runs the checks within the rollout and rollback helper. GitLab runs them after external `/masoud/initialize.sh` returns success. Override the default `nginx` container name with `NGINX_CONTAINER` in the relevant CI variables.

### GitHub Affected-Application Deployment

- GitHub's `.github/workflows/docker-image.yml` uses `scripts/affected-apps.py` and `scripts/deploy-affected.py`. GitLab and local publishing remain independent.
- Production's legacy `/home/user/docker/goldex/refresh-apps.sh` pulls both GoldEx images and runs `docker compose up -d --remove-orphans`, dangling-image pruning, and builder cache pruning with a 10 GB reservation. The current GitHub deployment leaves numbered local images available for rollback without a retention step. When cleaning those images, keep the two newest distinct numbered releases per GoldEx repository, any aliases, and every image referenced by a running or stopped container. Remove older numbered tags by their full repository and tag without forcing removal.
- Resolve both server entrypoints' transitive `ProjectReference` dependencies from Git snapshots. Folder names are insufficient: Calculator references enterprise Client.Components, Client.Services, Client.Abstractions, Shared, Application, Infrastructure, Domain and SDK projects. GoldEx.Client and GoldEx.Server themselves are enterprise-only. Check both old and new graphs, and both sides of renamed/deleted files. Unresolved graphs/history, dynamic references, explicit/implicit MSBuild imports and unknown runtime inputs rebuild conservatively; the XML scan must not pretend to evaluate MSBuild.
- Compare each application against its own last successful deployment commit, stored outside checkout at `$HOME/.local/state/goldex/github-deployments.json` (override `GOLDEX_DEPLOY_STATE_FILE`). Record only selected apps after readiness, Nginx validation/reload and registry promotion succeed. This recovers failed or superseded pending pushes. Keep production workflow concurrency. Multiple runners targeting the same deployment must share this state path. Missing state initializes both apps. Malformed state stops deployment.
- Build and version-check the affected images before rollout. The deploy helper reads the existing production `/home/user/docker/goldex/docker-compose.yaml` (override `GOLDEX_COMPOSE_FILE`), pins the numbered image for each selected service in a temporary Compose override, and checks SQL readiness before reloading Nginx. Rollout or Nginx failure triggers rollback of the selected containers to the previous local image IDs. Promote `latest` after the verified rollout. Preserve production mounts/environment and directory preparation under `/var/volumes/apps/goldex` (override `GOLDEX_APP_BASE`). See [DEPLOYMENT.md](./docs/ai/DEPLOYMENT.md) for commands and the rollback boundary.
- Release events explicitly deploy both. Manual workflows allow `auto`, `goldex`, `calculator` and `both`. Auto skips documentation, tests, unreferenced projects and archived invoice templates and system fonts. NuGet/build configuration and shared deployment tooling affect both. After deployments through GitLab/local/external tools, run manual `both` to reconcile GitHub's state before relying on auto selection.
- Verify with `python scripts/test_affected_apps.py`, `python scripts/test_deploy_affected.py` and `python scripts/test_docker_version.py`. These use temporary Git repositories/mocked Docker calls and do not publish or deploy applications.

## Project Overview
GoldEx is a modern jewelry store management, accounting, and gold trading platform for gold/jewelry stores built with .NET 11, Blazor Web App, MudBlazor, and Domain-Driven Design (DDD).

The solution contains:
- GoldEx: Main enterprise web application
- GoldEx Mini: Offline-first (PWA) calculator and invoice application
- Shared SDK libraries
- Server-side APIs and infrastructure services

---

### Paper molten-gold delivery
- The paper desk supports one physical delivery event and one multi-line invoice per operation; the legacy single-piece DTO remains compatible. Actual piece weight is distinct from contract weight; settlement uses the sum of weight × fineness / 750 at the existing 10-decimal gold precision. Never apply physical grams directly to a different-fineness paper obligation.
- Lock each selected stock product in stable order, verify its current purity and free quantity, reject duplicates and excess delivery, and post inventory, invoice and the gold settlement in the same existing serializable trade transaction. Quick entry is an independent, explicitly confirmed opening-stock adjustment via the existing inventory-entry service with historical cost/rate; newly purchased gold must use the purchase workflow.
- Regression: `dotnet test src/Tests/GoldEx.Tests.Server/GoldEx.Tests.Server.csproj --filter FullyQualifiedName~MoltenGoldDeskSqlTester` covers both rial/toman base units, mixed assay pieces and idempotent invoice posting.

## Core Business Domain

The project operates in the gold and jewelry industry and includes:

- Gold inventory management
- Gold/Jewelry/MoltenGold/UsedGold sales and purchases
- Scrap gold and melting workflows
- Multi-currency accounting
- Double-entry accounting
- Real-time market pricing
- Barcode scanning and product tracking
- Customer ledger and settlement management

AI agents must preserve business correctness around:
- Gold weight precision
- Currency conversion accuracy
- Accounting integrity
- Inventory consistency
- Financial transaction safety

---

## Architecture Rules

Follow Clean Architecture and DDD strictly.

Dependency direction:

Server → Application → Infrastructure → Domain. The Server also references the Blazor Client. The Domain references the shared contracts and SDK abstractions.

Rules:
- Domain layer must not reference EF Core, ASP.NET Core, MudBlazor, or infrastructure libraries.
- Application layer orchestrates use cases and validation.
- Infrastructure implements persistence and external services.
- UI logic belongs in client projects and server projects that has statically written (e.g. login).
- Shared DTOs belong in Shared projects.

---

## Important Projects

### Server
- GoldEx.Server (Server entry point, server-side components, controllers, report files, Dockerfile, DI bootstrap and so on)
- GoldEx.Server.Application (services, background services, mapper configs, validation and so on)
- GoldEx.Server.Domain (DDD style aggregates deriving from EntityBase and value objects inside each aggregate folder)
- GoldEx.Server.Infrastructure (Domain EF Configuration, migrations, external services, repositories in a generic repository style, specifications, DbContext)

### Client
- GoldEx.Client (Client side Pages and Components)
- GoldEx.Client.Components (Reusable components, layouts, themes, client-only services and so on)
- GoldEx.Client.Services (HttpClient implementation of Shared services located in GoldEx.Shared)

### Calculator
- GoldEx.Calculator.Client (Client side pages and components)
- GoldEx.Calculator.Server (Server entry point, controllers and so on)

### Shared
- GoldEx.Shared (Shared services interfaces, routes, DTOs, Enums and so on)

### SDK
- GoldEx.Sdk.Client
- GoldEx.Sdk.Common (Core framework codes used across client and server projects)
- GoldEx.Sdk.Server (Core framework codes used across server only projects)

---

## Coding Guidelines

### Backend
- Prefer async/await everywhere
- Use repository abstractions from Domain
- Use specification pattern for queries
- Keep business logic inside aggregates/domain services
- Avoid fat controllers
- Prefer strongly typed value objects

### Frontend
- When reading or rewriting Persian source files through Python on Windows, always specify `encoding="utf-8-sig"` for reads (accepting existing BOMs) and `encoding="utf-8"` for writes. Never rely on `Path.read_text()`'s platform default: decoding UTF-8 through Windows-1252 corrupts Persian C# strings even when Razor text remains intact. The palette-name Unicode regression check is included in `scripts/tests/appearance.test.mjs`.
- Use MudBlazor components for application pages. The enterprise navigation shell, native calculator tabs and responsive customer editor dialog chrome are explicit user-requested exceptions: the user requested a complete native Blazor AppBar/NavMenu migration matching MeetFlow and Mkx, using `ShellIcon` line SVGs. Keep the calculator tool forms and the rest of the application on MudBlazor.
- Keep components reusable
- Minimize code-behind complexity
- Inherit and use GoldExComponentBase methods in every component that needs api interaction
- Support responsive layouts

### Database
- Use EF Core configurations
- Avoid business logic in DbContext
- Preserve transactional consistency
- Never bypass domain invariants

---

## Financial Safety Requirements

Never:
- Use floating point for monetary precision
- Ignore rounding rules
- Change accounting logic casually
- Break inventory balance consistency
- Modify invoice calculation formulas without validation
- Keep profit-analysis reporting isolated from invoice posting: do not alter AccountingTransactionService.BuildTransactionsForInvoiceAsync or its purchase/COGS lookup solely for report logic.

Prefer:
- decimal types
- explicit precision handling
- audited calculations
- deterministic formulas

---

## Recommended AI Tasks

AI agents are encouraged to:
- Generate CRUD scaffolding
- Create DTO mappings
- Generate validators
- Refactor reusable components
- Improve architecture consistency
- Generate documentation
- Optimize LINQ queries
- Improve MudBlazor UI structure

AI agents should avoid:
- Altering accounting formulas without context
- Breaking layer boundaries
- Introducing hidden coupling
- Mixing infrastructure into domain models

---

## Multi-Tenancy Architecture (Shared Database)

GoldEx has transitioned to a shared database multi-tenancy model based on the `Store` aggregate root and the `IStoreFiltered` interface.

For full architectural details, scoping rules, global filter translation requirements, unique indexes, and asset resolution rules, refer to [ARCHITECTURE.md](./docs/ai/ARCHITECTURE.md#multi-tenancy-architecture-shared-database).

### Store Management Safety, Cloning & File Transitions

When working with stores and multi-tenancy assets:
1. **Default Store Safety**: The default store `Guid.Empty` (with slug `default`) represents historical data and must **never** be deleted.
2. **Configuration Cloning**: Creating a store via `CreateStoreAsync` automatically copies settings (`Setting`, `BarcodePrintSettings`, `PositionItems`), `SmsTemplate`s, system `LedgerAccount`s, and system `FinancialAccount`s from the default store to the new store in a database transaction, and copies the default logo.
3. **Asset Renaming on Slug Update**: Modifying a store's slug in `UpdateStoreAsync` automatically renames the app logo (`logo_{oldSlug}.png` -> `logo_{newSlug}.png`) in `uploads/icons/app/`.
4. **Global Price System**: `PriceUnit`, `Price`, and their default `PriceHistory` remain global. Store-specific provider choices live in `StorePriceProviderOverride` (StoreId + PriceId); the latest validated provider tick lives in shared `ProviderPriceQuote` (ProviderType + NormalizedSymbol). Read effective prices via `EffectivePriceResolver` on detached entities; never overwrite the global catalog or historical invoice rates. Only administrators edit global mappings; owners manage their active authorized store. Demo and Mini inherit global prices.
5. **Asset Deletion on Store Delete**: Deleting a store via `DeleteStoreAsync` automatically deletes its app logo (`logo_{slug}.png`) from `uploads/icons/app/`.
6. **FluentValidation Delegated Validations**: Validations for store creation, updates, and deletion must be handled via FluentValidation validators (`CreateStoreRequestValidator`, `UpdateStoreRequestValidator`, and `DeleteStoreValidator`) in the Application layer, rather than inline inside the service methods.
7. **Path Resolution**: Use `WebHostEnvironmentExtensions` extension methods to resolve path names for logos and other web host assets instead of manual path combinations.

### Market Price History

- Weekly and monthly views use the latest 7 and 30 actual daily trading sessions within the archived two-year window, rather than calendar-day filtering. Never interpolate or fabricate OHLC records. Session dates and actual count are shown; the week/month x-axis uses equal session spacing and its line view shows the actual daily low/high envelope and closing prices. The daily and yearly time windows retain their previous semantics; only dense candle views aggregate OHLC.

- Signed-in users open `MarketPriceHistoryPage` at `/price-board/history/{priceId}` by selecting the price card itself. The page and history endpoint require authentication. Guest price cards render the live quote. The chart uses Tehran market time, Shamsi labels and an in-plot tooltip for mouse hover, touch hold and keyboard arrows. The page uses standard MudBlazor typography, filled candles, compact filter tabs and a borderless arrow button back to the board. It retains the rendered period during refresh and animates the incoming chart, respecting reduced motion.
- `MarketPriceBars` stores TGJU OHLC globally with a composite key of catalog, intraday flag and Tehran timestamp. It stores raw rials for domestic instruments and raw USD for international ounces. The read service converts to the configured toman display when appropriate. The existing owned `Price.PriceHistory` continues to hold the current quote.
- Refresh runs on chart access, with a shared cooldown per catalog and resolution. Backfill reads the last 400 daily rows from TGJU. Intraday uses the timestamped current series embedded in TGJU's chart page and stores five-minute OHLC bars. The comparison series in the TGJU chart aligns the preceding session to the current session's timeline, so use only the current series. Persistence uses a transaction and a context dedicated to global archive rows. TGJU outages fall back to stored data. Catalog mappings identify the exact TGJU indicator, including `gold_futures` for cash melted gold.

---

## Licensing Architecture (Hybrid Model)

GoldEx supports a hybrid licensing system designed for multi-tenant and multi-store environments:

1. **Licensing Modes**: Configured in `appsettings.json` under `"License:Mode"`, supporting `"Hybrid"` (master instance license + local tenant subscriptions) or `"InstanceWide"` (single global license).
2. **Master Instance License**: The default store (`Guid.Empty`) registers remotely via `VHDLicenseManager` using the deployment domain name. This master license is periodically verified remotely.
3. **Tenant Store Subscriptions (Local)**: Individual stores/tenants are registered and tracked locally within the database (via `AppLicense` properties `Plan`, `ExpireDate`, and `RegisteredAt`, which implement `IStoreFiltered` to be tenant-scoped).
4. **Scoped Verification & Caching**:
   - `ProductLicense` is registered as a `Scoped` service to represent the active request's store license.
   - An in-memory thread-safe `ILicenseCache` (Singleton) stores resolved store licenses to prevent database query overhead on every request.
   - `LicenseResolutionMiddleware` runs after `StoreResolutionMiddleware` to determine the target `StoreId` based on the licensing mode, retrieve/cache the license bypassing tenant filters via `IgnoreQueryFilters()`, and populate the scoped `ProductLicense`.
5. **Validation & Expiration**:
    - `LicenseUpdaterBackgroundService` runs in the background to sync the master license remotely and evaluate tenant subscriptions locally against their expiration dates.
    - `CreateStoreRequestValidator` enforces active store counts against the license's `MaxStores` limit in `InstanceWide` mode.

---

## GoldEx Calculator Storage & Printing Architecture

- The shared `SimpleCalculator` may receive a live quote before its `MudForm` is rendered. Defer validation until the first render and calculate again then. Barcode products can lack wage or stone units; only request conversions for present units.

GoldEx Calculator (`GoldEx.Calculator.Client`) is an offline-first client-side tool (PWA/Wasm) designed to manage invoices and store profiles independently of the backend database.

- **Shared native workspace**: GoldEx Mini uses the main application's Drawer and Liquid Dock, ShellBrand and line icons, appearance controls, floating palette, RTL breakpoints, and shared stylesheet in `src/App/Client/GoldEx.Client.Components/wwwroot/css/appearance.css`. Mini supplies its own navigation, AppBar and bottom bar. The native tool links use real Calculator routes and preserve both `/` and `/simple`. Keep the existing guest/signed-in invoice access, rate feed, local history and invoice workflows. Mini links the two workspace styles by the URLs in its PWA asset manifest; the enterprise host uses the fingerprinted RCL URL.
- **Mini route transitions and updates**: Keep the tool links mounted in Mini's `MainLayout` and key only the page content by its destination so the selected page animates while navigation stays in place. Respect reduced motion. The browser's first service-worker claim must never reload Mini, and a complete update should reload a clean dashboard immediately, regardless of focus. Only explicitly marked financial workflows and unsaved drafts should hold it; an inactive overlay, search or ordinary dialog is not a draft. Both app hosts use the shared component assets and the progress protocol of their own published workers; keep installation prompts separate. A running pre-upgrade Mini tab must close before the first migration activates. See docs/ai/PWA_UPDATES.md. Keep overrides for shared calculator results in Mini's `mini-workspace.css`, scoped to its page wrappers. Leave the shared calculators and enterprise appearance stylesheet untouched for Mini-only design changes.
- **Mini login alignment**: `MiniPublicLayout` serves both login and error pages. Scope the centered logo, headings and submit button to the login card's POST form in `mini-workspace.css`; preserve the full-width account fields and the error page layout.
- **Server startup dependency**: `GoldEx.Calculator.Server` still requires `ConnectionStrings:GoldEx` for the shared `GoldExDbContext` and SQL-backed data-protection keys, and its startup checks/applies that context's migrations. The offline-first behavior describes client invoice/profile storage, not a database-free server host. For local runs, supply the existing development database configuration through the calculator process environment when its own configuration does not contain the connection string; never record the value in documentation.

### 1. Local Storage Management
- All profile settings, invoice drafts, and generated invoice histories are persisted in the browser's `localStorage` via the `Blazored.LocalStorage` library.
- **LocalStorage Keys**:
  - `QuickInvoiceCompanyInfo`: Stores the shop's profile (name, phone, address, and the Base64-encoded store logo).
  - `QuickInvoiceBasket`: Stores current active invoice items in the basket before finalization.
  - `QuickInvoiceList`: Stores the history of generated invoices.
- **Store Logo Size Limits**: Because `localStorage` is subject to a 5MB browser quota, the store logo is limited to a maximum size of **512 KB** upon upload to prevent quota exhaustion.

### 2. Invoice Print System
- Print rendering is implemented entirely in client-side JavaScript (`wwwroot/quick-invoice.js`) within the `quickInvoice.printFromPayload` routine.
- **Layout & Style**:
  - When an invoice is printed, a new browser window is spawned, and the invoice HTML is written on the fly.
  - The styling is defined in `wwwroot/assets/css/quick-invoice.css`, configured specifically for **A5 landscape** printing (`@page { size: A5 landscape; margin: 8mm; }`).
  - If the store has uploaded a logo, it is embedded as a Base64 data URL directly in the print template's header (`.qi-header .qi-title`).

---

## Standalone Customer Transfer Voucher Architecture (حواله بین مشتریان)

GoldEx supports standalone customer-to-customer remittances (`CustomerTransferVoucher` aggregate) for both currency and gold weight (18K/Mesghal) transfers:

1. **Aggregate Root**: `CustomerTransferVoucher` (in `GoldEx.Server.Domain/CustomerTransferVoucherAggregate`) implements `IStoreFiltered`.
2. **Double-Entry Accounting**:
   - `AccountingTransactionService.CreateTransactionsForCustomerTransferVoucherAsync` generates balanced journal entries within a single `GroupId` (UUID v7).
   - Credits the source customer's sub-ledger (reduces store receivable from source customer).
   - Debits the destination customer's sub-ledger (reduces store payable to destination customer).
3. **Optional Invoice Settlement Linking**:
   - `CustomerTransferVoucherService` links optional `SourceInvoiceId` and `DestinationInvoiceId`.
   - Automatically creates linked `InvoicePayment` records to settle the open balances (`Remaining`) of selected source/destination invoices.
4. **UI & UX Standard**:
5. **Invoice-Level Customer Transfers (حواله در فاکتور)**:
   - When registering a payment of type `PaymentType.CustomerTransfer` on an invoice (e.g. Purchase Invoice paying via another customer's receivable), both legs of the balanced transaction entry must have `Transaction.InvoiceId = invoice.Id` (the source invoice).
   - Setting `Transaction.InvoiceId` to `payment.TargetInvoiceId` must never be done, as `ReplaceTransactionsForInvoiceAsync` on the target invoice will consider those transactions as removed and falsely generate reversal transactions.

---

## Sales Invoice Gold Weight Equivalent Reporting (معادل وزنی فاکتورهای فروش)

GoldEx calculates 18K gold weight equivalents (گرم طلای ۱۸ عیار / ۷۵۰) for monetary sales invoice reports (`SellInvoiceRpResponse`):

1. **Item Gold Conversion**:
   - For currency invoices (e.g. Toman, USD), each product item's financial components (`ItemProfitAmount`, `ItemWageAmount`, `ItemTaxAmount`, `ItemFinalAmount`) are converted to 18K gold weight using item base gold rate (`GramPrice`):
     - `ProfitWeight = ItemProfitAmount / GramPrice`
     - `WageWeight = ItemWageAmount / GramPrice`
     - `TaxWeight = ItemTaxAmount / GramPrice`
     - `ItemFinalWeight = ItemFinalAmount / GramPrice`
2. **Effective Rate & Invoice Adjustments**:
   - Invoice effective gold rate $\text{EffectiveGoldRate} = \frac{\sum \text{ItemFinalAmount}}{\sum \text{ItemFinalWeight}}$.
   - Discounts and extra costs are converted using $\text{EffectiveGoldRate}$.
   - Remaining balance weight equivalent $\text{RemainingWeight} = \frac{\text{TotalUnpaidAmount}}{\text{EffectiveGoldRate}}$.
3. **Gold-Based Invoices**:
   - For invoices where `PriceUnit.IsGoldBased` is true, amounts are already in grams and used directly.
4. **UI & Print Summary Integration**:
   - `SellInvoiceSummary.razor` and `SellInvoiceReportPrint.razor.cs` display a dedicated card/section titled **«معادل وزنی (گرم ۱۸)»** alongside currency summaries.

---

## Customer Running Balance in Invoice List (مانده کل حساب مشتری در لیست فاکتورها)

GoldEx displays each customer's running balance immediately after an invoice directly within the `InvoicesList` table rows:

1. **Async Performance Pattern**:
   - Similar to `CustomersList.razor`, `InvoicesList.razor` uses the `<CustomerRemaining>` component in each table row to load customer running balances asynchronously without slowing down the initial server-side query for the invoice table.
2. **Point-In-Time Balance Query**:
   - `ITransactionService.GetCustomerRemainingListAsync` accepts an optional `DateTime? untilDate`.
   - In `InvoicesList`, `UntilDate` is computed as `invoiceDate.ToDateTime(TimeOnly.FromTimeSpan(createdAt.TimeOfDay)).AddSeconds(1)`.
   - `TransactionRepository.GetCustomerRemainingListAsync` filters ledger transactions where `PostingDate < UntilDate`, accumulating all preceding transactions and those posted by the invoice itself, while excluding subsequent transactions.
3. **Multi-Unit Price Support**:
   - Displays running balances across all price units (currency, 18K gold, etc.) with automatic sliding carousel animation and manual slide toggle support.

---

## Executive Desktop Navigation & Home Page Architecture (پیش‌خوان و منوی بالای دسکتاپ)

GoldEx uses a high-performance executive layout in desktop mode (`>= 960px`):

1. **Current Desktop Navigation**:
   - The user explicitly replaced the old GoldEx MudAppBar/Mini Drawer/MudNavMenu with the native workspace shell from MeetFlow's **active `Layout/MainLayout.razor`** and Mkx.Templates.Blazor. MeetFlow's separate `Layout/Components/AppBar.razor` and `NavMenu.razor` are legacy files, not the active reference.
   - The shared `Layouts/MainLayout.razor` renders a fixed native header, native `NavLink` menu and native mobile bottom navigation. `Drawer.razor` owns the native `<aside>`. From 960px it acts as a 64px Liquid Dock on the RTL right, with overflow destinations in «بیشتر». Below 960px it acts as a modal drawer.
   - `ShellIcon.razor` uses the same 24px/1.65-stroke SVG family as MeetFlow, with GoldEx-specific calculator, inventory, store and finance glyphs. Preserve shell-wide icon consistency rather than returning to filled Material icons.
   - Store selection, invoice creation and account/sign-out live in navigation. `PalettePicker` provides the six palettes from the left edge. The header retains branding, route breadcrumbs, date/clock, mode switching, contextual help, and role-gated notification, settings and license controls. Appearance controls, license status, health and administrator logs access live in the «ظاهر و وضعیت برنامه» expansion on `/user-accounts`.
2. **Lazy-Loaded View Rendering**:
   - `Pages/Home/Index.razor` conditionally renders the active panel: market/executive dashboard, calculator, `RecentInvoicesOverview`, `RecentInventoryOverview`, or `CustomersInsightOverview` via `@if (_activePanelIndex == N)`.
   - Preserve conditional rendering during visual redesign; performance improvements require measurement rather than assuming a fixed DOM reduction.
3. **Custom Segmented Tab Controller & Smooth CSS Entrance Animations**:
   - Replaces default heavy MudBlazor tabs with `.goldex-segmented-container` pill tabs.
   - CSS entrance animations (`.animate-fade-in-up`) accompany panel changes; actual frame rate depends on the target device.

---

## Mobile Navigation and Notification Layering

- Below 960px, the native `.gex-sidebar` becomes a modal drawer, up to 328px/88vw wide. Its scrim covers the entire viewport (including header and bottom nav), at `--mud-zindex-drawer`; the sidebar is one level above it. Only the menu list scrolls; brand, create button and identity remain visible.
- The shared RCL module `_content/GoldEx.Client.Components/js/navigation.js`, adapted from Mkx, locks scrolling only while the mobile menu is open, closes any open floating palette and makes workspace/bottom nav/floating palette inert, wraps keyboard focus and restores original inert values on close/disposal or desktop breakpoint changes. Escape, scrim clicks and route navigation close the menu. Close/release the menu before opening the store selector dialog.
- Native `.gex-bottom-nav` sits at `--mud-zindex-drawer - 4`, below the header (`-3`), overlays and notifications. Signed-in mobile destinations are Home, Calculator, central Quick Create, Customers and Invoices; inventory remains in the sidebar. Guests see Home, Calculator, Login and About.
- The mobile center plus now opens `QuickCreateMenu.razor`, a native HTML `<dialog>` action sheet (never MudDialog for the launcher), via RCL `js/quick-create.js`. It has New Invoice, New Customer, Manual Inventory Entry, Customer Transfer and Payment Voucher actions. Browser-native modality handles focus containment/background inertness; the module closes palettes, locks scrolling while open, and closes on backdrop, Escape, action selection, route change, desktop resize and disposal. The existing destination forms remain unchanged UI workflows (their pre-existing MudDialog editors are reused where applicable).
- Quick Create is offered only to `Administrators`/`Owners`, matching all five destination pages; other signed-in users get account access in the center. Customer, transfer and payment list pages consume a one-shot `?create=true` command after render, replace the URL with that parameter removed, then wait for the clean-URL render before calling their existing list `OnCreate` methods. MudDialogProvider dismisses existing editors on navigation, so removing the query and opening the editor in the same render races and immediately closes it; preserve this two-stage handoff. Transfer creation waits for its shared initialization task to load price units before opening its editor; do not race an empty units list or change financial posting logic.
- `ShellBrand.razor` displays **GoldEx**, using the original global `.brand-text` and locally bundled **Cinzel Decorative** font/gold treatment in both sidebar and mobile AppBar. At the user's request, its mark is the original transparent GoldEx app icon (`/apple-touch-icon-180x180.png`), shared with the app's touch icon, rather than the generic gem SVG. Keep both icon and wordmark visible below 430px with a smaller icon and gap; do not hide either on small phones.
- `Notifications` is mounted at shell root as a browser-native left-edge drawer. It shows unread items, «خواندن همه», and device push activation when available. Opening an item marks it read and follows its internal destination when present. The shared RCL `js/notifications.js` handles modal focus/scroll cleanup, dismissal and device registration. MainLayout and AppBar expose notifications only to Administrators/Owners, matching the API. See [NOTIFICATIONS.md](./docs/ai/NOTIFICATIONS.md) for the device and delivery lifecycle.
- Notification read/dismiss state is per user in `NotificationUserStates`; legacy `Notification.IsRead` remains a compatibility baseline. Dismissing does not delete the underlying invoice reminder, preventing regeneration. Lists return the most recent 100 visible records and refresh every minute/on opening. SMS actions remain explicit user actions; do not automatically send reminder SMS when dispatching Push.
- Web Push is documented in [NOTIFICATIONS.md](./docs/ai/NOTIFICATIONS.md). The worker iterates active stores using a fresh scope and explicit StoreContext, uses the existing invoice balance formula with payments loaded, and only creates reminders for positive unpaid balances after the due date. Serializable generation prevents concurrent duplicate creation; a unique per-device delivery index and atomic two-minute leases protect dispatch. Pending sends expire after a day, retry temporary failures up to five attempts, recheck store membership/roles and invoice status, and disable 404/410 endpoints. Generic Push text excludes customer names and balances.
- `NotificationPushRepository` explicitly scopes queries to the HTTP request's resolved IStoreContext (falling back to worker DbContext.CurrentStoreId). GoldExComponentBase creates child service scopes during SSR, whose fresh StoreContext can otherwise incorrectly fall back to the default store. Any IgnoreQueryFilters in this repository must retain an explicit current-store or current-user condition. Its browser-endpoint lookup is the deliberate cross-store exception: one endpoint hash is globally unique so signing in or switching stores replaces the old browser binding and cancels its old queue; never return another user's subscription to the client.
- The user explicitly requested a newly-generated GoldEx VAPID pair in the main server `appsettings.json`, under `Notifications:Push`. Only Enabled/PublicKey are exposed through IPushNotificationService; never send PrivateKey to clients/logs or rotate the key on startup. Both development and published enterprise service workers import the same root `notification-worker.js`; preserve their existing PWA/cache rules. The browser requests permission only from the explicit enable action; granted subscriptions restore on sign-in, while device opt-out is respected. Logout revokes persisted subscriptions for that user across stores. Provider URLs/keys are validated; outbound redirects are disabled and sends have a 20-second timeout.

## UI Design Review Reference

- The initial code-based comparison with the sibling `Mkx.Templates.Blazor` template is recorded in [UI_DESIGN_REVIEW.md](./docs/ai/UI_DESIGN_REVIEW.md). The implemented palette, mode transition and AppBar phase is documented in [APPEARANCE.md](./docs/ai/APPEARANCE.md); the remaining review proposals are not implementation decisions.
- GoldEx already has six paired light/dark palettes in `GoldEx.Client.Components/Themes/ColorPalettes.cs` and persisted appearance in `ThemeService`; improve these existing mechanisms before adding another theme system.
- Mkx and MeetFlow use native Blazor navigation. The user explicitly requested copying that shell into GoldEx; this supersedes the earlier appearance-review recommendation to retain MudBlazor navigation. Application pages and render modes remain unchanged.
- Shared presentation rules in `GoldEx.Server/wwwroot/css/app.css` affect nested MudBlazor surfaces and animations. Inspect both these rules and component-local styles before changing card borders, shadows, motion or dialog scrolling. The current `.goldex-glass-card` has an opaque theme surface despite its name.
- `AppearanceControls` in AppBar/account management and the floating `PalettePicker` share `ThemeService.IsChanging` and the asynchronous `OnAppearanceChanged` event. BaseLayout acknowledges its completed render before the appearance module captures the new MudBlazor stylesheet; preserve this acknowledgement and release event subscriptions on disposal.
- The appearance module is served from the shared Razor library at `_content/GoldEx.Client.Components/js/appearance.js`. Calculator imports the same BaseLayout and theme contract, so do not move that module into enterprise-only server assets or remove its legacy `ToggleMode()` entry point without updating Calculator.
- The user requested Mkx's floating palette: `PalettePicker.razor` is mounted once at enterprise MainLayout root, outside page animations. Its shared RCL `js/palette-picker.js` is adapted from Mkx, uses native popover with a connected SVG sheet, supports mouse/pen/touch drag plus ArrowUp/ArrowDown/Home/End, clamps between header and bottom nav (including visual viewport changes), and stores a normalized position under `GoldEx.PickerPosition`. Palette choices use the existing six `ColorPalettes` and `IThemeService.SetPaletteAsync`, preserving mode/persistence/reveal behavior. Remove sidebar swatches entirely; do not reintroduce `NavigationAppearance`. The floating tab stays available on mobile; it has no hide action requiring recovery through NavMenu. Route changes close the sheet; disposal removes all event listeners. GoldEx Mini also mounts the shared picker. Public vitrine keeps its separate appearance.
- Enterprise geometry in `appearance.css` now explicitly matches MeetFlow at the user's request: AppBar is **82px from 960px**, **72px above 650px and below 960px**, and **70px through 650px**, plus top safe area. Content retains its 12px gap. This latest request supersedes the earlier compact 60px/56px header preference. `--gex-content-offset` and `--gex-table-layout-delta` automatically shrink all five responsive-table variants by the additional header height (22px desktop, 16px tablet, 14px phone); keep the original 56px table baseline, and do not subtract the increase a second time in individual table rules. The sidebar spans the full viewport. Keep the default table delta zero outside the enterprise shell and do not globally hide body overflow.
- Mobile main-content horizontal padding is restored to **0 below 960px** (desktop stays 16px). Commit `3422185c` added 12px per mobile side, reducing usable body width by 24px; the user explicitly requested the earlier width. Before that commit, `MainLayout` used `py-4` on mobile and `pa-md-4` only from 960px, so mobile shell padding was zero. Preserve page-level gutters rather than adding a second shell gutter.
- Navigation and palette regression checks: `node --test scripts/tests/navigation.test.mjs scripts/tests/palette-picker.test.mjs scripts/tests/quick-create.test.mjs scripts/tests/appearance.test.mjs` covers mobile focus wrapping, inert-state preservation, breakpoint release/disposal and the existing appearance transition contract. Local verification must also exercise actual signed-in sidebar, notifications and store selection.
- Preserve the original `CreateGoldTheme` identity and base theme, including vivid Info/Success/Error colors, contrast text, secondary text, default neutral table/input lines and 24px radius. The latest explicit user request permits the light surface/background change documented below. The user rejected both the initial darker gold redesign and the partial restoration: darkened blue/green/red actions, dark gold-button text and gold table lines still looked less lively. The Gold factory and base theme were first restored verbatim from the original revision; the subsequent requested card separation is the only light surface/background exception. Keep the redesigned non-Gold palettes, appearance animations and the current native AppBar. Do not reinterpret Gold's colors again without a new explicit user request, or globally mute semantic AppBar icon colors.
- The user rejected the first subtle Gold shadow polish as imperceptible and explicitly requested Ocean-like card definition. Gold now uses the same shared card and hover shadows as Ocean from `app.css`; do not reintroduce weaker Gold-only shadows. In `CreateGoldTheme`, light `Surface` is white (`#FFFFFF`) and `Background` is warm `#F5F3EE`, separating cards from the page like Ocean while preserving Gold accents and semantic/text colors. These shared palette values also apply to Calculator. The primary-button highlight and native workspace styling live in shared `appearance.css`, scoped to `html[data-gex-palette="Gold"] .goldex-shell`. Enterprise and Calculator load this stylesheet; public vitrine is separate. The existing appearance module supplies the root palette/mode attributes after browser synchronization.

---

## Model Context Protocol (MCP) & AI Integration Architecture (اتصال هوش مصنوعی و کلیدهای دسترسی)

1. **Multi-Tenancy, OAuth 2.0 & PAT Authentication**:
   - **Dual Authentication**:
     - **OAuth 2.0 (RFC 6749, RFC 7636 PKCE S256)**: Full authorization code flow for web-based AI clients (Google Gemini, ChatGPT Custom GPTs, Claude Web) with interactive Persian consent UI at `/oauth/authorize`, automatic client registration (RFC 7591) at `/oauth/register`, and standard token exchange at `/oauth/token`.
     - **Personal Access Tokens (PAT)**: Direct `Bearer gex_pat_...` or `X-API-Key` for IDEs (Cursor, Antigravity, Windsurf) and local scripts.
   - **Discovery Metadata**:
     - `GET /.well-known/oauth-protected-resource` (RFC 9728): Advertises authorization servers and supported scopes.
     - `GET /.well-known/oauth-authorization-server` & `GET /.well-known/openid-configuration` (RFC 8414): Full server metadata for automated client handshake.
   - `ApiKeyAuthenticationMiddleware` authenticates both OAuth Bearer tokens and PAT keys (SHA-256 hash), establishing the `ClaimsPrincipal`.
   - `StoreResolutionMiddleware` automatically resolves the active store (`StoreUser`), ensuring all MCP operations are tenant-scoped via EF Core global query filters (`IStoreFiltered`).
2. **Endpoints**:
   - `POST /mcp`: JSON-RPC 2.0 HTTP endpoint for standard MCP tool discovery and execution. Returns `401 Unauthorized` with `WWW-Authenticate` header pointing to `/.well-known/oauth-protected-resource` when unauthenticated.
   - `GET /mcp` (or `/api/mcp/sse`): SSE transport for persistent real-time tool sessions.
3. **Persian-First Tool Suite**:
   - `get_live_gold_prices`: Real-time market prices for gold, coins, and foreign currencies with units and update timestamps.
   - `calculate_gold_product_price`: Full invoice-ready gold pricing formula with dynamic price units, wages, seller profit, and tax.
   - `calculate_scrap_gold_valuation`: Scrap gold valuation with 750 deduction formulas.
   - `calculate_molten_gold`: Molten gold weight and price estimations.
   - `search_inventory_stock`: In-stock query across products, coins, and currencies.
   - `get_customer_balance`: Multi-currency running ledger balances for customers.
   - `search_customers`: Customer discovery by name or query.
   - `get_customer_statement`: Customer ledger transactions with running balance and price units.
   - `search_invoices` & `get_invoice_details`: Comprehensive invoice discovery and product breakdown with dynamic invoice price units (no hardcoded currency).
   - `get_trial_balance_report`: Accounting trial balance report.
   - `get_used_gold_hidden_profit`: Melting batch hidden profit and assay valuation reports.
4. **UI & Guided Setup**:
   - `PersonalAccessTokens.razor` under Settings (`ClientRoutes.Settings.PersonalAccessTokens = "/base-info/api-tokens"`).
   - Responsive UI (`@layout SettingsLayout`) with expansion panels for Google Gemini/ChatGPT (1-click OAuth), Cursor/Antigravity `mcp_config.json`, Claude Desktop `claude_desktop_config.json`, and Persian prompt cheat sheet with 1-click clipboard copy.
   - One-time reveal modal (`RevealTokenDialog.razor`) displaying the raw secret token with 1-click clipboard copy and security alerts.

---

## Online Showcase & Gallery Website Architecture (ویترین آنلاین طلا و معرفی گالری)

GoldEx provides a public-facing, responsive online showcase and digital catalog for gold and jewelry stores:

1. **Routing & Multi-Tenancy Resolution**:
   - Each store's showcase is accessible via `/{storeSlug}` (e.g. `/fani-jewelry`, `/tabriz-gold`, `/default`).
   - Vitrine subroutes:
     - `/{storeSlug}`: Store homepage, featured items, category highlights, live gold price ticker.
     - `/{storeSlug}/catalog`: Full product catalog with live search, category pills, and gold/jewelry filters.
     - `/{storeSlug}/p/{barcode}`: Product detail with multi-image gallery, real-time live price breakdown (raw gold value + wage/profit), gemstone details, and 1-click WhatsApp/Bale customer inquiry.
     - `/{storeSlug}/about`: Store introduction, address, contact phone, and social links.
   - For anonymous visitor queries, EF Core global query filters (`IStoreFiltered`) are bypassed with `.IgnoreQueryFilters()` and filtered explicitly by the store's `Id` resolved from `storeSlug`.
2. **Product Rules & Invariants**:
   - **Allowed Product Types**: Only `ProductType.Gold` and `ProductType.Jewelry` can be published to the vitrine (`ShowInVitrine`). `UsedGold` and `MoltenGold` are strictly prohibited by domain invariants.
   - **Image Management**: Supports multiple images per product (`ProductImage`), with 1 marked as `IsMain`. Uploaded files are saved to `uploads/products/` with unique UUID v7 filenames.
3. **Store Profile & Social Settings**:
   - Social links (`InstagramUrl`, `TelegramUrl`, `BaleUrl`, `WhatsAppNumber`) and `AboutText` are stored in `Setting` to avoid altering the `Store` schema.
   - Editable in admin panel under `/settings` («اطلاعات ویترین آنلاین و راه‌های ارتباطی»).
4. **UI/UX & Styling Standard**:
   - Custom luxury obsidian-and-gold theme defined in `wwwroot/assets/vitrine/css/vitrine.css`.
   - Lightweight gallery and share interaction helpers in `wwwroot/assets/vitrine/js/vitrine.js`.
   - The public homepage starts with a full-width `vitrine-campaign` carousel. `VitrineHome.razor` prerenders the first banner, and `vitrine.js` registers the element independently of Blazor. The banners are generated editorial images based on Fani Jewellery's emerald set (`20601016`), Rezendorf ring (`20201304`), and nail bracelet (`20900903`). Each banner has a dedicated portrait and landscape WebP under `wwwroot/assets/vitrine/images/`. Keep the caption rendered as HTML and the slide links pointed at the current storefront catalog.
   - In both versions of the second banner, the green accent is on a slim ring worn on one finger. The nail bracelet stays on the wrist. Check both images at banner scale after editing either asset. Use new filenames when replacing public banners because the storefront CDN can cache an existing image URL for a week.
   - The desktop carousel starts below the header in normal page flow. Its minimum height scales with the viewport width so wide screens show both the models' faces and the jewelry.
   - The public storefront shares the same header styles across home, catalog, product, and about pages. The logo is centered with a navigation row on desktop, and the compact mobile header keeps search and catalog shortcuts beside the brand.
   - The homepage category row displays square photos with native RTL horizontal scrolling. The curated Fani WebP assets under `wwwroot/assets/vitrine/images/categories/` are selected by category ID. Other categories use a published product photo when available. Category tiles retain the storefront's catalog query links and product counts.
   - `VitrineSearchPanel.razor` expands in the storefront header's normal layout and pushes the page down. `vitrine.js` synchronizes the toggle's `aria-expanded`, the panel's `inert` state and keyboard focus. Keep the search usable alongside page content. The browser loads the storefront's public product and category API data on first search and renders results using DOM text nodes. The form submits the catalog's `q` query.
   - In the RTL homepage carousel, a rightward swipe advances and brings in the next slide from the left. A leftward swipe moves back. The indicator buttons also select slides and any manual selection stops autoplay for the current visit. Honor reduced-motion preferences for both the transition and autoplay.
   - Fast, fluid 60fps animations, mobile-first responsive layout, and distinct Drawer shortcut for store admins.
5. **Custom Domain & Public Vitrine Link Generation**:
   - Stores support optional `CustomDomain` (configured strictly by Administrators in `/settings/stores`).
   - `VitrineUrlHelper` generates public vitrine product and catalog links using `CustomDomain` (e.g. `https://fanijewellery.ir/{slug}/p/{barcode}`), falling back to current base URL if unconfigured.
   - Inventory management (`VitrineQuickEditDialog` and `InventoryStockList`) includes 1-click clipboard copy and open buttons for public product URLs.
6. **Static SSR & Browser Interaction**:
   - `App.razor.cs` selects static SSR for public storefront requests, and `App.razor` serves the vitrine script without loading or starting Blazor for those requests. Storefront pages opt out of interactive routing from the enterprise app. The enterprise app keeps its existing render modes.
   - Catalog filters, sorting, and expanded pagination use addressable query links and native forms. `vitrine.js` fetches updated SSR catalog markup for in-page updates, keeps browser history and the mobile drawer state, and leaves decimal filtering and pricing logic in Razor/server code.
   - The catalog defaults to its existing grid. `view=list` renders horizontal rows using the same product cards and pricing data, with the image at the RTL start and weight, fineness, sale status and price beside it. Preserve the view in catalog search, filtering, reset, sorting and load-more links. The switch retains the existing filters, sort and loaded page count. Header search keeps list view when started from the catalog. Both modes remain usable through native catalog links without JavaScript.
   - The catalog view switch uses two icon-only links on the same row as the product count, including on mobile. Keep their accessible names and selected state.
   - Catalog list rows show fineness in a chip opposite the image, weight in grams and the configured workmanship rate. The summary carries the fixed-wage unit title. For a legacy fixed wage with no unit title, show the already-calculated total wage in Toman for the piece. Display the price directly and keep the remaining-portion note for partially sold products.
   - Search, gallery, sharing and the homepage slider work through JavaScript. Public storefront components do not need persistent Blazor component state or JS interop.
   - The enterprise service worker bypasses storefront routes on the platform host. The public custom-domain bootstrap unregisters old service workers. Vitrine CSS and JS URLs still use the latest release version as a query string, with a fallback when the list is empty. The host serves `/assets/vitrine/` with `no-store` headers, so a deploy does not require a release-note entry to refresh those assets at the origin.
7. **Catalog "Newest" Sorting**:
   - The `VitrineCatalog.razor` `newest` option uses `Product.CreatedAt` as its chronology field. `GetVitrineProductsAsync` propagates it through `VitrineProductRawProjection` and `VitrineProductSummaryDto`.
   - For the `newest` option, `CreatedAt` descending is the primary ordering key. Availability is only a secondary tie-breaker, followed by `Id` descending for deterministic ordering. Do not place availability before `CreatedAt`, because that makes older in-stock products appear ahead of genuinely newer sold products while the UI says «جدیدترین».
8. **Vitrine Wage Unit & Conversion**:
   - The public vitrine reads the product's current configured wage (`Product.Wage`, `WageType`, and `WagePriceUnitId`). Purchase and sale invoice workflows retain their own wage snapshots, while the product remains the source of the current public/catalog wage.
   - Fixed wages must display `Product.WagePriceUnit.Title`; they must never be labeled with a hard-coded currency title. Percentage wages remain unitless percentages.
   - Vitrine prices are always displayed in Toman, independently of the system default price unit. Before calculating the estimated catalog price, a fixed wage uses its linked `Price.PriceHistory.CurrentValue` (stored in Rial), divides it by `10` to obtain the live Toman rate, and applies `Wage × LiveTomanRate × Weight`. `UnitType.TMN` uses rate `1`, while `UnitType.IRR` uses rate `0.1`.
   - Legacy price units whose `PriceId` is missing may resolve the live price by an exact `Price.Title` match. A missing non-base live rate must never silently fall back to `1`, because that would treat a foreign-currency wage as Toman.
   - Vitrine price breakdowns must use the current store's `Setting.GoldProfitPercent`, `Setting.JewelryProfitPercent`, and `Setting.TaxPercent` and the shared `CalculatorHelper.Product` formulas. Do not hard-code 7% profit or 9% tax: jewelry commonly uses a different configured profit percentage, and tax settings can change.

9. **Partial Sale State in Public Vitrine**:
   - Product.Weight is the original/full product weight; the current public remaining weight comes from the net InventoryStock balance.
   - A vitrine product is partially sold when its positive remaining stock is lower than Product.Weight (using a small decimal tolerance).
   - Public DTOs expose OriginalWeight, RemainingWeight, and IsPartiallySold. Catalog, home/search, product detail, WhatsApp inquiry, and share/story content must explicitly say that weight and price refer to the remaining portion so a partially sold set is never presented as a complete set.

10. **Custom-Domain Deployment Checks**:
   - Check the page HTML and browser network responses for the current vitrine stylesheet/script and the absence of Blazor and WebAssembly bootstrap requests.
   - Test both the slug-prefixed storefront and the custom-domain root and child routes. Preserve the proxy's public storefront asset and response-header policy.
---

## Coin Payment & Trade-In Architecture (تهاتر و پرداخت با سکه در فاکتورها)

GoldEx supports coin-based barter and payments (`PaymentType.Coin = 6`) across both Sell and Purchase invoices:

1. **Domain & Storage Integration**:
   - `InvoicePayment` aggregate holds `CoinInstanceId?`, `CoinQuantity?`, and `CoinUnitPrice?`.
   - Linked to `CoinInstance` with `Restrict` foreign key behavior.
2. **Double-Entry Accounting**:
   - In `AccountingTransactionService`:
     - Debits/Credits `SystemLedgerAccounts.CoinInventory` (کد معین کل موجودی سکه) vs Customer Accounts Receivable/Payable.
     - Supports cross-currency settlement with exchange rate conversion when paying in a currency different from the invoice currency.
3. **Inventory & Kardex Tracking**:
   - In `InventoryStockService`:
     - Sell Invoices (`PaymentSide.Receive`): Coin is received from customer $\rightarrow$ creates `WarehouseActionType.In` entry in stock and coin kardex.
     - Purchase Invoices (`PaymentSide.Pay`): Coin is handed to seller $\rightarrow$ creates `WarehouseActionType.Out` entry in stock and coin kardex.
4. **Friction-Free Instant Coin Entry**:
   - `InvoicePaymentService` automatically resolves or generates unique barcodes/creates `CoinInstance` on the fly when instant coins are registered, removing the friction of needing prior warehouse stock definitions.
5. **UI/UX & Live Price Synchronization**:
   - `PaymentEditor.razor` loads coins list, fetches live market price via `ICoinService.GetPriceAsync`, and binds `CoinUnitPrice` and `CoinQuantity` with auto-computed total amounts, while offering full manual override for price, quantity, mint type, package type, and workshop issuer.

---

## Real-Time Price Streaming & Visual Flash Indicator Architecture (پخش زنده قیمت‌ها با SignalR و انیمیشن درخشش کارت‌ها)

GoldEx uses an event-driven, real-time push architecture for market prices, replacing client-side timer polling with SignalR and hardware-accelerated visual indicators:

1. **Server-Side Change Detection & Efficient Dispatching**:
   - `PriceUpdaterBackgroundService` periodically triggers `IPriceUpdateOrchestrator.UpdateAllAsync()`.
   - In `PriceService.AddOrUpdateAsync`:
     - Compares incoming provider ticks against persisted `PriceHistory.CurrentValue`.
     - Detects genuine numeric price shifts (filtering out duplicate unchanged provider ticks to eliminate redundant network traffic).
     - Computes direction (`PriceChangeDirection.Up` or `PriceChangeDirection.Down`), formats values based on the default system `PriceUnit` (e.g. Rial to Toman conversion), and builds `PriceChangedNotificationDto`.
     - After persisting to the database via `repository.UpdateRangeAsync`, dispatches notifications through `IPriceNotificationPublisher`.
2. **SignalR Hub & Multi-Transport Infrastructure**:
   - `PriceHub : Hub<IPriceHubClient>` mapped at `ApiRoutes.Hubs.Prices` (`/hubs/prices`).
   - Strong typing via `IPriceHubClient.ReceivePriceUpdates(List<PriceChangedNotificationDto>)`.
   - Excluded from COEP isolation restrictions in `WebHostingExtensions` to permit seamless WebSockets handshakes.
   - `SignalRPriceNotificationPublisher` broadcasts price invalidation only, globally for defaults and to server-authorized store groups for overrides. Never broadcast tenant-specific numeric rates.
3. **Self-Healing & Resilient Client Architecture**:
   - `PriceStateService` maintains an in-memory thread-safe price cache and acts as the SignalR client listener.
   - **Automatic Reconnection**: Configured with `WithAutomaticReconnect([0s, 2s, 5s, 10s, 30s])` plus an exponential backoff jittered background loop (`RetryConnectionLoopAsync`) if the connection is permanently closed.
   - **Reconnection Healing**: On `Reconnected`, automatically calls `RefreshAsync()` to fetch a complete snapshot from the database, guaranteeing no missed price updates during temporary offline/reconnect windows.
   - **Tenant-aware refresh**: On invalidation, the WASM client clears the price cache and requests the effective snapshot from the authenticated API. Server-side price state is scoped and does not maintain a cross-request cache. A full page reload on store switch discards browser state. Visual flashes are computed from snapshot differences.
   - **Dormant Fallback Safety Timer**: A slow fallback polling timer (every 2 minutes) runs only when SignalR is disconnected (`HubConnectionState != Connected`), and is immediately stopped when the WebSocket connection is active.
4. **Visual Indicator (Green / Red Flash Animation)**:
   - `PriceCard.razor` and `MarketPriceDeck.razor` compare effective price snapshots to preserve direction indicators after invalidation.
   - When a price increase is received: activates `.price-card-flash-up` / `.market-ticker-card.flash-up` (soft emerald glow and border pulse).
   - When a price decrease is received: activates `.price-card-flash-down` / `.market-ticker-card.flash-down` (soft ruby glow and border pulse).

---

## Inventory Overview & Executive Stock Statistics Architecture (خلاصه وضعیت و موجودی کل انبار در پیش‌خوان)

GoldEx calculates store-wide inventory stock totals and weights directly at the database level using a dedicated high-performance aggregate endpoint:

1. **Database-Level Aggregation (`GetInventoryOverviewAsync`)**:
   - Instead of fetching paged records into client memory (which truncated results when stores exceeded 200 or 500 products), `IInventoryStockRepository.GetInventoryOverviewAsync` executes group aggregations in SQL via EF Core.
   - Converts mesghal to gram using the store's configured `GramPerMesghal` (e.g. 4.6083) for products and molten gold.
   - Accurately counts and sums total active stock (`CurrentQuantity > 0`) across:
     - **Manufactured Gold (`ProductType.Gold`, `ProductType.Jewelry`)**: Exact total weight in grams and total product count (e.g. 4,389 items).
     - **Molten Gold (`ProductType.MoltenGold`)**: Exact total weight in grams and count of molten gold pieces.
     - **Used Gold (`ProductType.UsedGold`)**: Exact total weight in grams and count of scrap/used items.
     - **Coins (`CoinInstance`)**: Exact count of coin instances in stock and total quantity.
     - **Currencies (`PriceUnit`)**: Distinct active currencies with formatted balance amounts, sorted descending.
2. **Unified DTO & Endpoint (`ApiRoutes.InventoryStocks.Overview`)**:
   - `GetInventoryOverviewResponse` encapsulates all stock metrics in a single lightweight payload (~200 bytes), replacing 5 separate heavy HTTP requests previously made by `RecentInventoryOverview.razor.cs`.
3. **Executive Presentation (`RecentInventoryOverview.razor` & `ExecutiveDashboard.razor`)**:
   - **Tab 3 («اجناس من»)**:
     - Top KPI cards display exact total weight and item count without any paging bias.
     - Stock composition section groups all physical inventory items together (Manufactured Gold, Molten Gold, Used Gold, and Coins) with distinct visual progress bars.
     - Average weight per manufactured item is derived from the complete database-wide inventory.
     - Currency section features distinct currency balance cards, active currency count pill badges, and an executive empty-state banner with direct 1-click action shortcuts when no currency balances exist.

---

## Executive Home Dashboard Architecture & Progressive Parallel Loading (پیش‌خوان اصلی و لود موازی و مستقل کارت‌ها)

GoldEx employs a high-performance, non-blocking dashboard architecture on the executive home view (`/?tab=0`):

1. **Problem Solved**:
   - Previously, `ExecutiveDashboard.razor.cs` executed sequential monolithic requests: fetching 500 full invoice entities with nested joins, calculating customer ledger balances across every customer and transaction in the system, querying category sales, and reading inventory overview all behind a single global `_isLoaded` flag.
   - As a result, users experienced multiple seconds of blank/skeleton screen time where all 4 KPI cards, trade charts, capital distribution donut, and unpaid invoice lists were blocked simultaneously until the slowest query finished.
2. **Dedicated Backend Aggregation Endpoints (`IDashboardService` & `IDashboardRepository`)**:
   - Registered under `ApiRoutes.Dashboard` (`/api/dashboard`):
     - `GetTodaySalesAsync`: Instant SQL aggregate filtering `InvoiceDate == Today && InvoiceType == Sell`, grouped by `PriceUnit` (returns amount and invoice count).
     - `GetCustomerBalancesSummaryAsync`: High-speed summary aggregating net customer receivables (our claims) and payables (our debts to customers) grouped by currency/unit, without transferring thousands of customer records over the network.
     - `GetTradeTrend30DaysAsync`: Scoped specifically to the last 30 days (`InvoiceDate >= Today - 29`), grouping invoices by date and type (`Sell` vs `Purchase`) and calculating exact 18K gold weight equivalents via the domain method `Invoice.CalculateTotalWeightEquivalent()`.
     - `GetTopUnpaidInvoicesAsync`: Evaluates recent open invoices, sorting by unpaid balance (`TotalUnpaidAmount`) and returning the top 5 records projected directly into `TopUnpaidInvoiceDto`.
3. **Progressive, Non-Blocking Parallel Client-Side Loading**:
   - In `ExecutiveDashboard.razor.cs`, the monolithic pipeline is replaced with independent parallel asynchronous tasks launched concurrently:
     - `LoadTodaySalesAsync()`
     - `LoadInventoryOverviewAsync()`
     - `LoadCustomerBalancesAsync()`
     - `LoadTradeTrendAsync()`
     - `LoadCategorySalesAsync()`
     - `LoadTopUnpaidInvoicesAsync()`
   - Each card and widget maintains its own state flag (`_isSalesLoaded`, `_isInventoryLoaded`, `_isCustomerBalancesLoaded`, `_isTrendLoaded`, `_isCategoryLoaded`, `_isUnpaidLoaded`).
   - In `ExecutiveDashboard.razor`, each KPI card and chart has dedicated skeleton placeholders. As each individual request resolves (often in under 100-200ms), that specific card smoothly transitions into its active data view and carousel without waiting for other components to finish.

### Customer Balance Sign Semantics

- Customer balances must be netted per customer and price unit across both the receivable and payable customer sub-ledgers using `Debit - Credit`.
- A positive net balance means the store has a receivable from the customer («طلب ما»); a negative net balance means the store owes the customer («بدهی ما») and must be displayed using its absolute value.
- Dashboard totals must classify and sum these per-customer net balances; they must not classify raw receivable/payable ledger columns independently, because one customer can have activity in both sub-ledgers.
- Invoice overview statistics must keep invoice direction explicit: a positive unpaid **sale** invoice is a store receivable, while a positive unpaid **purchase** invoice is a store payable. Purchase balances must not be included in a card labeled «مانده مطالبات».
- Negative invoice balances represent overpayments/credits and must be reported separately or netted at the appropriate customer-and-price-unit level; silently dropping them while summing only positive invoices can materially overstate outstanding receivables.

---

## Customer Overview Statistics (Home Tab 4)

- `CustomersInsightOverview` must get total and customer-type counts from `ICustomerService.GetOverviewAsync` (`GET /api/customers/overview`), which aggregates all customers under the active store's global query filter. Never derive these statistics from the paged recent-customer list.
- The recent-customer request fetches only five records. Retail counts include `RetailCustomer` and `Retailer`; the colleague group includes `Wholesaler`, `MeltedGoldDealer`, `Workshop`, and `AssayingLab`, covering every current customer type.
- Customer percentages use decimal arithmetic and invariant formatting so fractional percentages remain valid CSS widths. Refresh both the overview and recent list after creating a customer from the home tab.

---

## Profit Reporting Data Semantics

- `ReportingMapper` maps `SellInvoiceRpResponse.TotalProfit` from `Invoice.TotalProfitAmount`, which sums invoice item profit amounts. This is the invoice pricing profit component, not a sale-minus-acquisition-cost margin or a gold holding gain calculation.
- `AccountingTransactionService` calculates product COGS using a matched invoice item's base-currency amount per unit of weight multiplied by the sold weight. Its lookup is restricted to purchase invoices containing the product, no later than the sale (using creation time for same-day documents). Existing ledger entries are not rewritten by the profit report.
- `Price.PriceHistory` is an owned current-price object updated in place by `Price.SetPriceHistory` and `PriceService`; it must not be treated as a time series for historical inventory valuation.
- Historical invoice reporting should use stored item amounts and transaction-time rates. `InvoiceProductItem.RecalculateAmounts` reads some current product attributes, so recomputing old invoices from today's product data is not a safe substitute for historical snapshots.
- `/reporting/profit-analysis` and `IReportingService.GetProfitAnalysisAsync` implement the first phase: realized sales analysis for manufactured gold and jewelry. Access is restricted to Administrators/Owners at both the page and API. `ProfitAnalysisOverview` shows the current culture's month-to-date summary on the home dashboard with an independent service scope.
- The report reconstructs acquisition attribution from stored invoice lines; it does not add a persisted lot-allocation table or post accounting entries. It requires exactly one preceding purchase line per product and checks all preceding sold weight, including sales outside the selected dates/customer. Ambiguous origins, missing historical data, manual entries, non-invoice stock movements and reversals are explicitly excluded from totals with a reason.
- Net line revenue excludes tax and includes proportional invoice discounts; purchase cost includes its proportional purchase discount. Additional invoice charges and shop operating expenses are outside this report. Gold weight equivalent comes from stored sale raw amount divided by stored sale gram price, not current product weight/purity.
- Currency decomposition uses transaction-time exchange rates and groups totals by the sale document's base price unit. Gold-rate movement is translated at sale FX; acquisition-cost FX movement is shown separately. Trading margin + gold effect + FX effect equals gross profit. IRR/TMN conversion is exact; incompatible currencies or missing FX are never converted at live rates or silently treated as 1.
- Unrealized inventory valuation, historical market-price snapshots, pooled inventory costing, and molten/used gold, coins and currency trades are outside phase one. The page states these limits. Data retrieval keeps store query filters and projects only selected products' document history. The report returns every calculated row in one response, without `Page`/`PageSize`; `SummaryOnly` still omits items for the dashboard. Like `SellInvoiceReportView`, the screen uses `MudTable Virtualize="true"` over the in-memory list, not server paging or an `ItemsProvider`. Print uses the same complete list.
- Blazor `[SupplyParameterFromQuery]` must not target enum/nullable-enum properties: the query value supplier throws during rendering even if the parameter is absent. Bind enum filters to strings and parse/validate them in `ReadQueryToFilter`, as in `SellInvoicePageBase` and `ProfitAnalysis`.
- Weight-denominated invoice lines (Gold18K/Mesghal) can participate when their document has a positive stored exchange rate to a monetary base. Both the saved gram price and line cost are converted using that document's historical rate; missing rates remain incomplete. For these lines, gold-rate movement is compared directly in the common monetary base and FX is not double-counted. This is historical inventory/sales margin analysis; revaluation of outstanding weight-denominated payables is outside the report.
- Reporting UI follows the existing `Pages/Reports` + `Pages/Base` + `Components/Filters`, `Views`, `Summaries` + `Pages/Prints` separation. Keep report pages thin and use `ReportFiltersBase`, the standard toolbar/table, `ToCurrencyFormat`/`ToWeightFormat`, and summary cards after the table. Profit analysis uses theme primary text for monetary values; avoid light success/warning text on light surfaces. Per user preference, incomplete/instant-sale rows are omitted from the returned items and from screen/print, with no «نیاز به بررسی» statuses or counts in the UI. Response candidate/excluded counts remain diagnostic metadata; displayed row counts use `CalculatedCount`. Exclusions must never turn into zero-cost/profit rows or alter valid totals. Expandable details show the related purchase for calculated rows.
- The reporting index uses the short title «تحلیل سود فروش» so its existing `MudActionCard` aligns with neighboring cards. The dashboard profit summary belongs below the established KPI/chart sections and reuses `goldex-glass-card` and section heading patterns; it is not an extra banner above the main KPIs. Its link carries the displayed period. Profit print uses the common `ReportPrintBase` and the complete report response, independently of which virtualized rows are currently rendered on screen.
- Report action styling follows `SellInvoiceReportView` and `PurchaseInvoiceReportView`: print uses `Color.Success` with `Variant.Filled`, and invoice-view actions use small `Color.Info` filled icon buttons with matching tooltips. Do not override button/SVG colors with report-wide text-color CSS. Profit analysis uses complementary `SmAndDown` / `MdAndUp` visibility rules so the desktop print button and mobile print icon cover every viewport width.
- Profit analysis dates default to empty (`DateRangeExtensions.From(Start, End)`), and the page loads all available history when no dates are supplied. The API, repository and builder must treat a missing start/end as an unbounded side, without substituting today/current month or enforcing a one-year cap. Explicit date filters remain inclusive; preceding history is still required for cost allocation. Clearing a dated URL must reload the unbounded report, including for print. The dashboard's month summary continues to request its explicit month-to-date period. Avoid `AddDays(1)` overflow for a maximum or absent end date when filtering stock movements.

---

## Existing Backup Service Contract

- Backup and restore already have a shared contract in `src/App/Shared/GoldEx.Shared/Services/Abstractions/IBackupService.cs`, exposing `GetBackupFilePathAsync` and `RestoreDatabaseAsync`, and a settings UI in `src/App/Client/GoldEx.Client/Pages/Settings/BackupRestore.razor`.
- When planning backup improvements, inspect the existing implementation first; the shared contract alone does not establish scheduling, retention, or restore verification behavior.

---

## Smart Showcase Tray Architecture (سینی هوشمند پیش‌خوان)

GoldEx provides a real-time smart tray system designed to track items removed from jewelry showcases during customer viewings and counter negotiations:

1. **Domain Aggregate & Multi-Tenancy**:
   - `SmartTray` aggregate root (`GoldEx.Server.Domain/SmartTrayAggregate`) and child entity `SmartTrayItem`.
   - Both entities implement `IStoreFiltered` with explicit `StoreId` properties to prevent EF Core global filter mismatch warnings.
   - Indices on `[StoreId, TrayNumber]` (non-unique index with auto-incrementing sequential numbering to prevent duplicate crashes) and `[StoreId, Barcode]` guarantee sub-millisecond barcode lookups.
   - States: `SmartTrayStatus` (`Active`, `Closed`, `HasDiscrepancy`) and `SmartTrayItemStatus` (`OnTray`, `Sold`, `Returned`, `Missing`).

2. **Dual-Mode Barcode Scanning**:
   - **Desktop HID Wedge Listener**: `smart-tray-scanner.js` detects barcode scanner keystrokes (velocity < 50ms), normalizes Persian numerals (`۰-۹` to `0-9`), filters out manual typing inside inputs, and calls Blazor via `[JSInvokable]`.
   - **Mobile Camera Continuous Scanner**: `ContinuousBarcodeScanner.razor` uses ZXingBlazor with `Decodeonce = false`, frame error suppression, 1.5s debounce, camera switching, and persistent DOM preservation via Blazor `@key`.
   - **Manual Search & Input**: Direct text entry field with instant autofocus.

3. **Zero-Latency Audio & Haptic Feedback**:
   - `smart-tray-audio.js` synthesizes sounds in real-time via the HTML5 Web Audio API (no audio file downloads or lag):
     - Scan success: Double chime (C6 $\to$ E6) + short vibration.
     - Return success: Mellow chord (A5 $\to$ E5) + pulse vibration.
     - Warning: Low sawtooth alert tone.
     - Discrepancy alarm: Pulsing two-tone siren.
     - Tray completed: Uplifting major arpeggio.

4. **Safety & Missing Item Audit Flow**:
   - Salesperson selects between mode 1 (خروج به پیش‌خوان) and mode 2 (برگشت به ویترین).
   - Real-time dwell stopwatch (`DurationSeconds`) tracks how long each jewelry item has remained on the tray.
   - Closing a tray while items are still present launches `SmartTrayDiscrepancyDialog.razor`, requiring discrepancy reason logging and sounding local audio/visual alarms (no external SMS).

5. **Multi-Item Invoice Transfer**:
   - Salesperson checks desired items and clicks «انتقال به فاکتور فروش».
   - Navigates to `/invoices/new/sell?barcodes=BC1,BC2,...`.
   - `SetInvoice.razor` and `EditorForm.razor.cs` automatically parse and append all selected items into the active invoice grid.

6. **Real-Time Store Sync**:
   - `SmartTrayHub` (`/hubs/smart-tray`) streams real-time state changes (`ItemAdded`, `ItemReturned`, `ItemTransferredToInvoice`, `DiscrepancyLogged`) across all active devices in the store via SignalR.

---

## Page & Element Smooth Motion Choreography Architecture (انیمیشن نرم جابجایی بین صفحات و عناصر)

GoldEx implements a unified, high-performance page and element transition choreography system inspired by Apple interface design standards and MeetFlow:

1. **Jitter-Free Stable Scroller**:
   - `html { scrollbar-gutter: stable; overflow-x: clip; } body { overflow-x: clip; }` prevents horizontal scrollbar layout shifts (jumps) when navigating between short and tall pages.
2. **Motion Tokens & Natural Curves**:
   - `--gex-motion-ease: cubic-bezier(0.22, 1, 0.36, 1)` provides an organic, decelerated ease-out curve.
   - Core keyframes: `gex-page-reveal` (subtle vertical rise + fade), `gex-section-reveal` (staggered cards & panels), `gex-soft-pop` (badges, chips, empty states), and `gex-dialog-pop` (modals).
3. **Route Navigation Transitions**:
   - `MainLayout.razor` wraps `@Body` in `<div class="goldex-page-container page-transition">`.
   - `SettingsLayout.razor` wraps `@Body` in `<div class="goldex-settings-content">`.
   - `VitrineLayout.razor` wraps `@Body` in `<div class="vitrine-page-content page-transition">`.
   - `EmptyBoxLayout.razor` applies `.page-transition`.
   - `GoldEx.Calculator.Client` layout (`MainLayout.razor`) wraps `@Body` in `<div class="px-2 px-md-4 calc-page-container page-transition" @key="Navigation.Uri">` with `IDisposable` subscribing to `Navigation.LocationChanged` to auto-close drawers.
   - Dual CSS synchronization: `calculator-luxury.css` is maintained identically in both `src/Calculator/Client/GoldEx.Calculator.Client/wwwroot/assets/css/` and `src/Calculator/Server/GoldEx.Calculator.Server/wwwroot/css/`.
4. **Staggered Element-Level Choreography**:
   - Page headings, breadcrumbs, search bars, and toolbars animate first (`gex-section-reveal` / `calcSectionReveal`, 0.32s).
   - Primary cards, tables, data grids, and dashboards cascade with staggered delays (`:nth-of-type(2)`: 45ms, `:nth-of-type(3)`: 85ms, `:nth-of-type(n+4)`: 125ms).
   - Grid items animate with incremental stagger (`35ms`, `70ms`, `105ms`, `140ms`).
   - Calculator-specific elements: `.calc-segmented-nav` with smooth active indicator glow, `.coin-card` with hover elevation and staggered entrances, `.calc-breakdown-bar` animated segment widths, and quick invoice floating FAB (`quick-invoice-fab.css`) with `calcFabSpring` and speed-dial pop.
5. **Tactile Micro-Interactions**:
   - Action cards, quick-action pills, price boards, and inventory items feature hardware-accelerated hover lift (`translateY(-2px)`) and smooth shadow elevation.
   - Buttons respond with tactile press feedback (`:active { transform: translateY(1px) scale(0.98); }`).
   - Mobile navigation bar tab icons animate with smooth lift and scale (`translateY(-2px) scale(1.08)`).
6. **Modern View Transitions API & Accessibility**:
   - `@view-transition { navigation: auto; }` enables seamless cross-document view transitions in modern browsers (Chromium 126+, Safari 18+).
   - Full `@media (prefers-reduced-motion: reduce)` compliance disables all transitions for users with motion sensitivity.



## Notification verification follow-up (2026-10-27)

The user explicitly confirmed receiving a real device notification after enabling permission («حله نوتیف گرفتم»). Keep this human confirmation separate from mock-provider transport tests. SQL tests use an isolated temporary LocalDB database for lease, membership, tenant and overdue-balance checks; they never modify financial records in the application's development database. Device Push initialization failures must preserve the in-app notification list and provide permission/network feedback.

- Notification drawer geometry supersedes the initial centered Mkx panel: keep physical left anchoring (`inset: 0 auto 0 0`, zero margin), 100dvh height, safe-area header/footer padding and internal list scrolling. Native dialog modality continues to own focus containment and Escape/backdrop cleanup. Do not restore centered positioning or phone gutters around the drawer.


## Calculator workspace tabs (2026-10-27)

- Enterprise `/calculator` delegates its tabbed workspace to `Pages/Calculate/Components/Calculator.razor`. Its six tool titles/descriptions/line icons live in the private Tools metadata in Calculator.razor.cs: simple calculator, Smart Tray, reverse calculation, currency conversion, gold parity and advanced search. The `?tab=smart-tray`/`tray` entry and HelpContext remain intact. The first calculator is public; VisibleTools filters the other five using the authenticated GoldExComponentBase.User state. Selection also rejects authenticated-only tool indexes for guests.
- The user clarified that calculator tabs must be **native HTML/Blazor, with no MudTabs or MudTabPanel**, because MudBlazor's overflow arrows move unreliably in RTL. Calculator renders button/tabpanel pairs with unique IDs, aria-controls/aria-labelledby, aria-selected and roving tabindex. Only the active tool component is instantiated; inactive panel containers stay hidden. The connected workspace styling remains scoped to `.gex-calculator-*`.
- Shared RCL `js/calculator-tabs.js` owns only horizontal scrolling and keyboard/focus behavior. The left/right buttons mean physical screen directions; use native scrollBy with negative/positive left deltas and bounding rectangles for edge states, never infer physical direction from an RTL scrollLeft convention or transform the tab track. Arrows never select another tool. Arrow keys follow RTL geometry and move focus; Enter/Space activate the native buttons, Home/End jump to boundaries. Selected tabs are revealed without scrolling the document vertically. Resize/Mutation observers and listeners must be disposed. Arrow controls are hidden when no overflow exists, and reduced motion uses instant scrolling. Regression checks are in scripts/tests/calculator-tabs.test.mjs.
- Home uses Calculator with HideTabs=true, rendering SimpleCalculator directly. Preserve that branch and its Class/Elevation parameters; the enterprise tab frame must not appear on Home. The standalone Calculator builds its own route-based tool bar with the same styles and overflow controls. The native correction was compiled and run as follow-through to the user's explicit compilation request for this calculator redesign.

- ASP.NET Core MVC validates positional record DTOs using constructor-parameter metadata. Push request DataAnnotations must target the primary constructor parameters (default attribute target), never `[property: ...]`; the latter throws during browser subscription registration. NotificationPushModelValidationTester exercises the real MVC object validator to guard this integration behavior.

- Some Chromium browser subscriptions use the official legacy Google endpoint `https://jmt17.google.com/fcm/send/`. Accept that exact HTTPS host/path in PushSubscriptionValidator alongside FCM; do not broadly allow google.com or rewrite the browser's endpoint to another provider host. The live refresh regression was caused by rejecting this host during granted-subscription restoration. Validation failures now carry named field errors; never throw message-only FluentValidation exceptions without preserving their message in the response (the exception middleware supplies a fallback error when Errors is empty). Diagnostic warnings include error codes/provider hostname only, never endpoint tokens or subscription keys.

- The notification drawer is explicitly full-width throughout the mobile shell breakpoint (below 960px): `width: 100vw` and no outer side border. Desktop retains its 420px width. Preserve full-height positioning and existing focus/scroll/Push behavior.

- Calculator tab text/icons are explicitly neutral for inactive tools (`--mud-palette-text-primary`: near-black in light mode, readable neutral text in dark mode). Only `.is-active` uses the palette primary accent/indicator. Inactive hover must also stay neutral; do not color every tab with the Gold secondary text color.


## Customer directory cards (2026-10-27)

- Enterprise `/customers` now uses a responsive card directory in `Pages/Customers/Components/CustomersList`, replacing MudTable rather than restyling its mobile rows. `CustomerCard.razor` is a display-only component with stable initial avatars, customer type/code/phone, balance and callbacks for the existing editors, removal confirmation, transaction list and invoice list. Scoped CSS uses current palette tokens and one/two/three columns; there is no fixed table-height container or nested list scroll.
- CustomersList now loads 30 customers initially and appends the next 30 through Show More, replacing numbered pagination. It retains the same five sort keys, debounced name/code/phone search, and CustomerFiltersDialog (customer type, debit/credit, registration dates). Search/sort/filter changes restart at 30; successful editor refreshes reload the already-revealed window. A request version guard plus GoldExComponentBase cancellation prevents older searches overwriting newer results. Keep API calls through GoldExComponentBase and preserve the public OnCreate hook used by the two-stage `?create=true` flow in Customers/Index.
- Card balances still load asynchronously through the shared CustomerRemaining component. Its opt-in ShowStatus adds the existing sign interpretation as text (positive = بدهکار, negative = بستانکار, zero = تسویه); default display and monetary calculations remain unchanged for all other callers. Do not derive customer balances from this paged directory query or replace its multi-unit carousel with a single fabricated total.

- The global app stylesheet already styles `.customer-avatar` with an important secondary text color for invoice widgets. Directory initial avatars use the distinct `.directory-avatar` class to avoid that collision. Neutral card surfaces use `--mud-palette-lines-default` and `color-mix` with text-primary; do not assume MudBlazor emits `--mud-palette-action-default-rgb` (it is absent in the live Gold palette).

- The user requested a more compact directory card after the first preview. Cards now use 12px padding, a 40px initial avatar, a single three-column contact/code/registration row, a horizontal balance strip and 44px action targets. Keep registration dates inline instead of restoring the separate bottom date row.
- Each customer card places «تراکنش‌ها»، «فاکتورها» and «گزارش» in a single row on mobile and desktop. Narrow cards hide the action icons to fit the text labels, and the loading skeleton mirrors the three-button row. The buttons use the existing customer transaction dialog, invoice dialog and comprehensive report route.

- Customer card actions use explicit `customer-action-ledger` and `customer-action-invoices` classes: bordered tonal buttons with inset icon backgrounds, palette-primary for ledger and palette-info for invoices. Keep neutral readable labels, 44px touch targets and the compact card height; both actions still invoke their existing callbacks. Avoid restoring the previous bare text-button appearance.


## Customer directory sticky filters and progressive loading (2026-10-27)

- The directory heading and New Customer button scroll away normally. `.directory-filters` then sticks below the native AppBar using `--gex-appbar-height` plus the top safe area and 8px; search, sort and active filter chips remain available while the cards scroll in the document. Keep this local to CustomersList and preserve shell/header/bottom-nav stacking; do not globally lock body scrolling or introduce a second fixed-height card scroller.
- Show More requests use a 30-record batch, raw consumed offset and the existing total. Appends keep old card instances/balances alive; repeated pending clicks are guarded. Query changes cancel earlier work, discard stale responses and restart the list. Append failures preserve existing cards/offset and offer retry. IDs are deduplicated for concurrent edits without basing the next server offset on the deduplicated count.
- The active customer repository uses QueryableExtensions.ApplySorting (not CustomersByFilterSpecification) for its directory query. It now adds NationalId and CustomerType as deterministic tie-breakers before Skip/Take; that combination is unique within a store. Keep this ordering and tenant scoping when changing progressive loading. CustomerOverviewTester covers tied names/dates/phones, 30/30/6 batches and tenant exclusion.
- CustomerCardSkeleton mirrors the compact card for initial and append loading. Keyed CustomerCard instances animate once on insertion with a capped stagger and respect reduced motion; existing cards must not replay their entrance when more records are appended. The first newly appended card receives focus without scrolling for keyboard continuity. Filters and footer announcements remain accessible.

- Live progressive-directory verification loaded 30 then 60 distinct customers, preserved all 30 existing menu/component identities and the mobile scroll position, restarted at 30 after clearing search, and hid Show More for a one-customer result. Sticky filter tops were 78px under a 70px mobile header and 90px under an 82px desktop header. The six CustomerOverviewTester cases passed.

- Customer filters below 960px now occupy a single sticky row: search plus a 44px icon button. Direct sort controls and applied-filter chips are hidden at that breakpoint; their state is exposed by an accessible settings count on the button. CustomerFiltersDialog receives/returns the sort key and direction together with its date/type/account filters; apply resets progressive results to the first 30 in one request, cancel preserves all current settings, and Reset All restores registration-date descending. Desktop retains direct sort controls synchronized with this same state.

- The direct customer sort-direction tooltip is enclosed by a native `.directory-sort-toggle` wrapper, which is hidden together with the sort field below 960px. MudTooltip Class does not decorate its layout root in the current package, so hiding a class passed to MudTooltip leaves a stray arrow/grid row; hide the native wrapper instead.

- The single-row customer toolbar was verified at 320px and 414px with two visible controls and about 70px height, including combined active account/sort settings. Cancel, apply, retained dialog selections and Reset All were checked live; reset restored 30 customers and no badge. Desktop retains four visible controls and registration-date descending, and the mobile sticky top remains 78px below the 70px header.

- Customer directory controls must inherit MudBlazor's theme border radius (`--mud-default-borderradius`, 24px in Gold and 16px in the other existing palettes). Do not add local 10/11/12px radii to search inputs, filter/create/load-more buttons or card action buttons. The previous search wrapper radius conflicted with its theme-rounded outline fieldset; remove that override rather than styling only one input layer. New Customer also retains the shared filled-button shadow/highlight. Card-action skeletons mirror the same theme radius; compact dimensions and the tinted action design remain intact.

- The round mobile filter button keeps MudButton overflow clipping. Its 16px active-settings counter is circular and inset 4px from the top/end so it stays inside the rounded edge; do not position the counter at the square corner of the 44px button.

- The user explicitly removed the inventory search shortcut from the enterprise AppBar. Keep the header free of that search button; inventory navigation and search within individual pages remain available.


## Responsive customer editor dialogs (2026-10-27)

- The user requested MeetFlow's native responsive dialog model, beginning with CustomersList add/edit. The active reference is `D:/source/Municipality/MeetFlow/src/Client/MeetFlow.Client/Components/MfDialog.razor` and its CSS/`meetflow-modal.js`, not the legacy MudDialog components. GoldEx's shared implementation is `Components/Dialogs/ResponsiveDialog*` plus `Services/ResponsiveDialogService` and RCL `js/responsive-dialog.js`. Desktop panels are centered, 610px wide; through 640px they slide from the bottom with 8px gutters, safe-area padding, pinned header/footer and internally scrolling fields. Forms/validation stay MudBlazor. The module respects reduced motion, visual viewport/keyboard changes, modal scroll lock, Escape/backdrop busy guards and focus restoration.
- `ResponsiveDialogHost` is mounted once in BaseLayout. Its one native dialog stays a nonmodal `display: contents` presentation host while idle, then enters the native top layer with `showModal()` while sessions exist. The same MudPopoverProvider and MudSnackbarProvider DOM/instances stay mounted inside this root for its entire lifetime. Do NOT recreate these providers when opening, nesting or closing a form: MudBlazor 9.5 retains references to popover DOM nodes and recreating the provider leaves subsequent card menus at -9999px. No DOM teleporting or z-index workaround is used. Popovers use fixed positioning while the root is modal, outside the animated panel; inactive hosts retain normal page positioning and semantics. The legacy MudDialogProvider remains for unmigrated workflows.
- Sessions form a stack of keyed editor components; inactive parent forms are hidden/inert but retained. One top modal shows the active session. Opening account editors/confirmation from a native customer editor uses this same stack and returns to the parent's draft/focus. Closing a parent cancels descendants; route navigation cancels all sessions, including a pending busy one. Register ResponsiveDialogService as scoped in both AddClientComponents and server AddClientServices.
- CustomersList.OnCreate (including the existing two-stage `?create=true` handoff) and OnEdit now use ResponsiveDialogService. Other customer-editor callers inside invoices, reporting/home and inventory retain their existing MudDialog service contracts. `EditorDialogFrame` renders native content/actions when a ResponsiveDialogSession is cascaded, or a MudDialog wrapper for legacy callers. Keep those compatibility paths until their workflows are explicitly migrated.
- Customer and financial account editors preserve API requests, FluentValidation, generated customer codes, ReturnModel and SubmitIndependently behavior. Save guards and session Busy prevent duplicate submissions or dismissing a pending save. Editing from the native directory starts with EditorDraft.Copy, including nested accounts and decimal values; cancel must not mutate card data. Nested account changes remain part of the customer draft until the customer is saved. Model initialization is guarded against parent busy-state rerenders so codes/price units/account fields are not reset while editing.
- Verification: `node --test scripts/tests/responsive-dialog.test.mjs` covers modality, Tab wrapping, Escape/popover policy, scroll/viewport cleanup and nested focus. `dotnet test src/Tests/GoldEx.Tests.Server/GoldEx.Tests.Server.csproj --filter FullyQualifiedName~ResponsiveDialogTester` covers busy/cancel/results, descendant cleanup and deep draft isolation. Browser checks must include dropdowns inside the modal, card menus after repeated closes, invalid-form feedback, nested account cancellation, the clean-URL quick-create handoff, and mobile/desktop geometry. Do not save or delete real customers/accounts merely for UI testing.
- Live verification passed at 320x640, 414x900 and 1440x1000: mobile panels retain 8px side/bottom gutters, short-screen fields scroll while actions stay visible, and desktop panels center at 610px. Dropdown Escape, nested-account cancellation, draft isolation, clean-URL creation, repeated card-menu positioning and scroll/focus restoration were checked without saving customer/account records. The seven browser-module suites passed 49 tests; ResponsiveDialogTester passed all four cases, including nested price-unit DTOs and decimal preservation.

## Repository handoff verification (2026-10-28)

- The existing development branch is named `Dev` and tracks `origin/Dev`; preserve its capitalization instead of creating a second lowercase `dev` branch.
- Final feature verification passed all 49 browser-module tests and all 39 .NET tests selected by `NotificationPush`, `ResponsiveDialogTester` and `CustomerOverviewTester`. The .NET verification reused the previously compiled output with `--no-build --no-restore`.
- NotificationList no longer has isolated CSS after the drawer redesign; its obsolete empty stylesheet was removed. Notification styling remains in the existing shared appearance stylesheet.


### Enterprise settings workspace (#312)
- The enterprise SettingsLayout uses a sticky right rail with its own scroll at 960px and above. Its top accounts for both the shell content offset and directory sticky offset. Below 960px the AppBar sheet takes over. Keep page content on the document scroll. The barcode preview has its own zoomable canvas.
- Keep settings typography regular, including navigation, headings, actions and editors. The global IRANSans normal face maps to Medium, so enterprise app.css scopes the regular FaNum file to the settings workspace, its sheet and dialogs.
- Pages/Settings/Shared owns the heading, list, loading/error/empty state, actions, pager, confirmation and editor base. Use EditorDraft.Copy for editable rows. Preserve ResponsiveDialogSession busy guards, explicit dismissal and destructive confirmations. Keep store-specific and global price scopes separate.
- Stores, financial accounts and SMS logs use MudTable ServerData. Forward RequestFilter (including search and page offsets) and link the table cancellation token to the request. Verify with SettingsClientTester and browser checks using more than one page of test data.

### Mobile Settings Access (GoldEx Enterprise)
- The redesigned enterprise shell renders its mobile settings entry in `src/App/Client/GoldEx.Client.Components/Layouts/Components/AppBar.razor` for authenticated users only; the profile avatar is not part of the top bar. Account management stays in `NavMenu.razor`.
- `Layouts/Components/Settings.razor` owns the accessible native mobile bottom-sheet dialog; `SettingsSheetLink.razor` renders links, and `wwwroot/js/settings-sheet.js` handles modal focus, backdrop/Escape dismissal and viewport changes. CSS lives in `src/App/Client/GoldEx.Client.Components/wwwroot/css/appearance.css`.
- Keep settings destinations and role-based visibility synchronized with `src/App/Client/GoldEx.Client/Pages/Settings/Shared/SettingsNavMenu.razor`. The breakpoint is below 960px, matching the hidden desktop settings sidebar.

### Active Store Selection in NavMenu (2026-10-28)
- The enterprise active-store selector lives directly in `src/App/Client/GoldEx.Client.Components/Layouts/Components/NavMenu.razor`, inside the scrollable navigation area. Do not revive the removed `StoreSwitcher.razor` / `StoreSelectorDialog.razor` modal pattern.
- NavMenu loads `IStoreService.GetUserStoresAsync` once, retaining the current store for the Vitrine navigation link. Its inline expander presents only the stores accessible to the signed-in user, with current/default badges and accessible button states. The store list must not trigger the NavMenu route-click handler or prematurely close the mobile drawer.
- Switching calls `IStoreService.SwitchStoreAsync`; the existing cookie-backed context requires a full reload, but do it **only in the successful callback**. On failure, leave the current context intact and allow retry. CSS and reduced-motion behavior are in `src/App/Client/GoldEx.Client.Components/wwwroot/css/appearance.css`.

### Native navigation shell, reference to MeetFlow (2026-10-28)
- The live GoldEx enterprise `NavMenu.razor` already uses native `<nav>` and built-in Blazor `NavLink` plus `ShellIcon`. It is **not** `MudNavMenu`. MeetFlow's active `Layout/MainLayout.razor` uses the same native navigation pattern; its old `Layout/Components/NavMenu.razor` with `MudNavMenu` is legacy code, not the active product sidebar.
- Desktop SettingsNavMenu and the mobile Settings sheet both render Layouts/Components/SettingsSections.razor. Maintain all 16 destinations, role checks and the AI module gate there. The shared menu styles live in appearance.css.
- Mobile top-bar logo spacing from the hamburger is `margin-inline-start: 2px` on `.gex-mobile-brand` only below 960px, using RTL logical properties.
- The main NavMenu fetches accessible stores after the first interactive render (not while rendering the initial links); this avoids delaying the initial native navigation. The drawer calls the `navigation.js` update function only when its open state changes rather than on unrelated rerenders, preserving focus trap, inert background, Escape, and scrim behavior.

### Invoice directory native refactor (2026-10-28, issue #243)
- Enterprise invoice list entry `Pages/Invoices/List.razor` wraps `Components/InvoicesList.razor` in the existing main layout without redundant breadcrumbs/headings; invoice page content uses its own responsive layout. The same list component remains usable from customer dialogs through `CustomerId`.
- The main list is a semantic native HTML table on desktop (>=960px) and purpose-designed cards below 960px; neither native table/card rendering nor its next/previous/page-size controls depend on `MudTable` or `MudPagination`. UI CSS is in `InvoicesList.razor.css`; `MudDateRangePicker` is retained for the existing Persian date filtering UX, not for table rendering.
- Preserve `IInvoiceService.GetListAsync`, filtering by date/search/type/scale/status and optional `CustomerId`, sort labels, PDF/view/edit/remove routes and the removal confirmation dialog. `PersistState` keeps URL keys `page`, `size`, `search`, `status`, `type`, `scale`, `start` and `end`. Previous/next pagination and 10/14/25/50 rows per page use server-side Skip/Take; changing filters/page size resets the page.
- Expand rows with an explicit accessible toggle. `InvoiceDetails.razor` provides its own native HTML tables and independent 8-item pagination for related financial transactions and stock movements, using existing `ITransactionService` and `IInventoryStockService` endpoints. Do not modify invoice posting/business logic during list UX changes.
- Both desktop table and mobile cards are present in responsive markup, so `Server/wwwroot/js/invoice-details.js` uses `IntersectionObserver` to activate/fetch details **only for the visible component instance**. This prevents doubled detail/CustomerRemaining network requests. The observer must be disconnected and JS/.NET references disposed when an expanded row collapses or navigates away.
- Keep current and posting-time customer balances lazily inside expanded details; do not mount a `CustomerRemaining` request for every visible invoice. Run `node --test scripts/tests/invoice-directory.test.mjs` and `node --test scripts/tests/*.test.mjs` for UI structural and visibility-observer regression checks; build `GoldEx.Client.csproj` after Razor/code-behind changes.

### Invoice directory matches Customers header and filters (2026-10-28, issue #244)
- The customer directory in `src/App/Client/GoldEx.Client/Pages/Customers/Components/CustomersList.razor` and its isolated stylesheet are the visual/behavioral source of truth for the invoice directory toolbar. Keep the exact `directory-heading`, `directory-title`, `directory-count`, `directory-filters`, `directory-toolbar`, `directory-search`, `directory-filter`, `directory-sort`, `directory-sort-toggle`, and `directory-applied-filters` markup/classes and responsive dimensions synchronized with the Customers component.
- Both pages use `MudTextField` with Clearable/Immediate/500ms debounce for search; `MudButton` with Tune icon for the filter dialog; `MudSelect` for sorting; and `MudIconButton` for sorting direction. Invoice business filters (date, type, trade scale and payment status) are in its existing `InvoiceFiltersDialog` rather than four misaligned desktop inputs. Desktop native HTML invoice table and mobile cards remain independent of MudTable.
- The filters wrapper is sticky below AppBar at `calc(var(--gex-appbar-height, 70px) + env(safe-area-inset-top, 0px) + 8px)`, exactly like Customers; breakpoint <=959px uses search + 44px filter button with sort hidden. `Pages/Invoices/List.razor` uses the same `MudContainer MaxWidth.ExtraLarge` and desktop-only Breadcrumbs wrapper as Customers.
- Invoice pagination uses only previous, current page/total pages and next plus an unobtrusive page-size dropdown (10/14/25/50), with no verbose X-to-Y-of-Z caption. Total invoices appear in the heading badge, matching the Customers count badge. Test parity in `scripts/tests/invoice-directory.test.mjs`.

### Readable invoice/customer typography and Gold palette contrast (2026-10-28, issue #245)
- Customers and invoice directory markup use built-in Mud typography classes (`mud-typography-h5` for page headings, `mud-typography-subtitle1` for customer identities, `mud-typography-body2` for native invoice table). Keep CSS copy/body typography near the standard body1/body2/caption scale with font weights 400/500/600 instead of custom 700-900 and tiny text that looks blurred in Persian.
- Gold palette tokens live in `src/App/Client/GoldEx.Client.Components/Themes/ColorPalettes.cs`. Gold light primary `#8C650F` (5.27:1 on white, 4.75:1 on warm background) and secondary `#8F6510` are deep gold text accents with white button text. Gold `TextSecondary` is neutral dark `#60676C`, never light golden copy; success/info/warning/error light tokens also require >=4.5:1 text contrast. Gold dark bright semantic buttons need explicit dark contrast text to prevent invisible white-on-gold labels. Check text contrast in the actual browser.
- Invoice desktop rows must show `CustomerRemaining` directly in their customer-balance column, matching the pre-refactor invoice list; never replace the value with a 'view balance' action that forces row expansion. Preserve `EnableManualSlide` and the old current-balance service behavior. Expanded `InvoiceDetails` still offers historical balance at issuance alongside transaction/stock details. Do not add a second hidden-mobile CustomerRemaining instance or eager historical balance request per row.

### Warm Gold accents, aligned directory badges and document-sticky invoice table (2026-10-28, #246)
- Keep the light Gold semantic text palette WCAG AA on white and warm backgrounds: primary amber `#986400`, secondary `#8B640E`, success `#087D44`, error `#C12D4B`. The brighter metallic fill `#D1A42D` with dark text `#251D0D` is intentionally scoped by `html[data-gex-palette="Gold"]:not([data-gex-mode="dark"])` to filled primary controls, active native menus and create affordances in `GoldEx.Client.Components/wwwroot/css/appearance.css`. Do **not** set global primary to the bright fill: that would make ordinary links/text on white unreadable. Other palettes/dark mode retain their own semantic colors.
- Both `CustomersList.razor.css` and `InvoicesList.razor.css` align headings and inline count badges using flex, a consistent logical gap and no redundant badge margin; the badge can wrap as a unit on extremely narrow viewports.
- Native invoice desktop table headers stick beneath the existing sticky filter bar and AppBar during **document scrolling**. Never reintroduce `overflow: hidden` or `overflow-x: auto` on `.invoice-results` or `.invoice-desktop-table`: those ancestors prevent `position: sticky` from following document scroll. CSS sticky top uses `--invoice-filters-block-size` set by `Server/wwwroot/js/invoice-sticky-header.js` through a `ResizeObserver` so wrapped active filter chips cannot overlap the column header. Dispose the observer and JS references. When `InvoicesList` is inside a customer dialog, use dialog-relative sticky offsets instead of AppBar height.
- Regression checks: `node --test scripts/tests/invoice-sticky-header.test.mjs`, manual UI review in the actual browser; full suite `node --test scripts/tests/*.test.mjs`.

### Gold active-menu/button contrast and invoice customer phone alignment (2026-10-29, #247)
- Light Gold selected native navigation (`.gex-navigation-menu a.active`, settings nav), filled primary/secondary actions, active segmented tabs and create circle use warm amber background `#996500` with white text/icons `#FFFFFF` (contrast ~4.98:1); hover selected menu uses `#9D6800` with white text (~4.76:1). Keep these styles strictly scoped to the light Gold shell in `GoldEx.Client.Components/wwwroot/css/appearance.css`. Do not change the global semantic primary or override dark Gold with white text on its brighter primary.
- `InvoicesList.razor` renders the phone number in both desktop and mobile templates with `class="invoice-customer-phone" dir="ltr"`. The grid containers should use RTL inline-start/right alignment and `text-align:right` so phone digits retain their LTR reading direction yet appear directly beneath the customer name, not on the opposite edge. See `InvoicesList.razor.css`. Verify contrast and alignment through manual UI review in the actual browser.

### Skeleton paging and invoice financial/stock timeline (2026-10-29, #248)
- `InvoicesList.razor` shows responsive native desktop-table/mobile-card skeleton markup for **every** server request (`if (_loading)`), not only initial empty loads. `LoadInvoicesAsync` invokes `StateHasChanged` and yields before the service request so paging visibly responds at once; stale invoice rows must not remain on screen while navigating. Keep loading/error/empty branches independent and accessible.
- Pagination layout in RTL puts `invoice-page-size` first (visual right) and `invoice-pagination-actions` second (visual left). Allowed page sizes are 10/25/50; default 10. Treat old `?size=14` as default 10, and omit default size from URL. No verbose range count.
- Paid invoice statuses in desktop/mobile use the same solid green `invoice-paid` chip. Background `--mud-palette-success` and foreground `--mud-palette-success-text` respect each theme's correct contrast.
- Expanded `InvoiceDetails.razor` now uses `ol.invoice-event-timeline` for financial transactions and stock movements instead of nested HTML tables. Credit (`TransactionType.Credit`) uses solid success-green chips, debit (`TransactionType.Debit`) solid error-red chips, and amounts follow the same semantic colors. Stock In uses entry-green and Out exit-red. Never derive financial transaction debit/credit semantics from positive/negative amounts; use the enum. Each event retains date, description, amount/weight and affected ledger account where applicable. The existing two service endpoints, independent 8-row pagination, lazy `IntersectionObserver` activation and customer historical balances are preserved. Both tab IDs are unique per component instance for desktop/mobile parallel DOM.
- Detail page navigation also yields before API calls and shows event-card skeletons. Do not reintroduce `MudTable` or `MudPagination` to these sections. Visual review: manual UI review in the actual browser, full suite: `node --test scripts/tests/*.test.mjs`.

### Invoice mobile balance accents and navigation typography (2026-10-29, #249)
- Mobile invoice cards (NOT desktop table) add `UnpaidClass(invoice)` from `InvoicesList.razor.cs` to their root. Scoped mobile CSS applies extremely restrained 5% radial hue plus a 3px `border-inline-start` for `is-credit` (green) and `is-debit`/`is-overdue` (red); paid and zero/neutral balances retain plain surfaces. Derive statuses only from existing invoice logic, not sale/purchase badge colors or an arbitrary customer currency.
- Customer card balances are loaded asynchronously by `CustomerRemaining`, may represent several currencies, and rotate. Never tint an entire customer card based on the presence of a credit/debit value in any single currency; only add a customer-level status when a specifically defined, reliable aggregate business rule is available.
- Mobile invoice header scale/type chips are aligned and minimally 26px tall, the filled paid chip in the amounts grid is reduced to a compact 28px visual. Keep chips readable on 320px screens and in dark/light modes without inflating their typography or competing with the amount.
- `appearance.css`: sidebar invoice create control and active `gex-navigation-menu` items use standard weight 500, as do selected mobile bottom navigation links and bottom create. Selection remains distinguished by its fill and icons, not by heavy bold text. Invoice header create control uses a desktop-only -16px logical inline-end margin to align visually with the search/filter card's outer edge; do not shift the mobile control out of viewport.
- Tests: manual UI review in the actual browser alongside full `node --test scripts/tests/*.test.mjs`.

### Invoice paid chip foreground specificity and both-theme contrast (2026-10-29, #250)
- Mobile `InvoicesList.razor.css` had a broad `.invoice-card-amounts > div span` label rule (specificity higher than `.invoice-paid`) that painted the green paid-status chip's *text* muted gray in light/dark themes. Only amount labels may receive secondary text color; use `.invoice-card-amounts > div > span:not(.invoice-paid)` to exclude the status chip. Paid chip text must explicitly use `--mud-palette-success-text` with sufficient specificity and the ShellIcon SVG must inherit `currentColor`. Changing only the palette or background is insufficient when a more-specific rule overrides the foreground.
- Gold light theme success `#087D44` requires `SuccessContrastText = "#FFFFFF"`. Gold dark success `#3dcb6c` uses `SuccessContrastText = "#151D23"`. Both must exceed WCAG 4.5:1 for normal text. Verified in a real Chrome browser by rendering the source CSS rules and inspecting computed text/SVG/background colors for both themes. This isolated component reproduction is **not** a logged-in end-to-end invoice page screenshot.
- Regression guard: manual UI review in the actual browser checks that the broad selector never returns and both contrast tokens are present. Run complete Node UI suite after any change to invoice chip or mobile label CSS.

### Premium desktop liquid-glass navigation dock (2026-10-29, issue #251)
- Desktop navigation uses the existing `Drawer.razor` / `NavMenu.razor` and native `ShellIcon` links, not MudDrawer. From width 960px the former fixed 238px sidebar becomes the `gex-liquid-dock` 64px translucent/frosted capsule, positioned on the RTL right below AppBar, with glow and liquid-like individual pill expansion on hover/keyboard focus. The `gex-desktop-brand` in `AppBar.razor` takes over the desktop GoldEx logo, while the existing `gex-mobile-brand` and mobile drawer keep their prior behavior.
- Only desktop `appearance.css` media queries resize the workspace (no 238px fixed sidebar) and render the dock. The `gex-menu-scroll` container has **no scrolling** on desktop. `src/App/Client/GoldEx.Client.Components/wwwroot/js/liquid-dock.js` binds via Drawer and calculates visible native links based on the real menu viewport height minus the asynchronously mounted store picker. Remaining links are presented as accessible **cloned** proxies under the More button; proxy clicks delegate to the original NavLink rather than moving or altering Blazor-owned DOM. A MutationObserver watches the full nav viewport for store changes and authorized links; a ResizeObserver watches capacity. Release both observers/listeners in `dispose`. More flyout supports Escape, outside click, route navigation and focus return; multi-column layout prevents inner flyout scrolling when several links overflow.
- Keep active/account/store switch navigation and external vitrine links. The store picker collapses to its logo but expands on focus/hover; account identity collapses to an avatar, with logout available on focus/hover, and `LicenseStatusBanner` remains in the More panel on desktop. Under 960px, `gex-dock-more` and its flyout use `display:contents` so the normal mobile license area still exists; `liquid-dock.js` must not leave the mobile license subtree inert or `aria-hidden`. Keyboard navigation has focus-visible pills, fully accessible button labels and reduced motion/transparency fallbacks.
- Verify `node --test scripts/tests/liquid-dock.test.mjs` and full UI tests. Structural Razor refactor was built using the Client.Components project. Do not claim authenticated live screenshot validation merely from Node tests; a dedicated isolated browser preview failed to connect on 2026-10-29.

### Liquid Dock seamless glass, logout and active-route movement (#252, 2026-10-29)
- The Liquid Dock now uses ONE gex-dock-glass-frame > gex-dock-glass to draw and animate the entire glass outer contour via dockSilhouette(...) CSS clip-path: path(...). An independent gex-dock-liquid-lobe must never be restored: it caused white seams and an uncovered logout region. gex-dock-active-drop remains a separate golden navigation marker with the existing Blazor active-class sync and More fallback.
- ShellIdentity.razor logout includes a visible desktop text span adjacent to avatar; CSS keeps avatar/logout in one hover and focus-within area with no dead zone. Existing mobile logout icon remains unchanged.
- Active store continues using _currentStore.LogoUrl inside circular logo, falling back to store icon only if missing. Store trigger stays enabled for a single store so hover/focus can show details; ToggleStoreList returns for Count <= 1 without opening choices. Desktop chevron uses additional inline-end spacing.
- Run node --test scripts/tests/liquid-dock.test.mjs and the full suite. Component build succeeded. An HTTP 200 does not constitute verified signed-in browser rendering; the dedicated browser failed to connect.
### One-piece dock silhouette (#253, 2026-10-29)
- Desktop: the 272px backdrop-filtered gex-dock-glass underlay is clipped to a SINGLE continuous path: the normal 64px rail is x=208..272 and a local shoulder bends LEFT around the hovered row. The entire desktop aside is transparent. CSS path(...) interpolation is supported and animates in Chrome 156; all path branches share the same command sequence. The old separate glass lobe was removed, and there is a narrow-rail fallback before JS starts. Only desktop >=960px uses the shape; mobile drawer does not.
- The bottom avatar/logout case must use bottomRow=true, where lower control points collapse into a straight wall and the bottom-left corner shifts LEFT. Without this, the bottom protrusion self-intersects and produces two strips. gex-dock-is-account tints the ENTIRE one-piece background pale red; the 206px signout action stays transparent, with text and icon visible, rather than painting another partial red pill.
- Chrome headless static previews showed the middle bulge, revealed an initial bottom double-fold which was corrected, and confirmed a continuous bottom extrusion in a new 1200px desktop render. This is not an authenticated browser test. Guard the no-lobe and bottom contour with scripts/tests/liquid-dock.test.mjs. Temporary previews were deleted.
### Content-fit rounded Liquid Dock and isolated gold primary action (#254, 2026-10-29)
- Desktop gex-dock-glass clips one 272px-wide surface; dockSilhouette(...) now forms a fully rounded ~23px left cap at the hovered row, with shallow shoulders. Never restore a fixed 220px width.
- liquid-dock.js measures natural glyph width with document.createRange()/getBoundingClientRect() (ignoring former label min-width 123px), adds icon/padding/gap allowances and sets --gex-item-expanded-width per original anchor. CSS links use min-width:0 labels and the variable on hover. Recompute when document.fonts.ready completes.
- The New Invoice action is an independent GOLD primary pill; hovering it does NOT expand the shared glass silhouette and the label remains white.
- Profile and logout share the identity bounding rect at the bottom. The former H-106 clamp caused the surface to reach the More (...) row. Now the expansion begins near the avatar and clamps to H-52 with a short upper shoulder. Logout width is content-fit, not 206px.
- Validate with scripts/tests/liquid-dock.test.mjs and full Node suite. Headless Chrome static visuals were inspected, but authenticated live browser testing is separate. Under project policy do not automatically build for CSS/JS UI-only changes.
### Selected Liquid Dock route must be a FILLED Primary pill on hover (#256, supersedes #255, 2026-10-29)
- The #255 text-only workaround was incorrect: it only recolored the expanded active label, leaving transparent glass underneath and breaking Gold dark mode contrast. Do NOT restore the non-Gold .active:hover > span label-only text-primary override.
- On desktop >=960px, every selected NavLink (.gex-navigation-menu > a.active:is(:hover,:focus-visible)) expands to natural --gex-item-expanded-width as a full opaque background: var(--mud-palette-primary) pill with 999px radius and subtle shadow, with BOTH label and SVG icon using color: var(--mud-palette-primary-text). This is the same UX as the New Invoice button. The small selected droplet remains in the unhovered state. Old transparent background active selectors must be overridden for selected hover/focus. Gold light requires warmer #9D6800 and white text; Gold dark uses LIGHT #DAA520 primary and DARK #151D23 contrast foreground. The other dark palettes also use dark foreground against light primary. Mobile remains untouched.
- In liquid-dock.js, selected hovered native NavLink uses the same glass-outline exclusion as New Invoice: renderHull uses shapeTarget=null while the selected link expands as its own opaque pill, keeping the underlying glass narrow. Inactive links still deform the single translucent glass surface. Preserve active-route animation and overflow.
- Chrome headless using REAL DevTools Protocol Input.dispatchMouseEvent (not synthetic JS events or text-only tests) verified computed active hover background/contrast label and SVG for all SIX themes (Gold, Blue, Green, Purple, Red, Orange) in light and dark: 12/12 successful. Gold light background rgb(157,104,0) with white foreground; Gold dark background rgb(218,165,32) with rgb(21,29,35) dark text/icon. Temporary CDP fixture and script removed. This was a browser CSS interaction reproduction, not an authenticated full GoldEx page. scripts/tests/liquid-dock.test.mjs guards the filled pill and glass exclusion.
### Enterprise AppBar desktop breadcrumb migration and Persian clock (#257, 2026-10-29)
- AppBar.razor now contains a single custom RouteBreadcrumbs component after desktop/mobile branding and before actions. Clock appears AFTER actions at the left edge of the RTL topbar. Never add MudBreadcrumbs to the AppBar. On desktop >=960px .goldex-page-container .mud-breadcrumbs is hidden by appearance.css; existing page-local MudBreadcrumbs markup intentionally remains for mobile (user deferred its redesign).
- RouteBreadcrumbs.razor follows NavigationManager.LocationChanged and unsubscribes on Dispose; route hierarchy uses known ClientRoutes prefixes, strips query/hash, names ancestors and current destination, and does not expose raw GUIDs/IDs as labels. Nested Invoice, Inventory, Reporting, Settings, Finance, User Account and other routes are mapped. Dynamic /invoices/set distinguishes create and edit. Extend its labels with new routes. The trail is ellipsized at desktop widths, animated modestly and respects reduced motion.
- Help.razor may render nothing; previously its empty .gex-topbar-help div consumed an entire flex gap. Desktop/tablet display:contents collapses that wrapper; the actual desktop Help button uses order:-1 so it appears to the RIGHT of AppearanceControls in RTL. Small mobile widths continue hiding Help.
- Clock.razor uses PersianCalendar to format weekday/day/month/year (e.g. چهارشنبه ۸ اردیبهشت ۱۴۰۵) and HH:mm clock on the line below, Persian digits, updating each minute with a disposed timer. Decorative calendar icon removed, font size raised.
- Tests: manual UI review in the actual browser validates layout order, route updates, safe IDs, the 47 existing mobile-preserved page breadcrumbs, Help gap and Jalali date. Full Node suite passed 99/99; GoldEx.Client.Components build passed 0 warnings/errors. Pre-existing Liquid Dock #256 CSS regression was scoped to its own CSS section so unrelated later style rules do not break it.
- Task-specific skill: .matemcp/skills/appbar-route-trail/SKILL.md; enterprise release 1.0.105. Local commit only, no push/deploy.
### GoldEx desktop shell fixes: RTL arrow, account hull, store dismissal, release menu, symmetric spacing (#258, 2026-10-29)
- Desktop AppBar custom RouteBreadcrumbs uses explicit left-pointing arrow (U+2190) with CSS direction:ltr;unicode-bidi:isolate to prevent RTL mirroring. Old left-angle glyph mirrored incorrectly. Page-local MudBreadcrumbs remain for mobile.
- Logout is still within the one-piece glass profile silhouette. liquid-dock.js adds 44px account hull clearance; desktop signout is inset by 12px and limited to max 174px with overflow hidden so label/icon fit, and the shape does not engulf the More (...) control. Tests assert dynamic contour, not brittle fixed coordinates.
- Active-store list stays Blazor state. navigation.js captures document pointerdown and keydown Escape, ignores inside clicks, invokes original store trigger.click() for outside/Escape so UI state remains synchronized. Disposal removes listeners; mobile and desktop both work.
- The manual 'تغییرات برنامه' action moves from Home into authenticated NavMenu as ReleaseNotesMenuItem.razor using ReleaseHistory dialog, IAppReleaseService and IVersionReleaseStore. Home still automatically announces new versions. Menu item is a button and liquid-dock.js allLinks includes gex-nav-release for sizing and overflow delegation.
- At desktop >=960px main body --gex-content-gap:26px matches Dock inset 26px. Under 960px keep 12px. Home gex-home-breadcrumb remains visible under 960px, not just below the MudBlazor tablet breakpoint.
- New manual UI review in the actual browser and expanded navigation.test.mjs guard these behaviors. Liquid Dock tests verify the one-piece account contour using dynamic geometry. 106/106 Node tests passed; Client.Components builds 0 warnings/errors. Enterprise release 1.0.106. No push/deploy.
### Enterprise UI follow-up: restore chevron, More-only release notes, responsive directory filter dialogs (#259, 2026-10-29)
- AppBar route-trail separator uses existing ShellIcon Name="chevron-left" SVG instead of plain left arrow or mirrored bracket. Nested gex-shell-icon keeps direction:ltr/transform:none to avoid RTL flipping.
- Authenticated NavMenu owns a single ReleaseNotesMenuItem button. Desktop Liquid Dock refresh() treats button.gex-nav-release as forceOverflow: excludes it from routeLinks/visible slots, always includes it in extras, assigns data-dock-overflow=true, and CSS hides the original. More renders one proxy with RTL flex-start alignment. Clicking command buttons must NOT move active NavLink droplet; only a[href] navigates. Mobile retains native button.
- CustomerFiltersDialog and InvoiceFiltersDialog now use EditorDialogFrame + ResponsiveDialogService Show (same native desktop modal/mobile bottom sheet as customer Editor). The Cascading ResponsiveDialogSession owns Close/Cancel. Parent callers await session.Result and apply the result. Responsive MudGrid layout. CSS gex-filter-mobile-sort hides sort controls at >=960px only. Both mobile filter forms now handle sort label and direction, including invoice query wiring. Desktop toolbar remains authoritative, and clearing customer filters preserves desktop sorting.
- Tests manual UI review in the actual browser and updated manual UI review in the actual browser guard chevron, More dedup/alignment, native editor modal, sorting. 110/110 Node tests passed, GoldEx.Client compiled zero warnings/errors. Chrome actual appearance.css at viewport 1384/1034px desktop and 604/500px mobile verified correct conditional sort display and hidden original/visible flex-start aligned More proxy. Release 1.0.107; no push/deploy.
### Notification drawer and calculator tabs typography normalization (#260, 2026-10-29)
- The shared appearance.css owns notification drawer and calculator workspace typography. Previously notification heading h2 was 800, summary labels/action buttons 700, notification titles 750, calculator tabs 650/800, and calculator context title 800. Non-standard intermediate weights 650 and 750 plus many 700/800 labels made Persian text look cramped and blurry.
- Use a restrained semantic hierarchy: 400 for regular body, quiet buttons and inactive tabs; 500 for medium section labels, unread notification titles, primary buttons, active tabs and calculator context title; 600 only for notification drawer main heading. Read notifications have 400-weight titles; unread ones retain 500 and primary-tinted card background/border, NOT heavy bold. Calculator tab selection still uses Primary color/underline and transitions. Main notification heading is 19px/600, body at least 13px, calculator tabs 14px desktop / 13px mobile, context description 13px/400. Preserve theme variables for light/dark; avoid broad weight overrides inside calculation forms/results where financial numbers may require emphasis.
- Regression suite manual UI review in the actual browser validates hierarchy, contrast and active states. 114/114 Node UI tests passed. Actual Chrome computed styles with appearance.css at 1350px desktop and 500px mobile, light/dark, confirmed heading weights 600/500/400, calculator tabs 400/500 and descriptions 400 in four modes. Static browser CSS check only, not authenticated live app E2E. Do NOT run dotnet build for CSS-only change per project policy. Enterprise release 1.0.108; GitHub issue #260. No push/deploy.
### Minimal unread-only notification drawer (#261, 2026-10-29)
- GoldEx enterprise notifications UI is in Notifications.razor, NotificationList.razor, their code-behinds and the shared appearance.css. The drawer is now unread-only: LoadNotificationsAsync still queries the existing API and maps _items = result.Where(x => !x.IsRead).ToList(), with _unreadCount = _items.Count kept synchronized with AppBar via UnreadCountChanged. Polling every 1 minute, reloading when opened, mark-one-read, mark-all-read, contextual invoice actions stay intact.
- Only a compact header (اعلان‌ها, unread-count chip, conditional خواندن همه, close) and unread notification list remain. Remove redundant summary, manual refresh, list toolbar, per-item جدید chip, footer, long descriptions and giant empty state. An empty inbox shows one short line and a compact check icon. Push activation is a brief row ONLY when supported/configured/not subscribed and permission not denied; it disappears immediately after subscription succeeds. Show feedback only on unsuccessful/unsubscribed attempts. Do not restore Test Push or Disable Push UI: handlers have been removed from Notifications.razor.cs but underlying JS opt-out/test compatibility remains untouched.
- Styles use theme variables and restrained 400/500/600 typography. Preserve message actions, accessibility (ARIA, Escape/backdrop, focus), and mobile dialog.
- Tests: manual UI review in the actual browser guards unread-only state, subscription conditional, UI removal and preserved handlers. manual UI review in the actual browser updated. Full Node suite 118/118 passed. No dotnet build for minor UI/code-behind removal per project build policy. Enterprise release 1.0.109, issue #261; local Dev commit only, no push/deploy.
### MeetFlow-style one-click notification inbox (#262, 2026-10-29)
- The notifications drawer is now a single-action, unread-only inbox modeled on MeetFlow NotificationsDrawer: each notification renders as a full-width native button (.gex-notification-item) with compact icon, medium title, 2-line clamped message, muted time, unread dot and left chevron. No large bordered cards or per-item View, SMS, Read or Delete buttons; only the header Mark All remains. The separate push activation CTA remains.
- NotificationList.razor and codebehind expose EventCallback<GetNotificationResponse> OnOpen. Notifications.razor.cs handles HandleOpenNotificationAsync: MarkAsReadAsync, removes the item from unread list, updates AppBar unread badge via UnreadCountChanged, then closes drawer and navigates using the stored internal NavigateToUrl action (validated as a safe relative slash path) or falls back to ClientRoutes.Invoices.SetInvoice with InvoiceId. Notifications without a valid route are only marked read. Never execute SendReminderSms just because notification was clicked. Keep backend notification button model intact for other clients.
- Preserve polling, mark-all, native dialog Escape/focus, safe internal navigation and unread-only filtering. CSS in appearance.css uses focus-visible, hover/touch feedback, reduced-motion support and theme variables. Tests: manual UI review in the actual browser cover structure, safeguards, styling. 120/120 Node tests passed; Client.Components build succeeded with zero warnings/errors. GitHub issue #262, enterprise release 1.0.110; no push/deploy.
### Approved mobile premium shell, profile license and directory date filters (#263, 2026-10-29)
- AppBar.razor renders centered noncompact ShellBrand on mobile <960px, but keeps real, independently sized hamburger at the physical right and three left actions (appearance, notification with role gate, and Settings bottom-sheet). The contextual Help button still operates on desktop, while on mobile the Help route remains available inside the drawer. At <=399px action buttons reduce to 34px and mobile brand typography/mark shrink to prevent logo overlap; do not remove controls just to center the logo.
- RouteBreadcrumbs is rendered once inside desktop AppBar and once in a separate mobile fixed row gex-mobile-route-bar beneath the mobile AppBar. Desktop remains unchanged; mobile shows the same route-aware links aligned to body gutters, hides page-local legacy MudBreadcrumbs to prevent duplicates. Mobile --gex-content-offset includes a 46px route row so page content is never obscured; preserve the desktop 26px Dock gap. Existing page breadcrumb markup stays in source for compatibility but is visually superseded on mobile.
- NavMenu.razor keeps a single route source and adds a mobile-only 'بیشتر' divider before Settings/Help/About/Release Notes, with release last. Liquid Dock remains desktop-only with overflow handled by JS. ShellIdentity.razor adds MobileLicenseRibbon (hidden in desktop), a compact status/progress/renewal link based on current LicenseState and its OnChange subscription. Regular, Trial, Expired and Unregistered are handled. The preexisting LicenseStatusBanner uses MudHidden SmAndDown and is in desktop More, explaining why users could not see license status on mobile. Mobile ShellIdentity shows account, live license, then clearly labeled signout within one bottom card.
- InvoiceFiltersDialog and CustomerFiltersDialog use the same MudDateRangePicker options as ReportFiltersBase (outlined rounded, adaptive width, report-style from/to placeholder, popover position) inside a subtle theme-tinted group with calendar and clear title. The action footer now uses gold primary Apply, neutral Cancel and muted red Reset; existing filter values, mobile-only sort and parent ResponsiveDialogService are preserved. CSS scoped to gex-filter-date-card and gex-directory-filter-actions. Dark/light tokens preserved.
- scripts/tests/premium-mobile-redesign.test.mjs covers controls, centered-brand CSS, mobile route row/legacy hiding, nav grouping, live license and report picker consistency. Full node UI suite 125/125 passed, GoldEx.Client full build 0 warnings/errors. Chrome CSS check 584px confirmed no brand/control overlap, but a smoke assertion based on bounding rect of padded main element was invalid; use computed padding-top instead. No authenticated UI E2E done. Enterprise release 1.0.111, issue #263, local Dev only, no push/deploy.
### Corrected responsive design scope (#264, 2026-10-29; supersedes #263)
- Approved desktop: center GoldEx brand in AppBar; keep Appearance/Help/Notifications and date/time; RouteBreadcrumbs in a separate desktop body-aligned .gex-desktop-route-bar below AppBar. Include 44px in desktop --gex-content-offset. Liquid Dock unchanged.
- CRITICAL USER CORRECTION: the NEW mobile breadcrumb row is liked and MUST REMAIN. .gex-mobile-route-bar is 46px under original mobile AppBar, included in mobile --gex-content-offset; hide legacy per-page MudBreadcrumbs in mobile styles. Restore original mobile logo/menu/profiles from before #263, but do NOT revert the new mobile breadcrumb row. Mobile filter MudDateRangePicker returned to old compact form, and only desktop .gex-desktop-filter-date receives subtle report-inspired padding/border.
- Desktop license moved from Dock More into live DesktopLicenseRibbon inside ShellIdentity profile hover/focus. Watches LicenseState.OnChange and shows remaining days and renewal link. Mobile profile untouched.
- Shared ResponsiveDialog.razor.css had modal title h2 weight 800, causing excessively bold headings across app; use weight 500 on all viewports.
- Regression manual UI review in the actual browser covers desktop and new mobile breadcrumb, unchanged mobile filter, license, dialog title. Node UI suite passed 125/125. GoldEx.Client build passed 0 warnings/errors before final CSS-only mobile breadcrumb restore. Enterprise version 1.0.112, GitHub #264. Local Dev commit only, no push/deploy. Retired obsolete #263 mobile-redesign test.
### AppBar and license scope correction (#265, 2026-10-29)
- Desktop: GoldEx ICON stays at the physical right; ONLY the GoldEx TEXT is centered. Keep custom RouteBreadcrumbs INSIDE the original AppBar between icon and actions (body-aligned right), not in a separate row; restore Help/Appearance/Notifications and two-line clock positions and original body top offset. Chrome tested actual widths 984/1184/1424px; breadcrumb starts within 22px of right body inset; no overlaps. Preserve glass Dock.
- Desktop license now uses authorized LicenseIndicator icon IN AppBar. Hover/focus opens animated details BELOW icon with live DesktopLicenseRibbon. Do not attach details to Dock/profile (overlaps logout). Mobile ShellIdentity bottom has same live ribbon styled as ONE LINE, no card/progress/caption.
- Mobile keeps its current AppBar/buttons, compact date dialogs and NEW separate breadcrumb row unchanged. Only right-align ReleaseNotesMenuItem icon/text like other RTL NavLinks.
- Regression tests in manual UI review in the actual browser, manual UI review in the actual browser and liquid-dock.test.mjs. Node tests 124/124 and Chrome desktop geometry checks pass. No dotnet build for minor Razor/CSS per repository policy. Version 1.0.113, GitHub #265; local Dev only, no push/deploy.
### Restore original wordmark and unclutter MudDateRangePicker (#266, 2026-10-29)
- The original GoldEx wordmark uses global .brand-text style in src/App/Server/GoldEx.Server/wwwroot/css/app.css, with Cinzel Decorative, 800 weight, .08em letter spacing and a clipped gold gradient. The centered desktop anchor in AppBar.razor must include both gex-desktop-wordmark and brand-text classes. Scoped appearance.css selector restores the original font, weight and gradient compatibility with margin-top:0. Preserve layout, controls, mobile branding and breadcrumbs.
- #264 desktop CSS .gex-desktop-filter-date added border/padding around MudDateRangePicker and forced nested Mud input min-height, creating double outline and enormous date control. Avoid styling internal Mud picker inputs or adding outer border. Both native Invoice/Customer FiltersDialogs now use the normal single-outline picker Class=w-100 inside MudItem xs=12 sm=6: full width mobile, half width desktop. Align picker settings with working Reporting control (rounded/anchor/adaptive), preserving DateRangeChanged, clear, modal, other filters and mobile sort.
- New regression manual UI review in the actual browser checks branded font/gradient, layout breakpoints and absence of offending CSS; desktop-premium-correction test updated for branded class and compact picker. No dotnet build per minor Razor/CSS policy. Enterprise release 1.0.114, GitHub issue #266; no push/deploy.
### Inventory list UX rework (#267, 2026-10-29)
- The main /inventory-stocks/list route now displays InventoryDirectory, a custom responsive stock directory based on invoice directory UX: native desktop sticky table, mobile card list, accessible expand/collapse, sticky search/filter/sort toolbar, colored status hints, loading skeleton on every page transition, and 10-row default server paging with 25/50 options. Enterprise release 1.0.115.
- DO NOT replace the shared InventoryStockList MudTable used by selectable product/stock workflows. Keep it unchanged. The new route-only directory reuses existing inventory service APIs and product/vitrine/barcode/edit/delete operations, while InventoryTraceTimeline provides a custom, paged movement timeline.
- InventoryDirectoryFiltersDialog uses ResponsiveDialogService and EditorDialogFrame, has Product-specific categories and UsedProduct-specific Melted status, with mobile-only sort controls and a compact DateRangePicker. RequestFilter sort, InventoryFilter action (In when Available, Out otherwise), category and date parameters preserve business semantics.
- Preserve URL query parameters page/size/q/type/status/category/start/end/sort/asc; OnParametersSetAsync must compare effective state to avoid duplicate reload after NavigateTo replace and support Back/Forward. A reused JS module invoice-sticky-header.js tracks toolbar height and sets --invoice-filters-block-size; InventoryDirectory.razor.css intentionally uses this same variable for sticky headers. Custom timeline is a separate Razor child component and needs its own isolated CSS.
- Search-by-GUID/QR deep links must infer the actual product/coin/currency item type from the matched inventory result (as the old shared list did), and synchronize Available/Sold with WarehouseActionType before updating the URL.
- Critical safety: deleting a product remains available only when SoldAmount==0; Vitrine/print/edit/transfer interactions must be preserved; coin/currency/product weight and amounts must use their correct units. Existing customer/invoice pages must not be refactored as part of this work beyond the pill radius for the new invoice MudMenu button.
- Regression: manual UI review in the actual browser, all scripts/tests/*.test.mjs, GoldEx.Client build, git diff --check. Additional details live in .matemcp/skills/inventory-directory-ux/SKILL.md. GitHub issue #267, local Dev commit only unless user explicitly requests push.
### Compact inventory / directory action follow-up (#268, 2026-10-29)
- CustomersList, InvoicesList and InventoryDirectory must show active filter count INSIDE the filter button only. Do not render applied-filter chips/clear links below the sticky filter toolbar; filters themselves remain fully functional and clearable in their dialogs. Reduced toolbar height is automatically tracked by the existing ResizeObserver for invoice and inventory sticky table headers.
- InventoryTraceTimeline renders one flex-wrap summary row for each movement: In/Out action, amount with correct unit, date and compact source action (including "مشاهده فاکتور"). A description, when present, follows below. Its layout is scoped in InventoryTraceTimeline.razor.css, including light/dark tokens, focus and reduced-motion. Do not restore tall timeline cards or large source buttons.
- Align InventoryDirectory "ورود جنس" to the same outer horizontal edge as CustomersList "مشتری جدید"; the old inherited -16px desktop inline-end margin was wrong and has been removed in InventoryDirectory.razor.css.
- Inventory mobile cards keep barcode/category/fineness inline in .stock-card-identifiers within the header rather than allocating a full extra row for "عیار 750". Current quantity and sold amount appear in two compact contrasted boxes. Preserve all currency/weight units, coin year, molten assay and inventory actions.
- Color invoice and inventory operation icons via class is-print (info), is-edit (primary), is-store (success), is-link (info), is-danger (error), with translucent theme-colored backgrounds; customer card actions have mildly richer primary/info tints. Text colors and focus indicators remain legible in all themes. No business action semantics changed.
- Regression: manual UI review in the actual browser plus existing scripts/tests/*.test.mjs. Enterprise release 1.0.116. Issue #268; no push without user request.
### Inventory product editor / Vitrine responsive modal refactor (#273, 2026-10-29)
- /inventory-stocks/list InventoryDirectory now calls ResponsiveDialogs.Show<Products.Components.Editor>("ویرایش جنس", parameters, wide:true) and ResponsiveDialogs.Show<VitrineQuickEditDialog>("مدیریت ویترین آنلاین", parameters, wide:true), cloning ProductVm first and preserving refresh/return semantics. These use the same native, animated ResponsiveDialogService / EditorDialogFrame shell as Customers New/Edit, with scrollable body and fixed footer on desktop/mobile. Do NOT revert inventory to DialogService.ShowAsync legacy MudDialog.
- Products/Components/Editor.razor and VitrineQuickEditDialog.razor render EditorDialogFrame with responsive DialogContent/Actions, and code-behind CascadingParameter ResponsiveDialogSession? Session. Always close via Session.Close/Cancel when present; preserve MudDialog fallback for other callers. The Product Editor still validates through ProductValidator and calls IProductService.UpdateAsync; VitrineQuickEdit still calls IVitrineService.UpdateProductVitrineAsync with existing required attribute validation, URL, images, and image upload. No API DTO changes. Session.SetBusy and button guards prevent backdrop/close during saves and uploads. Product images and Vitrine gallery are styled with component-scoped CSS from GoldEx palette, no fixed black UI surfaces; reduced-motion and small screen covered.
- Nested "افزودن دسته‌بندی جدید" from Product Editor is special: inside a responsive session, legacy MudDialog would be BEHIND the native top-layer dialog. Use ResponsiveDialogs.Show<Settings.Components.Categories.Editor> for that nested flow, adapting Categories.Editor to EditorDialogFrame and session completion while keeping legacy MudDialog support. ResponsiveDialog.razor.css now treats nested EditForm-created form as a flex container so fixed actions and scroll body work. Both nested saves and image uploads use Session.SetBusy.
- Tests: manual UI review in the actual browser plus existing Node tests, GoldEx.Client build. Preserve existing Vitrine image main/remove/upload, attributes, link actions and Product category/weight/fineness/wage/stone fields. Release 1.0.121, GitHub issue #273. Work is local Dev, no push unless requested.

### Test maintenance policy (2026-10-30): keep only meaningful behavior checks
- Removed 18 static-only Node UI test files and two mocked Chrome CSS fixtures; inspecting class names, CSS declarations and Razor strings does NOT demonstrate a functional or visually correct UI. Old test versions remain in git history. Do not recreate string-presence tests for cosmetic changes.
- Keep Node tests with actual JavaScript behavior execution, state transitions and interaction checks: appearance/theme, RTL calculator tabs, navigation and focus, Liquid Dock, notification opt-in/navigation, palette picker, quick-create, responsive/nested dialogs, and invoice lazy-loading/ResizeObserver. Some remaining mixed tests still contain static assertions; do not add more.
- For simple CSS/Razor layout edits: make the targeted edit, review git diff, run git diff --check, and perform real desktop/mobile visual inspection if possible. Do not create tests or run the full Node suite automatically. Preserve the existing no-automatic-dotnet-build policy for minor UI edits.
- For genuine behavior changes: run only the relevant retained tests. Run all via node --test scripts/tests/*.test.mjs when broader JS interactions change.
- For accounting/business logic, financial correctness, inventory calculations and API changes: KEEP .NET unit/integration tests and run focused builds/tests. Never remove business tests merely to speed up cosmetic work.
- This maintenance-only cleanup makes no runtime/end-user change and does not bump enterprise releases.json. The current maintained test list and instructions are in scripts/tests/README.md.
- Historical notes may reference prior test totals: those totals describe previous development, not the current active suite.

## GoldEx mobile quick-create entry point (2026-10-30)
- Drawer.razor uses a shared gex-sidebar-create link for the desktop dock and mobile drawer. Only hide it below 960px in appearance.css; the MobileNav QuickCreateMenu is the single mobile new-invoice entry point. Keep the desktop dock CTA.
- QuickCreateMenu typography is scoped to .gex-quick-create: Vazirmatn headings and card titles use standard weight 600, descriptions use 400 and the theme secondary text color. Keep the existing links, dialog animation and native accessibility behaviors.
## Inventory vitrine filter and RTL dates (2026-10-30)
- Main InventoryDirectory applies a nullable ShowInVitrine filter for products only. UI choices are all/inside/outside; the selected value is persisted as the optional vitrine query parameter, included in active filter counts, and cleared for other item types/reset.
- Shared InventoryFilter has an optional nullable ShowInVitrine property. InventoryStockRepository filters by Product.ShowInVitrine before aggregating, counting and paginating inventory; old callers are unaffected because the argument defaults to null. Product QR/GUID lookup clears the filter to preserve deep-link behavior.
- The date range field in inventory/customer/invoice filter dialogs uses the gex-filter-date-range scoped class, standard MudDateRangePicker Adornment.Start and RTL input adornment order to position the calendar on the right.
- Static regression tests are in scripts/tests/inventory-vitrine-filter.test.mjs; targeted infrastructure/client builds succeed. See .matemcp/skills/inventory-directory-ux/SKILL.md. Changes appended to enterprise 1.0.122.
## Customer transfers directory responsive refactor (2026-10-30)
- The enterprise `/finances/customer-transfers` now uses a native sticky responsive directory instead of MudTable: desktop sortable table, independent mobile cards, dedicated date/unit filter dialog, create/edit/delete native responsive dialogs, skeleton/retry/empty states, and 10/25/50 server-paged results.
- Preserve the transfer service business rules, sender/receiver balance preview and existing validation. Native nested customer creation requires ResponsiveDialogs.Show<Customers.Components.Editor> with ReturnModel=true, not a MudDialog behind the parent native modal.
- All component implementation files are under `src/App/Client/GoldEx.Client/Pages/Finances/CustomerTransfers`. See `.matemcp/skills/customer-transfer-directory-ux/SKILL.md` for invariants.
- Test: `scripts/tests/customer-transfer-directory.test.mjs` plus targeted client compilation.
## Finance list and deletion dialog consistency (2026-10-30)
- User feedback on `/finances/customer-transfers` mobile: replace tall vertically-stacked cards with compact number/date/amount plus a readable one-row from/to pair; remove ornamental arrows and keep standard font weights. Hide sort/select in mobile using isolated CSS `::deep`, not styling only the outer wrapper.
- Shared native destructive-confirmation appearance is `.gex-delete-confirm` in `appearance.css`. Customers, invoices and products `Remove` components use `ResponsiveDialogSession`/`EditorDialogFrame`, while retaining the original individual service-side deletion methods and business safeguards.
- `/finances/payment-vouchers` and `/finances/checks` route lists now use dedicated desktop semantic tables plus compact mobile cards, responsive filter dialogs, server paging and existing financial services. Payment editor and all check dialogs use native ResponsiveDialogs and preserve original accounting behavior (including check FX settlement).
- Details and invariants are in `.matemcp/skills/finance-directory-ux/SKILL.md`. Regression tests are in `scripts/tests/finance-directories-refactor.test.mjs`. Verify the UI visually in a signed-in app.
## Molten gold melting batch UX modernization (2026-10-30)
- The `/inventory-stocks/melting-batches` (درخواست ذوب / ورود آبشده از ذوب طلا) route uses a native desktop table, compact mobile cards, status/date filter native dialog, 10/25/50 server-paged requests, and on-demand `MeltingBatchDetails` for original melted products, assay result, waste, accounting transactions and print-barcode.
- `SetMeltingBatch` retains the same three steps, state machine, service methods and financial calculations. Visual changes are scoped to `MeltingBatchForm.razor.css` and step classes; DO NOT refactor the shared selectable `InventoryStockList` globally.
- All three destructive/irreversible stage confirmations use native `MeltingBatchConfirmDialog`; lab/customer and new financial account creation use ResponsiveDialogs. Changes must preserve IMeltingBatchService.CreateAsync/SendToLabAsync/CompleteMeltingAsync, inventory deduction and final molten-gold insertion semantics.
- Details in `.matemcp/skills/melting-batch-ui/SKILL.md`. Test `scripts/tests/melting-batches-redesign.test.mjs` and targeted GoldEx.Client compilation. Append user-readable notes to current 1.0.122 until the pending version ships. Visual validation of actual mobile UI remains separate from compilation.
## Invoice editor P0 modal and stock picker refresh (2026-10-30)
- `Invoices/SetInvoice.razor` uses AppBar breadcrumbs only. `EditorForm.razor` surface uses `.invoice-editor-shell` with standard 400/500-weight typography and responsive spacing; status/amounts, invoice validation, inventory/accounting domain services are unchanged.
- Invoice `PaymentDialog` is a native `EditorDialogFrame` with desktop semantic table, mobile compact payment cards, all original payment methods and receipt/payment totals. `PaymentEditor` is native and preserves remaining-balance arithmetic, check-image upload, all price-unit and exchange rate logic. Nested FinancialAccountEditor, Customer Editor and `PaymentVouchersSelectorList` must open via `ResponsiveDialogService` rather than MudDialog. Positive-only `InvoicePaymentDeleteDialog` confirmation.
- The four item editors (ProductItemEditor, UsedProductEditor, CoinItemEditor, CurrencyItemEditor) and `InventoryItemSelector` open via native ResponsiveDialogs in `EditorForm.razor.cs`; nested add-category/lab/workshop/account dialogs also use native. Item removal uses `InvoiceItemDeleteDialog` and must release reserved product/coin barcodes only after affirmative confirmation.
- `InventoryStockList` remains a shared reusable MudTable because it powers invoice stock selection, melting, kardex and import history. In select mode alone its paging starts at 10 rather than 14; `InventoryItemSelector` improves selection UI/height on mobile and keeps `SelectedItemsChanged`, `Task.WhenAll` conversions and pricing service calls. The deeper replacement of this shared selector is a separate follow-on task; do NOT globally change cross-workflow selection state without validating consumers.
- `PaymentVouchersSelectorList` uses desktop native table + mobile selectable cards while preserving selected voucher IDs and exact `HashSet<GetPaymentVoucherResponse>` return. No API or database changes.
- Run `scripts/tests/invoice-p0-redesign.test.mjs` and check the layout in an authenticated browser.
## Shared stock selector refactor (2026-10-30)
- `InventoryStockList` keeps existing nonselectable MudTable for entry/exit historical details, but `Selectable=true` delegates to the new `InventoryStockSelection`: native desktop checkable rows, compact mobile selection cards, server paging 10/25/50, search, type/status, date/category/sort controls.
- All three shared consumers—invoice item selector, melting ProductSelectionStep, kardex inventory selector—must retain their EventCallback<HashSet<InventoryStockVm>?> signatures. Selected objects remain stable across page changes. Type/status changes clear selection to avoid mixing invoice product/coin/currency objects. Invoice `OnSelectedItemsChanged` resets stale type lists and kardex handles an empty selection notification.
- Continue work on non-selectable entry/exit history and reporting after this isolated selection migration. Static regression `scripts/tests/shared-stock-selector.test.mjs`; client build succeeds. Authenticated visual test remains outstanding. Details in `.matemcp/skills/inventory-directory-ux/SKILL.md`; release notes consolidated in 1.0.122.
## Report UI modernization (2026-10-30)
- All 15 reporting route pages (Index and 14 report pages) use global AppBar breadcrumbs only, plus `gex-report-page` route styling. Shared `ReportFiltersBase.razor[.css]` has no raised old MudPaper; it preserves one `EditForm` + model validation and renders ChildContent alongside an RTL date range picker and adaptive desktop/mobile submit controls.
- The 13 remaining original MudTable report views retain legacy DTOs, sorting, print actions and virtualize semantics; their shadow/elevation is neutralized (0) and their table font sizes/spacing are shared in `appearance.css`. These pages are NOT fully migrated to custom mobile cards yet; tackle individually without altering domain calculations or printable report templates.
- `CustomerBalanceReportView` is the first fully migrated report table: desktop semantic table/mobile cards with native Blazor Virtualize (no pagination) and local sort, source action; financial summary MUST aggregate all `Items`, not only rendered virtual rows. No server or print format changes.
- See `.matemcp/skills/reporting-ux/SKILL.md` and `scripts/tests/reporting-modernization.test.mjs` for verification.
## 2026-10-30 UI regression fixes: melting, manual inventory and reporting
- A user screenshot exposed literal text "SearchQuery" and zero results in melting's used-gold selector. Root cause: `InventoryStockList` passed `SearchQuery="SearchQuery"` as a string rather than binding `@SearchQuery`; child search input now binds `Value="@_search"`. Never regress either.
- `InventoryStockSelection` filters are exclusively through `InventoryStockSelectionFiltersDialog` using `ResponsiveDialogService` and `EditorDialogFrame`. The toolbar has one search and one filter button; product type is hidden in dialog for one allowed type (melting used gold). Keep filtering server-side and selected items across pages. `MeltingBatchForm` RTL Back is ArrowForward and redundant secondary footer Back is removed.
- `ReportFiltersBase` has exactly one "مشاهده گزارش" Submit MudItem inline within the filter MudGrid, never two copies or a detached footer row. `ProfitAnalysisReportView` is a native table plus compact mobile card view; print once, preserve invoice/purchase links, expanded finance detail and full report summary.
- Manual inventory entry ProductList/CoinList/CurrencyList, ExcelUploadDialog, entry submission and entry rollback now use native responsive dialogs. `InventoryEntryConfirmDialog` affirmative-only result guards item deletion/barcode release and irreversible submission/rollback. Preserve all accounting/barcode/Excel request contracts. See `.matemcp/skills/inventory-manual-entry-dialogs/SKILL.md`.
- Regression `scripts/tests/ux-regressions-oct30.test.mjs`; build for structural changes. No authenticated browser confirmation yet. Release notes consolidated into pending 1.0.122 and commit locally on Dev, not push.
## Reporting filter spacing, skeletons, and Virtualize (2026-10-30)
- User screenshots showed a detached submit row with separator/big gaps; fix report layout with one inline Submit MudItem in ReportFiltersBase. A native report-filter-body wrapper makes ::deep CSS reach MudGrid-generated markup. Compact controls and action in same desktop row, mobile stack.
- Remove newly introduced 10/25/50 pagination from CustomerBalanceReportView and ProfitAnalysisReportView: use Virtualize within desktop tbody (SpacerElement=tr) and mobile cards, bounded-height desktop scroll/sticky headers. Do NOT change full financial summary totals, source invoice links, print or calculation logic.
- Replace loading progress bars across all 14 reporting view components with one ReportTableSkeleton. Desktop row skeletons and mobile card skeletons, theme-respecting. Print templates unchanged. Regression tests in scripts/tests/report-virtualization-skeleton.test.mjs; build successful, actual authenticated browser check not yet done.
## Enterprise branded reporting print layout (2026-10-30)
- The 14 built-in reporting print routes under `src/App/Client/GoldEx.Client/Pages/Reporting/Pages/Prints` use the single `ReportPrintBase.razor` shared template. It now renders a polished print-first tenant-branded A4 sheet rather than the old plain title+table+summary. It fetches only tenant-scoped `ISettingService.GetAsync` details (InstitutionName, optional HasIcon, Address and PhoneNumber), then shows GoldEx branding, report title, actual time/range/count, top KPI cards taken from an existing `ReportSummaryVm` section, original table, *all* summary sections, generic notes and footer.
- Do NOT invent figures or incorrectly combine gold grams, tomans, dollars and other units; the top KPI strip always displays its summary section's unit title. Preserve report endpoints, filters, row order, table columns, and complete multi-unit accounting summaries.
- Premium typography/page-break rules: `src/App/Server/GoldEx.Server/wwwroot/css/reports/report-enterprise.css` loads the existing self-hosted Vazirmatn, overrides former blue/gray report CSS, supports portrait A4, named landscape A4 for >=7-column reports, repeated table headers, multi-page CSS counters, restrained gold/ink accents and readable grayscale.
- `src/App/Client/GoldEx.Client/wwwroot/js/report-print.js` now waits for stylesheet, web fonts and store logo before `window.print()`; never return to fixed 500ms guessing. Close only after print. Validate real authenticated print/Save as PDF, especially long multi-page account ledgers, before production.
- See `.matemcp/skills/reporting-ux/SKILL.md`. Regression `scripts/tests/enterprise-report-print.test.mjs` inventories all 14 report print routes.
## Persian digits on enterprise printed reports (2026-10-30)
- All 14 enterprise reporting print pages reuse ReportPrintBase. The shared `Client/wwwroot/js/report-print.js` calls `localizeGoldExReportDigits()` on rendered `.gex-print-document` before invoking the print dialog. It converts Latin `0-9` and Arabic-Indic `٠-٩` to Persian `۰-۹` on DOM TEXT NODES only using a TreeWalker, preserving all accounting DTOs, filters, URLs, PDF numeric data semantics, HTML attributes and JS/CSS internals. Never change numeric storage or service serialization just for display.
- CSS `report-enterprise.css` uses `@counter-style gex-persian-page` plus local `GoldExFaNum` font for CSS-generated print page-number counters, which the DOM text conversion cannot reach; CSS cache key v2. Test using `scripts/tests/enterprise-report-persian-digits.test.mjs` and `scripts/tests/enterprise-report-print.test.mjs`. Verify browser PDF page margins visually before shipping.
## Invoice payment detail full description text (2026-10-30)
- User requires full descriptions in the `PaymentDialog` payment-detail table. The desktop table now uses a 15%/21%/13%/38%/13% colgroup (type/amount/date/description/actions) with a desktop minimum width of 860px, horizontal scroll when needed. Description wraps freely (`white-space:normal`, `overflow-wrap:anywhere`) instead of its previous 180px ellipsis. Preserve mobile payment cards, payment totals, editing and deletion behavior. Focused regression is in `scripts/tests/invoice-p0-redesign.test.mjs`.
## Settlement wizard workflow for invoice payments (2026-10-30)
- Replace the former invoice `ثبت پرداخت` MudMenu with primary `تسویه فاکتور` plus existing-payment review badge; keep direct discount and side-cost actions. Never show unqualified payment method shortcuts before the user has identified the transaction direction.
- `PaymentDialog` is a 3-stage native responsive wizard. Stage 1: two explanatory cards Receive (from customer/seller) vs Pay (to customer/seller), where purchase invoices use seller language. Stage 2: explanatory method cards for cash/bank, transfer, check, used gold, molten gold and coin; no purchase prepayment option in the invoice wizard. Stage 3: existing payment table/mobile cards, editing/deleting, totals, remaining balance, add another payment, final confirmation. On cancellation, newly added items stay in its local list and are not assigned to the invoice.
- New `InvoicePaymentVm` entries use the explicitly selected `PaymentSide`. `PaymentEditor.LockPaymentSide` displays a static, readable summary of the selected direction; editing existing entries continues to allow the original side control. Both invoice types have opposite balance-effect sign conventions: purchase Pay reduces payable and sell Receive reduces receivable. The modal recalculates running outstanding amount as `TotalRemaining + originalItemsEffect - currentItemsEffect` so consecutive entries aren't based on an obsolete balance. Full-remaining shortcut is available only when the entry's side can actually reduce current outstanding balance.
- Preserve the original price-unit, exchange-rate, check, gold purity, coin, license and voucher business logic. The CSS uses RTL, Vazirmatn and compact mobile cards. Run `scripts/tests/invoice-settlement-workflow.test.mjs` and `scripts/tests/invoice-p0-redesign.test.mjs`.
## Invoice settlement UX refinements (2026-10-30)
- The user specifically rejected icon-only controls in the invoice finance summary and excessive bold typography. `EditorForm.razor` now uses `invoice-finance-header` with balance on the RTL leading side and labeled, compact actions: `تسویه فاکتور` (primary), `تسویه‌ها` count, `تخفیف`, `مخارج جانبی` (outline). Footer is separately organized into outline destructive `حذف فاکتور` and outline `چاپ` + primary `اعمال تغییرات`; no three equally heavy filled colors. Mobile uses two-column actions. Styling lives in scoped `EditorForm.razor.css` and uses 400/500 weights rather than heavy bold.
- The user requested full removal of **اعمال پیش‌پرداخت‌ها** from `PaymentDialog` settlement methods, including `OnApplyPrepaymentVouchers`, imports and wizard CustomerId parameter. This does not remove historical voucher-linked transactions, the standalone voucher selector, or any backend voucher infrastructure.
- All 6 settlement method cards have `invoice-settlement-method-top` (icon + title in the SAME row) and description below, responsive two columns on phones. The wizard uses keyed `invoice-settlement-stage` and `ChangeStepAsync` for exit/enter transition with reduced-motion fallback. Keep chosen Pay/Receive direction and balance calculations intact.
- Regression cases in `scripts/tests/invoice-settlement-workflow.test.mjs` and `invoice-p0-redesign.test.mjs`. Successful target build with zero warnings/errors; authenticated browser visual QA still outstanding.
## Rounded invoice controls + discount/extra cost modal migration (2026-10-30)
- Invoice actions follow the shared full pill rounding of customer/invoice/inventory create actions. `EditorForm.razor.css` uses `border-radius:999px` for finance and footer buttons plus 38px physical left clearance next to the desktop expansion button, reduced on phones. Do NOT regress to 10/11px rectangular actions.
- `DiscountList` and `ExtraCostList` are responsive card row editors, not MudTable. The same `InvoiceAdjustmentsDialog.razor` hosts either using `EditorDialogFrame`, preserving amount, notes, currency menu, exchange rate and totals. No old MudPopover/MudOverlay in EditorForm for discount and extra cost.
- The invoice form clones the complete `InvoiceDiscountVm` or `InvoiceExtraCostVm` list on opening the modal, then assigns the new list only when the typed dialog result is affirmative. Cancel must not change the invoice, even when a child component creates an empty starter row. No backend/accounting changes.
- Regression: `scripts/tests/invoice-adjustment-dialogs.test.mjs` with `invoice-settlement-workflow.test.mjs` and `invoice-p0-redesign.test.mjs`. Target client build passed, visual authenticated mobile/desktop QA remains pending.
## Invoice workspace full redesign (2026-10-31)
- `src/App/Client/GoldEx.Client/Pages/Invoices/Components/EditorForm.razor` is now a card-based invoice workbench instead of the former single large MudCard/MudTabs and bottom finance MudExpansionPanel. Four non-blocking anchor sections (main invoice details, customer, line items, finance), responsive two-column layout with sticky finance sidebar on desktop, full-width stacked layout on mobile. Keep one existing `MudForm` with `InvoiceVm` + `InvoiceValidator` validation and all preexisting service behavior. CSS: `EditorForm.razor.css`.
- Selecting a customer reveals a summary card with contact, national id, customer type, CustomerRemaining with the current invoice effect always included (no toggle). Avoid introducing duplicate customer lookups or changing balance signs.
- Four small calculator-style line-item tabs (products including molten, coins, currency, used gold), with visible counts and a single live child list; all original add, edit, delete, barcode and stock-picker callbacks preserved. ProductItemsList/CoinItemsList/CurrencyItemsList/UsedProductsList no longer render MudTable: they have semantic desktop table, mobile cards, compact toolbar and empty state, with shared style via `.invoice-workspace ::deep` in EditorForm. Don't regress to dense MudTable/filled action icon clusters or heavy font weights.
- Financial summary is read directly from existing InvoiceVm totals and is **always visible** in a standalone sidebar card; inline original unit selector popover survives. Settlement/discount/expense actions disabled when there are zero invoice items. Bottom save, print and delete preserve their original methods; no accounting logic or backend APIs changed.
- Run focused invoice tests including `scripts/tests/invoice-workspace-redesign.test.mjs`, `invoice-p0-redesign.test.mjs`, `invoice-settlement-workflow.test.mjs`, and `invoice-adjustment-dialogs.test.mjs`. Verify the workspace in an authenticated browser.

## Invoice editor step links, financial disclosure and compact summary (2026-11-01)

- The four `invoice-workspace-steps` anchors are interactive Blazor links: `EditorForm.razor.cs` records the active step and lazy-imports `wwwroot/js/invoice-workspace.js` to call `scrollIntoView` with reduced-motion support. The module import is intentional: relying on plain hash anchors or a classic script tag does not reliably work with enhanced navigation or nested scrolling. Keep active/focus styles and preserve the accessible href fallbacks.
- The detailed invoice accounting breakdown is inside a closed-by-default accessible native `<details>` accordion, with a `<summary>` titled «جزئیات محاسبات»; the total and remaining amounts, payment actions and popover are **always visible**. `تغییر واحد مانده` is inline with the remaining amount. Do not hide critical totals or change business calculations.
- The invoice accounting-unit strip is pinned to the bottom of its flex-column core card; under narrow viewports it retains natural flow. Remove `invoice-final-review` and its matching loading skeleton, but retain the footer's save/delete/print operations.
- Update the focused `invoice-workspace-redesign.test.mjs` assertions and run the relevant invoice tests. Follow the build, release notes and Git policies above.

## Invoice editor fixed 50/25/25 screenshot layout (2026-10-31)

- Desktop RTL `EditorForm.razor`: the outer `.invoice-workspace-columns` grid has a 3:1 width ratio (`.invoice-workspace-main` right ~75%, `.invoice-workspace-side` left ~25%). The nested `.invoice-workspace-top` splits the main area 2:1 (invoice core on right ~50% of total, compact customer on middle ~25% of total). Invoice lines fill only the main area's next row; the finance card fills the entire left sidebar, not a narrow sub-grid; the redundant final-review card has been removed.
- Assign explicit CSS grid areas `"main finance"` and `"main" "finance"` for responsive stacking. Sidebar children must stretch to 100% width; avoid nested settlement grids that leave an empty left column. Under 1300px the two main columns stack; under 700px the invoice core and customer stack.
- Keep compact customer phone and national ID in distinct rows, plus customer search/add/edit, balance preview and apply-current-invoice switch. Reduce customer card's internal padding/row gaps so its height no longer creates a large vacant gap above invoice items. Keep normal invoice item and settlement calculations, callbacks and responsive table behavior.
- `EditorFormSkeleton.razor.css` must mirror real grid ratios and breakpoints. Focused regression: `scripts/tests/invoice-workspace-redesign.test.mjs` plus invoice settlement and adjustment tests. For UI-only changes, no automatic dotnet build; signed-in visual QA is still required before confirming screenshot-level fidelity.

## Invoice editor polish, mobile layout and unpaid balance unit dialog (2026-11-01)

- In `EditorForm.razor`, keep the page header short (only ثبت فاکتور / ویرایش فاکتور), because breadcrumbs already provide context. The invoice-type chip uses success for purchase and error for sale; payment-status chip uses success for paid/creditor, error for overdue, warning for pending. On mobile, the chips stay opposite the title within the same row.
- Card headers do not repeat «بخش ۱» to «بخش ۴» and use larger medium-weight headings. Customer search `ToStringFunc` shows only `FullName`. Selected customer displays `FullName (NationalId)` in the headline, `PhoneNumber` underneath, balance preview below; the manual apply-current-invoice switch was removed intentionally, and `CustomerRemaining.AddedValue` must always use the current invoice effect. Search-to-card spacing increased.
- `UnpaidBalanceUnitDialog.razor` uses `EditorDialogFrame` and `ResponsiveDialogSession`, with `UnpaidPriceSelector` bound to **draft** unit/rate. Cancel never changes the invoice; Save returns `UnitSelection` to the parent. It explains that changing the tracked outstanding unit does not modify invoice items or payment records, and rejects a missing or invalid exchange rate for a different unit. Switching unit clears the previous rate before a new rate is loaded.
- The financial breakdown is a collapsible grid panel (0fr to 1fr) with `aria-expanded`/reduced-motion fallback and smooth close as well as open. Discount and extra-cost actions show counts only when nonzero. Print button uses green success styling.
- On small screens the barcode field and the add-item action share a row in product/coin lists, with the stock-selector action below; the other list toolbars remain unaffected. `EditorFormSkeleton.razor` renders literal titles/labels/tab names and skeleton placeholders only for data values or data-dependent rows.
- Run focused invoice tests and a targeted client build before completion. All changes to this form must be committed; do not push unless requested. Authenticated browser visual QA is still needed for final pixel-level sign-off.

## Development-only license bypass (2026-10-31)

- The server must bypass GoldEx licensing **only** when the server's actual `IHostEnvironment.IsDevelopment()` is true; never use a client-supplied header/query string or a freely configurable production license bypass.
- `LicenseResolutionMiddleware` sets the per-request `ProductLicense` to a non-expiring `LicensePlan.Regular` in Development without querying `AppLicense` or `ILicenseCache`. `LicenseService.GetLicenseAsync` returns an equivalent synthetic result to SSR and WASM clients. License token/registration/callback service methods explicitly refuse to contact the remote licensing vendor in Development.
- `InitializeLicenseAsync` skips startup license I/O, and `AddHostedServices(builder.Environment)` does not register `LicenseUpdaterBackgroundService` in Development; other hosted services run normally. `CreateStoreRequestValidator` bypasses only the license-related MaxStores restriction in Development.
- Production/Staging continue using real licenses, cache, external activation and updates unchanged. Do not write a synthetic development license to persistent tables. Always verify the no-remote-check/normal-production branches when editing this flow.

### End-of-task Git rule (2026-10-31)
- After each completed GoldEx task, create a local git commit containing all related changes.
- Verify with git status --porcelain -uall after the commit; leave no task-related tracked or untracked changes.
- Split unrelated completed tasks into separate commits. Do not push or deploy unless explicitly requested.
## Home dashboard performance (2026-11-01)
- Default home mounts HomeOperations (one unpaid-invoice call), not ExecutiveDashboard/ProfitAnalysisOverview.
- Statistics tab=5 lazy-loads SVG daily bars, independent KPI cards and an expandable category breakdown; old tab ids 1-4 remain. No MudChart or timer.
- Dashboard SQL projections replace full Invoice Includes for daily trade, unpaid invoices and today sales; customer balance uses grouped ledger summary. Preserve finance formulas. See .matemcp/skills/home-dashboard/SKILL.md.

## EF Core owned invoice items (2026-11-01)
- InvoiceProductItem is EF Core owned by Invoice; never query it with DbContext.Set<InvoiceProductItem>(). Always start with Invoice and project ProductItems through SelectMany for dashboard trends.

## Home statistics interactions (2026-11-01)
- Statistics chart: SVG bars are keyboard, hover and tap selectable and show a pinned/preview daily tooltip without network calls. Category summary accordion retains mounted loaded content for a CSS grid open/close animation (no extra fetch).
## Invoice core form vertical spacing (2026-11-01)

- In `EditorForm.razor.css`, do not reset the invoice core field grid to a single 7-9px gap. Outlined MudBlazor fields with floating labels need at least a **20px desktop row gap** and **16px mobile row gap** so successive rows do not visually touch.
- The `invoice-core-primary-grid` has a bottom margin (20px desktop, 16px mobile) independent of the `invoice-core-price-strip`'s auto top margin; this guarantees separation between the date/due-date row and accounting-unit panel even when the card height is constrained by the neighboring customer card. Align `EditorFormSkeleton.razor.css` with the live field spacing and maintain both create/edit grids.
- Regression test: `scripts/tests/invoice-workspace-redesign.test.mjs`. CSS-only fix: no automatic dotnet build. Commit locally; no push unless requested.
## Invoice product editor numeric input stabilization (2026-11-01)
- `src/App/Client/GoldEx.Client/Pages/Invoices/Components/ProductItemEditor.razor`: 12 decimal `MudNumericField` controls, including weight, profit percent, tax percent, fineness, prices, and conversion rates, had `DebounceInterval="1"` (1ms), which could parse/reformat intermediate text while the user was typing multi-digit or fractional numbers in the native responsive item editor. The debounce was originally introduced on 2026-06-06, before the October modal redesign; no MudBlazor package upgrade was involved in this regression.
- Set those decimal controls to `Immediate="false"` and do not give them a 1ms debounce. They keep their existing decimal model bindings, formats, validators, and ValueChanged business callbacks but commit on blur/Enter rather than during incomplete input (e.g. typing `12.375`). The quantity integer spinner remains an immediate int input.
- Regression guard: `node --test scripts/tests/invoice-decimal-entry.test.mjs`, plus the focused invoice suites. The tests check Razor binding/event wiring rather than reproducing live browser keystrokes; verify the actual authenticated item modal manually with multi-digit values and decimal separators before claiming end-to-end browser QA. The fix is limited to enterprise item editor and does not require a MudBlazor version change.
## Wholesale invoice item profit/tax initialization and rerender safety (2026-11-01)

- Root cause: `ProductItemEditor.OnParametersSet()` previously wrote `Model.ProfitPercent = 0` and `Model.TaxPercent = 0` whenever `TradeScale == Wholesale && !Model.Id.HasValue`. A new item has no persisted ID even after it is added to an unsaved invoice, so subsequent parameter updates (including editing the other numeric field or reopening the item dialog) wiped user changes.
- Never initialize or reset profit/tax in the dialog's parameter/render lifecycle. `EditorForm.OnAddProductItem()` owns **new item defaults once**: wholesale sale/purchase starts with 0% profit and 0% tax; retail sale defaults come from `GetSettingResponse.GoldProfitPercent` and `GetSettingResponse.TaxPercent` (existing fallbacks 7% and 9%); purchase remains 0%. After creation these are independent editable user values and must survive editing, rerender and invoice persistence.
- Existing loaded item values are preserved by `ProductItemVm.CreateFrom`, `UpdateFrom` and `ToRequest`; do not overwrite them based on missing item IDs. Product type switches may still intentionally apply category-appropriate *retail* settings using `SetAsGold`/`SetAsJewelry`.
- Regression guard: `scripts/tests/invoice-wholesale-profit-tax.test.mjs` verifies lifecycle/default/persistence wiring; together with `invoice-decimal-entry.test.mjs`, related invoice tests, and client build. These tests are source-level contract checks, not authenticated browser interaction tests. Commit locally after completing each task; do not push unless requested.
## Invoices list: registration-date sorting and independent date filters (2026-11-01)

- The invoice list defaults to sorting by `CreatedAt` descending (newest registered invoice first), not `InvoiceNumber`. Both desktop toolbar and responsive `InvoiceFiltersDialog` expose `CreatedAt` («تاریخ ثبت») and `InvoiceDate` («تاریخ فاکتور») alongside previous sort choices. Clicking the desktop first table column sorts by registration date.
- Invoice entry date (`Invoice.InvoiceDate`) and registration timestamp (`Invoice.CreatedAt`) are **different concepts**. Keep both date-range controls in the filter dialog: existing `DateRange` for entry/invoice date and new `CreatedDateRange` for registration date. The additional optional `CreatedStart`/`CreatedEnd` fields in `InvoiceFilter` preserve compatibility with existing callers (e.g., MCP report requests using the original 5 positional arguments).
- `InvoicesByFilterSpecification` applies registration start as `CreatedAt >= CreatedStart.Date`, registration end as `CreatedAt < CreatedEnd.Date.AddDays(1)` (end-day inclusive), and combines this with invoice-date, payment, type, scale, search, customer, and paging constraints on the server **before** paging.
- `InvoicesList` carries the registration range through dialog results, filter active count, reset/clear, and persistent URL query parameters `createdStart` and `createdEnd`, using invariant Gregorian `yyyy-MM-dd` values. Maintain the existing `start`/`end` URL parameters for invoice-date filtering; do not overload them.
- Regression tests: `scripts/tests/invoice-directory.test.mjs`, `scripts/tests/invoice-sticky-header.test.mjs`. For shared DTO and server specification changes, build the enterprise server project; commit all changes locally and keep the worktree clean. Do not push unless requested.

## Full-width home sales chart (2026-11-01)
- The 30-day home trade SVG must fill the available desktop card (width:100% and 250px height), never a fixed 900px HTML width or desktop overflow-x:auto wrapper. Keep 900 as viewBox coordinates only, use preserveAspectRatio=none for full-width columns, and position tooltip and Jalali ticks using normalized viewBox percentages. Only narrow mobile viewports may scroll horizontally with min 720px content.
## Coin/currency decimal inputs, async invoice item insertion and global modal dismissal (2026-11-01)

- `CoinItemEditor.razor` had five 1ms-debounced decimal inputs (unit price, nonbanking weight/fineness, package price and related amount). `CurrencyItemEditor.razor` had four equivalent inputs. Like the product editor, these now use `Immediate="false"` to avoid normalizing incomplete decimal typing. Keep integer quantity controls immediate.
- New **product/coin** invoice items reserve their barcode asynchronously. The old flow closed `ResponsiveDialogSession` and then did `AssignReservedBarcodeIfNeeded` and `_model.AddProductItem/AddCoinItem` in `EditorForm`, causing an empty list after dismiss. `ProductItemEditor` and `CoinItemEditor` now accept optional `Func<...Vm,Task<bool>> PrepareAndAddAsync` callbacks: the invoice form passes them **only for new items**, and each editor awaits the callback after validation **before** calling `Session.Close`. This callback does barcode reservation, checks that a brand-new item actually received one, recalculates amounts, updates the invoice list, and requests a render; on failure it returns false and the editor stays open for retry. Legacy inventory/manual entry call sites without the callback still return models to their parents normally; editing existing items retains prior workflow. Button's existing spinner/«در حال ذخیره» stays visible during this await; prevent duplicate submissions and cancel while busy with `_isProcessing` plus `Session.SetBusy`.
- Native `ResponsiveDialog` backdrops are visual `div`s and have **no click handler**, so overlay clicks never dismiss; header X and explicit cancel still work. Remove the native Escape close handler (JS native cancel event is already prevented), consistent with explicit-dismiss-only requirement. `BaseLayout.razor` configures legacy Mud dialogs with `<MudDialogProvider BackdropClick="false" CloseOnEscapeKey="false" />`. Preserve close-X/cancel buttons. Do not apply destructive side effects from overlay clicks.
- Verify with `scripts/tests/invoice-item-dialog-save.test.mjs`, focused invoice regression tests and target client build. These are static regressions and build checks; authenticated browser testing should validate actual latency/barcode behavior. Commit locally, don't push unless user explicitly asks.
## Invoice details: complete accounting and inventory timelines (2026-11-01)

- The `InvoiceDetails.razor` component embeds invoice-specific accounting transaction history (`ITransactionService.GetListAsync` filtered by InvoiceId) and inventory movements (`IInventoryStockService.GetInvoiceInventoryItemsAsync`). Both previously used an 8-event paged timeline with previous/next buttons. These navigation controls and page counters are intentionally removed.
- Keep the two timelines complete by retrieving the server's paginated responses **in bounded batches of 100**, with increasing `RequestFilter` offsets until `response.Total` is reached, then render all collected items in a single ordered timeline. Do not use a single unbounded request and do not stop after the first page. The response's `Total` controls the loop; empty short batches while more events are expected must mark loading failed and offer retry instead of looping forever or hiding missing history. Update visible counts to `collected.Count`.
- Preserve lazy visibility activation via `invoice-details.js`, lazy load of the inventory tab when first selected, existing skeletons, retry actions, account balance summaries, and customer context. The timeline doesn't need pagination or new API endpoints. Focused regression: `scripts/tests/invoice-details-timeline.test.mjs` (source contract), plus the client build. Browser verification with an invoice having more than eight records in each tab remains advisable.
- Follow the enterprise release notes and end-of-task Git policies above.

## Home responsive behavior (2026-11-02)
- Authorized Home page at mobile/tablet widths below 960px shows PriceBoard followed by HomeOperations (both unpaid-invoice and shop-follow-up cards), stacked vertically. Keep the dashboard launcher, shortcuts, navigation tabs, HomeStatistics and other desktop panels out of the mobile branch. Preserve desktop and custom-domain storefront.

### Health-gated GoldEx / Calculator deployment (2026-11-02)
- Both host processes expose an early anonymous /health/ready HTTP endpoint that verifies SQL Server connection and SELECT 1 execution; it bypasses HTTPS redirects, tenant/license resolution and authentication. The existing /api/Health dashboard is not the release gate.
- Docker runtime images install curl and label ir.goldex.health.ready=true. scripts/deploy-affected.py supplies a temporary healthcheck override for every selected Compose service and verifies container health and exact image IDs before Nginx test/reload. Failed rollout restores saved immutable Docker image IDs across all selected tenants/apps; previously uninstalled services are stopped; unselected apps and volumes remain untouched.
- Legacy images lacking this route are verified for running state on rollback; DB schema and data migrations are never reversed. Promotion of latest follows verified readiness; GitHub's successful-deployment state is recorded last. Post-deployment registry-alias or state-recording failures are not automatically rolled back.
- See [DEPLOYMENT.md](./docs/ai/DEPLOYMENT.md) and the [deployment skill](./.matemcp/skills/deployment-health-rollback/SKILL.md) for verification commands.
## Smart tray one-click creation and customer history dialogs (2026-11-02)
- SmartTrayService.CreateTrayAsync accepts empty Title; the default is "سینی شماره {trayNumber}" using the allocated tray number. Explicit old-client titles still work. SmartTrayPage calls the service directly using a blank CreateSmartTrayRequest, guards repeated clicks, and selects the new tray. Old CreateSmartTrayDialog removed.
- Customer list transaction and invoice actions open CustomerHistoryDialog through ResponsiveDialogService (wide desktop modal/mobile bottom sheet). Wrapper retains TransactionList and InvoicesList customer-specific filters/pagination and uses EditorDialogFrame and ResponsiveDialogSession.
- Typography uses 400/500 and rounded controls; scoped style ::deep selectors apply to Mud components. Focused regression test scripts/tests/smart-tray-customer-dialog-ux.test.mjs.

## Mobile responsive dialog motion (2026-11-02)
- GoldEx responsive modals use a persistent native top-layer dialog to preserve popover/snackbar provider DOM. MeetFlow's MfDialog is the reference for motion: a short translateY(18px)/scale(.97) fade, not full translateY(100%) from offscreen.
- In ResponsiveDialog.razor.css use a short entrance for mobile and avoid animated backdrop blur there; keep opacity scrim and native modality. Honor prefers-reduced-motion.
- In responsive-dialog.js keep visualViewport resize handling for keyboard geometry but do not listen to visualViewport scroll for modal repositioning. Cache height and offset to avoid redundant writes. Preserve Escape blocking, scroll lock, nested sessions, provider DOM, focus restoration and non-dismissable backdrop.
- Behavioral coverage lives in scripts/tests/responsive-dialog.test.mjs. Browser visual/performance checks require an authenticated mobile session.

## Customer history dialogs (2026-11-02)
- Invoice EditorForm creates and edits customers with ResponsiveDialogs.Show<Customers.Components.Editor>, not legacy DialogService.ShowAsync. Preserve ReturnModel and ShowFinancialAccounts.
- CustomerHistoryDialog directly hosts a flex-height modal view with a top header, scrolling contents and close footer. Invoice results display compact cards inside the modal. InvoicesList skips its page-level sticky observer for CustomerId-specific views.
- CustomerLedgerDirectory renders transactions as a semantic desktop table or small-screen cards. Preserve customer filtering, server-side search, date and unit filters and pagination.
- Customer editor uses consistent rounded RTL UI. Run customer-ledger-modal-redesign.test.mjs after changes.

## Customer invoice dialog and ledger timeline (2026-11-02)
- CustomerHistoryDialog uses InvoicesList with its original semantic invoice table at desktop viewport widths >=960px, even inside a modal. Do not force invoice-mobile-list visible on desktop. Keep invoice-mobile-list visible only below 960px, using the original invoice cards and correct success-text color for the paid pill. Avoid broad span text color overrides.
- CustomerLedgerDirectory uses a full customer accounting timeline modeled on InvoiceDetails invoice-event-timeline. Fetch all matching ITransactionService results in bounded 100-event batches. Do not reintroduce manual next/previous page UI. Preserve CustomerId, search, unit/date filters, descending posting date and failure handling; replace the entire collection only after every batch succeeds.
- Standard GoldEx typography uses 400/500 font weights. Keep the responsive native dialog and its scrolling header/footer intact.
- Regression: scripts/tests/customer-ledger-modal-redesign.test.mjs; run all JS tests, structural Release build if C# changes. Authenticated responsive browser review is separate.

## Customer invoices extra-wide desktop dialog (2026-11-02)
- Shared ResponsiveDialogService.Show exposes optional extraWide=false, passed through session, host, and ResponsiveDialog. The CSS extra-wide class has a 1280px maximum width, ordinary wide stays 920px, and standard stays 610px.
- Only CustomersList.OnViewInvoices requests extraWide:true alongside wide:true. Customer ledger and other dialogs remain unchanged. This accommodates the invoice directory table within dialog padding on spacious desktop screens; mobile remains unchanged.
- Test scripts/tests/customer-invoice-dialog-width.test.mjs before changing the width contract. Do not globally widen all responsive dialogs.

## Customer invoice viewer close and desktop modal corners (2026-11-02)
- CustomersList.OnViewInvoices is read-only navigation: await responsive session result but never call RefreshAsync() after closing. Refresh after customer create/edit/delete must remain.
- Shared .gex-modal-panel uses 20px radius and overflow:hidden for desktop rounded footers; mobile retains 20px 20px 12px 12px radius. Popover/snackbar providers remain outside animated panel.
- Regression: scripts/tests/customer-invoice-dialog-close.test.mjs.

## Calculator server-rendered responsive dialog dependency (2026-11-02)
- `GoldEx.Calculator.Client` reuses `GoldEx.Client.Components.Layouts.BaseLayout`, which always renders `ResponsiveDialogHost`. That host injects scoped `ResponsiveDialogService` during server prerendering, before WebAssembly starts.
- Calculator WASM already registers that service through `AddClientComponents()`. Calculator **server** must independently register `services.AddScoped<ResponsiveDialogService>()` in `src/Calculator/Server/GoldEx.Calculator.Server/DependencyInjection.cs` `AddComponents()`. Do not assume browser DI satisfies SSR injection.
- CI regression contract: `scripts/tests/calculator-responsive-dialog-di.test.mjs`. Verify Calculator.Server Release build whenever changing shared layout injection or Calculator server services. This is a Calculator-only hotfix; do not add enterprise `releases.json` entries.

## Shared dialog dropdown overlays (2026-11-03)
- Native ResponsiveDialog renders persistent MudPopoverProvider and MudSnackbarProvider inside its top-layer <dialog>, but OUTSIDE the rounded and overflow-clipped .gex-modal-panel. Keep the @Overlays fragment in sibling .gex-modal-overlays AFTER the panel.
- Active overlay is absolute inset:0 z-index:5 above panel z-index:1. The host uses pointer-events:none and the open popover/snackbar uses pointer-events:auto; inactive wrapper is display:contents.
- Do not force .mud-popover position:fixed; MudSelect.PopoverFixed defaults false and MudBlazor OverflowBehavior defaults FlipAlways. Forced fixed can break dropdown geometry on mobile and desktop. Keep long lists scrollable and viewport-bounded.
- Preserve native modal focus/scroll and round corners; tests: scripts/tests/responsive-dialog-popovers.test.mjs and responsive-dialog.test.mjs. Source checks and builds are not real authenticated visual verification.

## Modal-bounded select/autocomplete menus (2026-11-03)
- MudBlazor 9.8.0 positions select/autocomplete popovers against the viewport, not the inner responsive dialog body. Correct overlay z-index alone cannot stop a menu from covering fixed modal actions.
- Shared responsive-dialog.js associates popovercontent-* with its popover-* anchor. For selects/autocompletes in the active modal it computes bounds between panel header and footer, flips up if necessary, caps lists at 340px and available space, and clamps to panel horizontal edges. Only these marked popovers (.gex-dialog-bound-popover) use fixed position with CSS variables and !important. Never globally force .mud-popover fixed or change datepickers/tooltips.
- watchDialogPopovers observes async changes, panel resizing and dialog scroll; stop on deactivate. Visual viewport resize repositions options for keyboard. Preserve existing modal focus and action bar.
- Tests: scripts/tests/responsive-dialog-popover-bounds.test.mjs and full node suite. Temporary headless Chrome geometry checks confirmed popup positions on mobile and desktop; authenticated user sessions still require visual review.

## Exact select popup sizing inside responsive dialogs (2026-11-03)
- The earlier bounded implementation used the popup's width and full panel width merely as max-width, letting desktop dropdowns stretch across the entire modal.
- placeDialogPopovers now measures the closest .mud-select / .mud-autocomplete getBoundingClientRect (not MudPopover's marker parent). Width equals anchor.width, clamped to panel inner width. The .gex-dialog-bound-popover CSS MUST set width:var(--gex-popup-width) !important as well as max-width.
- Desktop lists open immediately below the control even when longer than available space, using their own scrollbar. Flip above desktop only when fewer than 112px fit below. Mobile prefers the side with more room. Keep footer and outer dialog bounds, focus and non-select popovers intact.
- Regression: scripts/tests/responsive-dialog-popover-bounds.test.mjs. Real headless Chrome CSS geometry confirmed a 348px field and exactly 348px dropdown 4px below it, ending above footer. Chrome mobile probe was inconclusive; authenticated visual verification is still separate.

## Inventory Directory

- Inventory management defaults to creation date, newest first. Keep the page, filter dialog reset and URL default aligned on CreatedAt.
## Invoice product gram-price input matches the calculator (2026-11-03)

- Actual regression root: in commit `ecdf54d9`, `ProductItemEditor.razor` gram price changed from 1ms debounce to `Immediate="false"` together with weight, profit and tax. The live gram-price number then lost the expected three-digit grouping after manual edits, even though its initial model value appeared grouped. This was unrelated to any MudBlazor version upgrade; enterprise remains on MudBlazor 9.5.0.
- Compare against the known-working calculator, `src/Calculator/Client/GoldEx.Calculator.Client/Components/TradeInCalculatorComponent.razor`, whose new/used gram rate fields use `MudNumericField T="decimal"`, `Format="#,##0.##"`, and `Immediate="true"`. The enterprise gram-price field now reuses that simple numeric model binding, grouping format and immediate behavior. Keep all other decimal inputs (weight, profit, tax etc.) `Immediate="false"` to protect fractional input. Never reintroduce the earlier experimental `MudTextField<string>` plus custom grouping/parsing methods; those were unnecessary compared with the calculator's existing reliable pattern.
- Regression test `scripts/tests/invoice-decimal-entry.test.mjs` compares enterprise gram price against the calculator source and checks other decimal inputs separately. Client build confirms Razor/C# compilation; signed-in mobile browser typing, caret position and separator visibility still require manual validation.
- Commit locally; do not push/deploy unless asked.

## Invoice cash-payment account picker (2026-11-04)
- PaymentEditor.razor uses MudAutocomplete for the financial account field. OpenOnFocus=true and search that returns the full account list when the selected account's title is refocused are required for mobile touch selection; preserve regular typed filtering. Shared modal popover bounds remain managed by responsive-dialog.js. See .matemcp/skills/responsive-dialog-motion/SKILL.md.
## Mobile directory sticky filters with breadcrumbs (2026-11-04)
- All seven enterprise directories (Customers, Invoices, InventoryDirectory, MeltingBatchesList, CustomerTransfers, PaymentVouchers, Checks) anchor their sticky filter toolbar with --gex-directory-sticky-top; desktop sticky table headings add --invoice-filters-block-size to that same anchor.
- appearance.css defines the desktop baseline as AppBar + safe-area + 8px and overrides it at widths below 960px to add --gex-mobile-crumb-height (46px). The breadcrumb fixed position and content offset use that same crumb token. Never hardcode the old AppBar-only sticky top in a new list.
- The customer invoice list inside a native dialog keeps top:0 and its local sticky header formula; it must not inherit the page-scrolling anchor. See .matemcp/skills/appbar-route-trail/SKILL.md and scripts/tests/mobile-directory-sticky-offset.test.mjs.
## Inventory mobile commercial details (2026-11-04)
- InventoryDirectory mobile product cards show GetWageDisplay(item) and an eligibility-gated ShowInVitrine chip in a wrapping row below the title. ShowInVitrine applies to Gold/Jewelry only; molten gold, coin, and currency cards retain their own metadata. Keep stock quantities, operations and desktop table unchanged. See .matemcp/skills/inventory-directory-ux/SKILL.md and scripts/tests/inventory-mobile-commerce-meta.test.mjs.
## Mobile settlement autocomplete popup positioning (2026-11-05)
- In GoldEx native responsive dialogs, MudAutocomplete suggestion menus may lack the expected marker-to-control relationship. Shared placeDialogPopovers in Client.Components/wwwroot/js/responsive-dialog.js now falls back to the focused, visible autocomplete for a single open popup and clamps positioning to the visual viewport while the keyboard is open. Preserve dialog-local MudPopoverProvider, clip/scroll boundaries and unrelated popover behavior. Regression: scripts/tests/responsive-dialog-popover-bounds.test.mjs.
## Settlement cash account autocomplete correction after mobile/desktop screenshots (2026-11-05)
- CoinItemEditor provides the working MudSelect/MudAutocomplete reference; its customer search uses Text, SearchFunc, DebounceInterval=0 and ShowProgressIndicator=false. Align PaymentEditor InternalCash account field with this pattern while retaining OpenOnFocus and the already selected-account search behavior.
- The portal dropdown could remain at MudBlazor's own coordinates even after CSS variables were set; desktop results appeared below the modal, while mobile results disappeared. In shared responsive-dialog.js, identify open list popovers and the active Select/Autocomplete rather than requiring a particular popovercontent-id/marker wrapper.
- Enforce fixed field-relative top, left, exact width, max-height and transform:none directly on matched open popup nodes with important inline styles, in addition to existing CSS variables. Reset modal-only inline popover positioning on deactivate since the provider remains mounted. Never change unrelated date-picker popovers.
- Regression tests: scripts/tests/responsive-dialog-popover-bounds.test.mjs and responsive-dialog-popovers.test.mjs; authenticated live mobile/desktop validation is still required before publishing.
## Cash settlement picker: in-flow list instead of MudPopover (2026-11-05, supersedes prior popup attempts)
- User mobile and desktop screenshots confirmed that multiple shared MudPopover positioning fixes did not work for the financial-account search. Do not claim a popup fix is verified by the JS geometry fixtures.
- PaymentEditor InternalCash now uses an immediate MudTextField and a filtered list of native option buttons anchored in the gex-editor-body scroll area. The result list is absolutely positioned relative to the cash-account-picker inside the native dialog, overlaying later fields without reserving layout height; it does not use a MudPopover portal. The cash-account-field-row gets a local stacking context so results cover following inputs.
- Keep selection mapped to Model.FinancialAccount (GetFinancialAccountTitleResponse object), support both pointerdown and click (touch and keyboard), initial/reselected account text, newly added account, and manual required-account validation before Submit. Cash-account filtering is case-insensitive.
- Restore shared responsive-dialog.js and its bounds tests from master (before 1.0.103 experiments) so CoinItemEditor and unrelated MudSelect/MudAutocomplete interactions do not inherit speculative positioning code.
- See PaymentEditor.razor[.cs/.css] and scripts/tests/payment-cash-inline-picker.test.mjs. The authenticated browser still needs visual verification after local run.

### Customer Comprehensive Report (#278, 2026-11-08)
- Independent customer dossier under Reporting.CustomerComprehensive plus its print route; preserve the original customer ledger report.
- Customer invoices and item/payment details come from IInvoiceRepository; authoritative balances come only from ITransactionRepository.GetCustomerTransactionsAsync.
- To retain opening balances when date-filtering, fetch history from the beginning through ToDate before filtering visible rows by FromDate. Do not add documentary payment/invoice amounts into account balances.
- Group commercial totals by InvoiceType and PriceUnitTitle, never mixing cash and gold units.
- CustomerComprehensiveDocument.razor is shared between screen and enterprise print pages (ReportPrintBase and report-print.js). The dedicated stylesheet lives in Server/wwwroot/css/reports.
- The incomplete local Dev molten-gold work is untouched; work was carried out on a clean origin/master worktree.


### Customer Comprehensive Compact Layout and Orientation (#280, 2026-11-08)
- CustomerComprehensiveDocument now has one compact overview with trade totals grouped by InvoiceType/PriceUnitTitle and balances from the ledger, with no meaningless transaction/payment counts. One invoice table contains multiple <tbody> groups (invoice heading row and item/adjustment rows); use repeated thead in print, never one table per invoice.
- Financial movements are one chronological table: ledger entries enriched with invoice payment metadata when the InvoicePaymentId matches; standalone invoice payments with no corresponding visible ledger entry may appear with explicit "unmatched" annotation and no invented debit/credit/balance. Do not count those amounts into official balances.
- The page exposes a lightweight native orientation selector (landscape default, portrait alternative); its query parameter is consumed by the report print route and passed to ReportPrintBase. Both directions use the existing A4 page definitions. Portrait must never clip columns.
- Razor nullable expressions for the customer's name must use explicit @(...), not implicit @object?.Property parsing, both in text and component attributes.
- The print base now supports opt-out ShowDetailHeading and ShowNotes, both true by default so all other reports are unaffected. The customer print uses Data=_report (non-ICollection) to avoid redundant row counts, and opts out of those additional headings/notes.
- Regression: run scripts/tests/customer-comprehensive-report.test.mjs, enterprise-report-print.test.mjs and full Node suite plus GoldEx.Server build. Keep dirty Dev worktree untouched.


### MCP customer financial reporting (Issue #284)
- GoldEx.Server/Mcp/GoldExMcpEngine.cs handles get_invoice_details, get_customer_balance and get_customer_statement within the enterprise server at its authenticated MCP HTTP endpoint.
- Never use N0 or low-precision rounding for decimal gold amounts in MCP responses. Use McpFinancialReportFormatting.Exact for stored values.
- For a date-filtered customer statement, fetch ledger history from inception through the inclusive end of the requested calendar day, then apply the start boundary in memory. This preserves historical running balances and correct opening balances, per unit.
- The statement defaults to 200 rows per page, with optional page and pageSize arguments and accurate total counts. Never silently hide rows or describe a partial page as the complete ledger.
- Keep existing MCP tool names/arguments backward compatible; pagination additions are optional. Do not mutate accounting entries to fix presentation bugs.


## Molten gold paper quick-entry UX (2026-11-09)
- MoltenGoldDesk supports two rate bases: 18K gram rate and 705-per-mesghal quote. Conversions must use MoltenGoldTradePricing.GramRate and the store's GramPerMesghal setting; switching the displayed unit preserves the effective gram rate.
- Default simple entry is 750 fineness. Actual fineness and commission are always-visible inputs, and money/physical delivery at creation is explicitly optional; trade creation must continue to book paper gold and cash independently.
- Purchase defaults to zero commission, sale defaults to the store's molten-gold commission. Changing side resets commission to the applicable default, not the other side's setting.
- Account summary must match PriceUnit.Id against configured GoldPriceUnitId and PriceUnitId. Never infer a second customer unit by substring/title or substitute a mesghal balance for money.
- Unsettled includes any remaining payment or gold weight; backend and frontend must agree on those predicates. Preserve idempotent operations and transaction-based accounting.
- See src/App/Client/GoldEx.Client/Pages/Invoices/MoltenGoldDesk.razor[.cs/.css] and scripts/tests/molten-gold-fast-entry.test.mjs.


## Molten gold desk UX refinement (2026-11-09; overrides the 18K/mesghal UX note)
- The quick trade form accepts the 18K gram price ONLY. No gram/mesghal selector in the UI; submit MoltenGoldRateBasis.Gram. Preserve the underlying DTO's ability to represent historical mesghal records; do not alter existing trades or accounting logic.
- Initial settings loading must NOT replace the whole page with an alert. Always show purchase/sale switch and entry controls (disabled until settings resolve); the ledger shows a 5-row table-shaped MudSkeleton during settings or history loading. Retry only on actual load failure.
- Show the last refreshed rate timestamp next to the 'ثبت معامله جدید' card title, not as an input-row widget.
- Keep both advanced groups mounted in the DOM, reveal them using .desk-expand grid-template-rows/opacity/transform transitions, set aria-hidden/inert while collapsed, and respect prefers-reduced-motion.
- Focused tests: scripts/tests/molten-gold-fast-entry.test.mjs. The locally running Debug server must be rebuilt/restarted for Razor changes.
## Mobile invoice and molten desk layout (2026-11-12)
- InvoicesList uses MudMenu for 'فاکتور جدید' while CustomersList uses MudButton. Below 960px, remove the MudMenu wrapper's padding (not the inner .mud-button-root padding) to avoid a doubled left gap. Preserve the desktop margin-inline-end override.
- MoltenGoldDesk trade direction labels are 'می‌خرم'/'می‌فروشم' and the submit text is 'ثبت معامله' in either direction. Keep InvoiceType and accounting semantics unchanged.
- The optional immediate settlement toggle needs border-box width, min-width:0 on grid/flex parents, and wrapping or shrinkable text to fit narrow mobile viewports. Run scripts/tests/mobile-goldex-trade-ux.test.mjs.

### Invoice coin edits and existing balances (2026-11-16)
- InvoiceCoinItem.Update must recalculate ItemRawAmount, ItemProfitAmount and ItemFinalAmount whenever unit price, quantity or profit changes; use the same validation/calculation logic as creation.
- InvoiceService.UpdateAsync already calls SyncCoinItemsAsync and ReplaceTransactionsForInvoiceAsync inside a database transaction. Do not bypass that flow for ledger corrections.
- Existing persisted coin items affected by the former bug are not auto-corrected by a code deployment alone: re-save the affected invoice after deployment to recalculate its coin amounts and replace its associated accounting entries. Verify invoice total, unpaid balance and customer statement afterward.
- Regression coverage: src/Tests/GoldEx.Tests.Server/Domain/InvoiceCoinItemTests.cs.

### Enterprise store dashboard (2026-11-16)
- `/dashboard` uses separate Overview, Sales and Profit, Inventory, Customers and Market views. It shares `WorkspaceTabs` with the enterprise calculator and mounts only the selected panel's content. Period selection uses Material chips and unit selection uses an outlined `MudSelect`. Keep both separate from the shared tab strip.
- `DashboardAmountPair` aligns both amounts under one price-unit heading in settlements and customer balances. Follow GoldEx's customer convention: debtors (receivables) are red and creditors (payables) are green, while cash received is green and cash paid is red. Keep explicit labels and icons alongside color cues and use theme-aware dashboard styles.
- Dashboard text uses the standard GoldEx font stack from MudBlazor. Keep body text regular (400) and headings, values and controls medium (500); use size and spacing for hierarchy.
- `GET /api/dashboard/overview?days=7|30|90` returns active-store totals for the selected period and a preceding period of equal length. Dates use Tehran time. Group invoice amounts by price-unit ID, keep decimal precision, and never sum across units. Counts include all units; trade amounts apply to the chart's selected unit. The source is registered invoices, not paper gold trades or ledger postings.
- Overdue and due-today invoices are a current snapshot independent of the selected period. Compute the remaining amounts as the Invoice aggregate does and exclude settled and future invoices. Show the oldest unpaid due dates first; do not rank money and gold by raw amount. Internal account receipts and payments use the payment date and each payment's own price unit; this is not total store cash flow.
- Reuse the existing profit report (summary only), category sales, inventory overview and customer balances services for detail views. Report incomplete profit rows. Do not add amounts from different units or merge customers with the same name. Do not bypass tenant filters; the new server summary requires a resolved StoreContext, including when invoked during rendering.
- Dashboard repository tests cover separate units, periods, tenant isolation, settlement logic and empty results. Set `GOLDEX_DASHBOARD_TEST_SQL_SERVER=localhost` to also run the relational test against a disposable database created and dropped by the test.

### HTML invoice print preview (2026-11-18)

- The invoice list, editor, dashboard and molten-gold history all open the standalone HTML invoice print preview. The desktop and mobile invoice lists use the theme's blue info color for the printer icon and open the preview with the same-origin popup helper in app.js. The editor and the prompt shown after saving label the action «چاپ». The editor retains its save-first choice. A successful save returns the committed invoice ID in HTTP 201. A canceled print or failed save must never open the preview.
- GET /invoices/print/{id} requires an Administrator, Owner or authorized demo session, and reads the current store's invoice. The authenticated legacy viewer URL resolves the invoice number and type within that same store before redirecting. Demo users can print their read-only invoice and receive no public QR link.
- `InvoicePrintService.GetPrintDocumentAsync` reads the stored item values and aggregate totals. In a sale, used gold reduces the remaining amount. In a purchase, used gold is part of the invoice subtotal. The aggregate includes stone value separately from the product item final amount. Use the stored payment equivalent and the aggregate's remaining value for display, and avoid recalculating or updating accounting entries when printing.
- `invoice-print.v2.css` owns the standalone RTL sheet, local IRANSans, the mobile layout and landscape A5 pagination. Enlarge the toolbar and sheet together on wide screens and keep the decorative Cinzel wordmark in the screen background. Stack the label above the item amount in mobile cards to keep the amount and unit readable at narrow widths. The private preview's close action closes a browser-opened window and falls back to the invoice list when closing is unavailable. Print tables repeat headers across pages. `invoice-print.js` waits for fonts and images before opening the browser dialog for printing or saving as PDF.
- Private and QR previews display the active theme in the center of the toolbar, with side arrows and horizontal touch gestures on the sheet. `InvoicePrintDesignPicker` renders the centered color swatches. `invoice-style-picker.js` validates and restores only the saved design and color identifiers from the browser's `goldex.invoicePrintStyle` key. Keep all preview controls out of the printed document and respect reduced-motion preferences.
- Keep an item's description and its identifying details inline, allowing long descriptions to wrap. Show the recorded wage in the item row. Sales with no stored wage specification can use the stored calculated wage amount in invoice units. Use the report's two retail sale clauses with distinct recorded profit and VAT percentages.
- Keep the full-color preview on screen and use the `@media print` overrides for a pale letterhead, light table headers and outlined balance panel. Show the store logo, name, phone and address in the brand area, then the counterparty and invoice metadata in the unboxed strip below. Pin the print contact line near the bottom of the letterhead, with a small inset, and let the header grow for long content. The supplied Fani typography is exported from its PSD as a static wordmark for the matching store name, with the configured name as accessible text. Other store names continue to use the bundled Nastaliq text face. The counterparty is the buyer in sales and the seller in purchases. Keep the invoice document content identical on private and protected QR previews.
- Zarnegar uses the same two layered `assets/invoices/goldex-engraving.webp` images in screen and print, with the second rotated 180 degrees. Fix the artwork to the printable A5 area in print so both sides repeat on each page. Scope `print-color-adjust: exact` to the monochrome artwork so it survives disabled background graphics. Use compact party cards and place payments and the footer beside the financial summary to use the width of landscape A5.
- The HTML invoice QR points to `/invoices/shared/{token}`. Create the protected token only after the private preview's authorized tenant lookup, and bind it to the store and invoice IDs. The anonymous route resolves that active store by ID, keeps the invoice query tenant-filtered, and returns the same invoice document (including customer phone, address, code, payment references and balances). Possession of the QR link grants access to these fields. In both previews, put any payment reference in parentheses immediately after the payment method. The public document is read-only, no-store, no-index and no-referrer. Links use the persisted application data-protection keys so a printed code can survive an application restart.
- Share the wide-screen and A5 print geometry. The print choice applies color or low-ink grayscale styling to the print job only, leaving table pagination intact. Keep the invoice type and number together in the badge by the QR. Stack the invoice dates and the 18K gold rate vertically against the counterparty divider in the strip below. Use the first valid rate from the displayed product items, ordered by creation time and ID, falling back to the first valid received-gold rate. Apply the stored invoice-to-base `ExchangeRate` for non-Toman invoices and convert a Rial base to Toman. If the historical conversion cannot be determined, omit the rate instead of using today's market price.
- In HTML invoice printing, format gram and mesghal weights and amounts to at most three decimal places and Toman/Rial amounts without decimals. Keep summary values in a shared vertical column and preserve the original accounting values.
- In both HTML previews, show the customer's previous ledger balance by native unit after the final invoice amount, with visible space between the unit and debit or credit status. Use the cutoff based on the invoice date and creation time, with debit positive and credit negative. Use the invoice's stored `UnpaidAmountExchangeRate` when a distinct secondary unit is selected. Show converted amounts for balances and payments in parentheses alongside their primary amounts, keeping each number and unit together. Use a narrow, non-wrapping settlement date column to leave room for the payment method.
- Anchor the invoice closing block to the bottom of a single A5 sheet and keep it in the document flow for multipage printing. Keep settlement and totals panels side by side on wide screens and in print regardless of the payment row count, and allow long payment tables to paginate. Align each item subtotal badge under the amount column with its label next to it, show settlement totals under their own amount column, and put signatures below the balance. The main purchase items subtotal excludes used-gold rows, which have their own subtotal. Keep settlement direction totals separate and use the invoice unit. Table footers print once at the end of the relevant table. Put retail sale terms immediately below the item tables and keep the longer consignment terms alongside the totals. Print the share QR at 24 mm with a four-module quiet zone, using the smallest symbol for the protected URL with at least low error correction.
- Use `InvoiceReport_default.repx` and the checked-in store variants as the reference for conditional footer content. Retail gold sales show sales conditions, wholesale sales show consignment terms, and purchases show purchaser/seller signature labels. Resolve retailer names from store settings and do not hard-code another store's name or contact details.

- Printed legacy /api/invoices/{id}/download-pdf URLs are public capability links keyed by the exact invoice GUID. Resolve only that invoice's store, require an active non-demo store, then redirect to the normal protected customer preview. Keep this redirect rate-limited and no-store. All document data is loaded again under the store in the protected token, using the same complete document as new QR links. Keep legacy invoice-number URLs authenticated and tenant-scoped.
- Existing .repx files are archived in source and existing deployment storage. Store creation, slug changes, deletion and startup leave them intact. The enterprise image uses browser-hosted font assets and excludes the archived templates and former system fonts. Both server dependency graphs and the enterprise browser bundle are free of the old reporting engine.

### Invoice directory search performance (2026-11-19)

- Query the ordered invoice IDs for the requested page once, then load totals and presentation data by those IDs. EF Core split queries otherwise repeat the customer/product text predicate for each invoice collection and load unrelated product details. Keep the tenant filter, substring search, payment and date filters, and existing aggregate/mapping semantics. The page ID order is authoritative and uses invoice ID as the final tie-breaker.
- Only the latest `InvoicesList` request may commit the rows, loading/error state, or URL changes after the previous request is canceled.

### Payment voucher editor (2026-11-21)

- The payment voucher list and Quick Create use the same `PaymentVouchers/Components/Editor` through `ResponsiveDialogService`. Keep the amount or weight next to the payment unit, show the exchange rate only for a non-default unit, and use `EditorDialogFrame` for the fixed actions.
- Match the other financial forms with MudBlazor's dense outlined fields and a single-line description. Align the adjacent add buttons to the fields and preserve a 44px touch target on phones.
- The payment unit filters both account lists and the selected customer filters the optional destination account. Clear both selected accounts and the exchange rate when the unit changes, and clear the destination account when the customer changes. Preserve loaded selections on initial edit and when refreshing the lists after adding an account.

### Shared read-only demo
See docs/ai/DEMO.md for the enterprise demo registration, exact store and hostname isolation, explicit read endpoint policy, and activation checklist. Never use a real store or enable demo before verification.

## Enterprise invoice print ledger balances (2026-11-29)
- Keep invoice-only remaining and customer ledger balances separate. Both previews show native-unit previous and final balances from GetInvoiceCustomerBalancesAsync: prior unrelated entries plus linked invoice/payment/transfer entries for final; previous excludes linked entries, including backdated settlements. Do not convert independent ledger balances using an invoice exchange rate.
- Protected QR copies must query and render the same complete invoice document as the private print. Preserve token verification, active non-demo store checks, tenant filters, rate limiting and no-store/no-referrer/no-index behavior. Regression coverage: InvoicePrintTester (InMemory and disposable SQL Server LocalDB).
- Invoice print UX: keep two compact balance rows (invoice, previous) and one final customer balance box inside the existing invoice-summary dl. Never use invoice-panel-label for balances; it is absolutely positioned for payments. Use the same debtor/creditor wording for all three balances; normalize invoice-only direction for purchase versus sale and derive the other directions from signed ledger balances. Use inline-flex with .9em column gap for amounts/status, final dt inherits box foreground, keep final title and value in separate grid columns. Show each nonzero native-unit balance separately; show full settlement only when all final balances are zero. Keep both invoice documents identical; the shared toolbar alone omits the private navigation action. Standalone print CSS is invoice-print.v2.css; change the versioned URL when updating it because production caches static files for 24 hours. Regression: scripts/tests/invoice-print-balance-layout.test.mjs and real Chrome fixture geometry/foreground checks.

## Vitrine management and collections (2026-11-30)
- See .matemcp/skills/vitrine-management/SKILL.md for tenant-scoped collections, dashboard and public storefront invariants.

## Enterprise control radius standard (2026-12-01)
- The user approved a less pill-shaped enterprise UI, superseding the old customer-directory and invoice full-pill control rules. Enterprise app.css defines --gex-control-radius: 12px and --gex-icon-control-radius: 10px. Apply these tokens to ordinary form outlines, text buttons, action buttons and their matching skeletons. Preserve existing grouped/segmented geometry, cards, dialogs, Liquid Dock, FABs, avatars, chips and status badges. Do not use the shared MudTheme layout radius as the control token: Mini shares that theme and must retain its existing shape. The public storefront does not load enterprise app.css. Keep this as a UI-only change; do not modify release history.

- MudBlazor draws the outlined field using .mud-input.mud-input-outlined .mud-input-outlined-border (three classes). Enterprise app.css precedes MudBlazor, so use the body-prefixed full selector or equivalent higher specificity; styling the outer .mud-input alone does not change the visible outline. Verify computed fieldset radius in a browser, not just stylesheet contents.

## Shared control radius and follow-up polish (2026-12-01)
- The user extended the approved 12px/10px control radius to GoldEx Mini. The shared appearance.css now owns the tokens and full outlined fieldset selector; both hosts already load it. Keep the MudTheme surface radius unchanged and preserve dock, FAB, chip and print geometry. The prior enterprise-only scope is superseded.
- Both server entrypoints pin System.Data.SqlClient 4.8.6 to override the vulnerable 4.4.0 transitive dependency of AspNetCore.DataProtection.SqlServer 1.0.2. Preserve key storage behavior; do not suppress NU1902/NU1903.
- Customer comprehensive report shares the customer report grid. Print theme engraved keeps its persisted ID and is displayed as GoldEx.
 - Mini AddIdentity must use IdentitySchemaVersions.Version3 like Enterprise because the shared GoldExDbContext migration snapshot includes the v3 passkey model. Do not silence PendingModelChangesWarning to fix Mini startup.

## Mini route choreography (2026-12-01)
- Mini keeps its existing destination-keyed .mini-route-content and stable segmented rail, dock and FAB. mini-workspace.css mirrors Enterprise page/section reveal keyframes, 320–400ms easing, bounded 35–140ms grid stagger and 45–125ms surface stagger; no per-value JS animation or form remounts. Scope motion to route content, use backwards fill (no persistent transform), respect reduced motion and keep popovers/dialog portals out of card motion. Use fingerprinted mini-workspace.css from App.razor.

- Mini desktop quick-invoice FAB is a joined native split button, not MudButtonGroup/MudTooltip. Use one background/shadow on the parent, native button children with square inner corners, and an accessible list button with a CSS tooltip positioned above via inset-block-end. The prior MudButtonGroup-specific overrides failed visually. Leave the mobile speed dial and other buttons unchanged.

## Paper molten gold cancellation (2026-12-06, #291)
- Permit agreement and payment events only for paper trade cancellation; physical trades retain agreement-only restriction. Reverse the complete trade-linked journal in the existing serializable cancellation transaction, preserve history, keep delivery/transfer/gold settlement blocked, and expose an explicit cancellation confirmation in the details dialog. Regression: MoltenGoldDeskSqlTester covers partial and full cash payment, both directions and repeat cancellation.

## Independent molten gold receipt (#293)
- The authenticated server-rendered receipt route uses tenant-filtered trade state and existing ledger calculations, not a fabricated invoice. Keep print read-only, no shared QR, no access to cancelled or other-store trades. Reuse invoice popup, print controls and Persian formatting, with independent A4 print CSS. The displayed balances are trade-specific, never labelled as overall customer balances; normalized gold and original weight remain separate.

- Molten gold receipt balances (#293): calculate previous (pre-agreement, excluding linked entries), after document (previous plus all linked entries), and final (all posted customer entries at print time) from the same signed ledger snapshot per price unit. Include reversals as signed entries. Format 0 decimals for TMN/IRR, 3 for gold weight and 2 for other currencies by UnitType; never round stored balances.

- Molten gold receipts (#295) reuse invoice-print.v2.css, the invoice theme/color picker and letterhead, with portrait A5 overrides. Public receipt links use a distinct persisted Data Protection purpose, bind store and trade IDs, resolve the active store before tenant-filtered receipt reads, reject cancelled/missing/demo documents, and use the same uncached live account snapshot as private print. Public receipt route stays under the existing shared invoice prefix; no raw GUID lookup. Anyone possessing the QR can read that receipt and its current customer balances.

### GoldEx Mini tool inputs
- Start assay batch and DCA with one blank row; additions are blank. Keep genuine live rates and explicit calculation conventions, never use fictional price/weight samples as actual inputs. Show units once (adornment), omit redundant item-title fields, and keep standard coin specs internal. Incomplete data must not be presented or saved as a completed calculation.

### GoldEx Mini Pro access
- Free: gold calculator, price board, currency conversion. Pro: trade-in, coin bubble, assay, DCA, reverse calculator, invoices and history. Pro is authorized by the existing Karats or Administrators role, not merely login. Use MiniProAccess for both routes and local stores; preserve stored invoices on logout. Show locked destinations and minimal login with an official website link; do not treat a client-side role as a tamper-proof offline license or automate trial grants.

- Molten gold desk (#298): below 960px render native mobile trade cards and matching card skeletons using the same FilteredRows/page and existing receipt/detail/cancel actions; keep the desktop table and shared filters/pagination unchanged. Mobile cards display gram amounts to 3 decimals and Toman with grouping and no decimals; never alter ledger values.

- Molten gold mobile tabs (#298): use native scoped section roots for entry, customer account summary and ledger; never put the responsive hide class only on a MudPaper component, since the isolated selector does not reach its rendered root. At <=1199px show only the selected tab, keep the selected customer's balance with entry, and flatten the desktop side wrapper to avoid empty grid rows. Ledger header uses 12px spacing and ledger sections 16px on card view.
### Isolated enterprise trials

See docs/ai/DEMO.md for the trial registration, tenant ownership and retention contract. Private workspaces use the reserved trial-{userId:N} slug, are provisioned with system definitions only, and must never copy shared demo business data. Keep the Demo role and explicit DemoRead/DemoWrite allowlists. Serialize trial writes and lifecycle mutations by registration via DemoTrialLock, verify tracked tenant ownership through TrialWriteGuard, and never use the ordinary store delete path for trial workspaces. Converted stores are no longer disposable. Test against an isolated SQL database before deploying.

### Optional store modules (#301)
StoreModuleAccess is the server-side authority for SmartTray, Ai and Vitrine; use per-store flags, never infer entitlements from roles alone. Existing ordinary stores are grandfathered by migration; new stores and demo/trial stores start disabled. Trial conversion preserves disabled flags. Public vitrine resolution and SEO must reject disabled stores. MCP/PAT/OAuth credentials are bound to their issuing store and disabled modules must not authenticate. Scope SmartTray SignalR to the active store group.

## Historical gold cost and weighted-profit reporting (#303–#306)
- A received intact trade-in is a distinct acquisition even on a sale invoice. Preserve its product/barcode on unchanged edits; do not remove or revalue a source used by later movements. Use the original historical carrying cost for COGS and allocate by physical weight. Keep the actual inventory ledger of the acquisition.
- Weighted profit uses each document's saved historical rate, in 750-equivalent grams, with allocated discounts and without tax. Never substitute live prices or add the hidden purity deduction again. Keep unsupported or ambiguous data outside valid totals and show coverage. Dashboard trend uses the same report rows.
- Historical snapshots added in the two December 11 migrations are nullable; do not backfill or rewrite legacy accounting documents. See .matemcp/skills/weighted-gold-profit/SKILL.md for verification and edge-case conventions.

- For molten gold (#308), all decimal numeric inputs follow the shared calculator pattern: Immediate=false, DebounceInterval=1, G29 for weight/fineness, LTR input. Keep fineness/commission visible; calculation details and simultaneous settlement use the animated desk-expand disclosure and respect reduced motion. Quick stock cost is total historical purchase cost expressed in 18K grams, not physical weight.

### Settings workspace polish (#313)
- Search bars in SettingsList, FinancialAccounts, Stores, SmsLogs and PriceSettings stay sticky at the shared shell offset; use opaque themed backgrounds and avoid scroll-clipping ancestors.
- SettingsPager uses bounded numbered navigation with first/last, adjacent pages, ellipses and previous/next. Preserve server-side MudTable pagination and existing filters/CRUD; variable-height settings rows do not require virtualization.
- CategoryAttributesDialog keeps selected options in an animated, inert-when-collapsed region under each attribute, preserving the original model and save flow. PriceUnits uses compact star actions with active/default/busy guards. PriceSettings places its scope selector at the far inline end of the desktop heading.
- Source regression: node --test scripts/tests/settings-ux-polish.test.mjs. Browser geometry checks are separate.

## Inventory vitrine actions and search (2026-12-13)
- Resolve current-store entitlements before InventoryDirectory starts its cancellable inventory requests, and keep the VitrineEnabled gate. The vitrine picker searches all available Gold/Jewelry, including already published items; show publication status rather than silently excluding published items. See .matemcp/skills/inventory-directory-ux/SKILL.md and scripts/tests/vitrine-inventory-regression.test.mjs.

### Store backup safety
- Keep shared SQL BAK routes retired. Review [.matemcp/skills/store-backup-safety/SKILL.md](.matemcp/skills/store-backup-safety/SKILL.md) before modifying backup or restore functionality.

## Boutique v2 public storefront redesign (2026-12-14)
- The public storefront now uses the image-first `boutique-v2` shell. This explicitly replaces the older collection-only redesign restriction for the public website; enterprise management remains unchanged. Header/category navigation, home discovery paths, responsive catalog, collection directory/detail, product detail, about/contact, not-found and footer are one design system. Keep per-store theme variables and SSR, custom-domain/slug routes and existing public service tenant scope.
- The catalog uses a sticky desktop filter rail with three product columns and an accessible mobile filter drawer, sharing one filter render fragment and addressable query links and two automatic load-more batches before a manual link; search and filter state remain server-based. Favorites remain browser-local, keyed by store slug, with up to 100 GUIDs; the server filters only the tenant's public catalog. Product recommendations exclude the current product and use available items in its category. Never invent ratings, return terms or shipping guarantees.
- Home uses the configured store background, with Fani editorial asset fallback for the default storefront; other stores use their own published media. Do not commit downloaded preview uploads. Missing media shows a neutral placeholder. Keep inquiry, not checkout, as primary action.
- Verify with node UI tests, server build and browser on an isolated development DB. Preview on 127.0.0.1:5124 uses the existing separate preview database, with notification/rate/cleanup hosted services disabled in the preview binary only (no tracked startup changes). Public Fani images are local ignored preview uploads.
## Public storefront collection banners
The homepage and collection directory render collection previews as full-width, single-column editorial banners using the shared VitrineCollectionHero component with Href, not product-style cards. In the Boutique v2 shell, use the store primary-color panel with a gradient from the cover image; alternate sides on desktop, stack photo above copy on mobile. Keep the detail hero (without Href) separate in styling, and preserve canonical URLs, sitemap, and tenant scoping.
## Boutique mobile discovery controls
Header search uses a native modal dialog with a dimmed backdrop at all viewport sizes. Mobile category navigation is an anchored animated disclosure immediately below its trigger, not a modal. Preserve public query links. The catalog keeps search and filter icon in one row, with a count badge and a custom animated sort disclosure using SSR links; sort on the right and view controls on the left. Product cards omit the remaining-price note but retain partial-sale status and the existing estimated price.
## Product detail focus layout
Public product detail keeps one visible price, one availability indicator, and a single compact weight/fineness/wage row. Optional attributes, stones, description and price basis are disclosed in accessible details sections. The primary inquiry and price share one themed responsive purchase panel immediately after the key specifications, inline in normal document flow on both desktop and mobile. Do not restore a fixed purchase bar or move it via JavaScript. Sold-out catalog badges use red with white text in grid and list views. Keep one price and one inquiry in the markup; use the store theme colors with restrained warm accents. Keep partial-sale weight and price semantics, SEO metadata and tenant scoping. Gallery uses contained images, thumbnails, previous/next controls, touch swipe, zoom and share.

## Vitrine asset cache invalidation
Public storefront CSS and JavaScript must use the ASP.NET Core static asset collection (Assets with the logical paths assets/vitrine/css/vitrine.css and assets/vitrine/js/vitrine.js) with MapStaticAssets, not release-note versions or fixed query strings. CDN/browser caches can retain previous CSS even when a Docker deployment succeeds. Verify the rendered fingerprinted URLs and HTTP responses in local and production storefront HTML; keep release notes independent of asset changes.

## Public storefront category image mapping
Homepage category backgrounds use normalized Persian category titles rather than database GUIDs, because categories differ by store. Bangles and anklets use shared bangles.webp and anklets.webp inside wwwroot/assets/vitrine/images/categories. For other categories, preserve the storefront per-product fallback. Source images are supplied by the owner; do not alter product/category rows or tenant data.

## Vitrine store background images

- Public vitrine store backgrounds use `/api/vitrine/media/stores/{id}/background/{extension}` for standard local uploads. The server produces an orientation-correct, white-backed JPEG up to 1600 pixels on its longest side and caches it using the source file's timestamp and length. Original uploads remain unchanged. Nonstandard URLs and unsupported images retain the original URL.
- The public example at fanijewellery.ir served a 4000 × 2252 JPEG of about 2.7 MB. Mobile decoding was a suspected cause of the reported iPhone issue. Verify on a physical iPhone after deployment.

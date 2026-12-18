# GoldEx - Smart Jewelry Store Management System

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-blueviolet)](https://dotnet.microsoft.com/en-us/platform/get-started/get-10-sdk)
[![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-brightgreen)](https://dotnet.microsoft.com/en-us/apps/aspnet/web-apps/blazor)
[![UI Library: MudBlazor](https://img.shields.io/badge/UI-MudBlazor--9.5-blue)](https://mudblazor.com/)
[![Architecture: DDD](https://img.shields.io/badge/Architecture-DDD-orange)](https://en.wikipedia.org/wiki/Domain-driven_design)

GoldEx manages inventory, invoices, customer balances and accounting for jewelry stores. It is built on .NET 10 and Blazor with MudBlazor and a native navigation shell.

> [!NOTE]
> This project is currently under active development. Features and functionality are subject to change.

---

## Applications in the Solution

The GoldEx solution contains **two distinct applications** designed to cover different operational requirements:

### 1. GoldEx (Main Enterprise Web App)
The enterprise app supports inventory, pricing, invoicing across currency and gold units, double-entry accounting and reporting. Its workspace uses interactive Blazor WebAssembly. Public storefronts render on the server.

### 2. GoldEx Mini (Offline Sales & Calculation App)
Mini provides calculators and a quick invoice workspace. After the app is cached, calculator tools can run offline. First load, sign-in and fresh market rates use the network. Invoices are available in the signed-in workspace, and the store profile, invoice basket and invoice archive are stored in the current browser.

---

## Key Features & Capabilities

### 1. Real-Time Rate & Pricing Engine
* **Live Market Monitoring:** View real-time online rates for various gold types (cast gold, 18K, 24K), precious metals (platinum, palladium), coins (Emami, Bahar Azadi, half, quarter, gram coins), silver, and common currencies.
* **Configure Providers:** Support for connecting to multiple pricing sources and setting provider priority to ensure accurate market valuations.

### 2. Advanced Computational Engine
* **Multi-Purpose Calculations:** Automated price calculations for cast gold, jewelry items, gemstones, and scrap/used gold using precise industry-standard formulas.
* **Reverse Gold Calculator:** Instantly calculate how much gold (in grams) can be purchased for a specific fiat budget based on the live market rate.
* **Instant Scanning & Pricing:** Scan barcodes using a smartphone camera or barcode scanner to instantly display item details, weights, and current prices.
* **Showcase Search:** Quickly retrieve and display the latest prices of all items in the showcase or inventory in one place.

### 3. Inventory & Stock Management
* **Supply Chain Control:** Manage stock inflow and outflow via purchase and sales invoices (supporting retail and wholesale).
* **Melting Operations:** Record cast gold from melting processes and accurately track gold loss/shrinkage after assay evaluation.
* **Item Barcoding:** Print custom barcodes and dedicated item codes for precise automated inventory tracking.

### 4. Smart Invoices & Customer Management
* **Invoice and Settlement Units:** Issue invoices in supported currencies or gold-weight units and record settlements in supported units.
* **HTML Invoice Printing:** Choose a layout and color in the print preview and print or save a PDF from the browser. Customer QR copies hide sensitive details.
* **Account Statement Tracking:** Automatic calculation and display of customer balances (both gold weight and fiat currency) on invoices, with comprehensive ledger histories.
* **Flexible Settlement:** Record invoice settlements using multiple methods (checks, transfers, cash, or various gold trade-ins).

### 5. Automated Gold Accounting
* **Zero Manual Journals:** Fully automated, compliant double-entry gold accounting. The system automatically creates transactions, ledger accounts, and reports behind the scenes.
* **Multiple Cashboxes:** Maintain distinct cashboxes for Rial, foreign currencies, and physical gold weights to track store funds accurately.

### 6. GoldEx Mini (Offline-First Features)
* **Offline Calculations:** Instant calculations for cast gold and used gold purchases (with workmanship deductions) without an internet connection.
* **Local Invoice Management:** Maintain an invoice basket (add, edit, or delete items) and issue invoices instantly.
* **Standard A5 Printing:** Print optimized, professional A5 landscape invoices containing daily rates, workmanship, and final calculations.
* **Device History:** Retrieve and reprint the local history of invoices archived directly inside the device's storage.

---

## Technical Stack

* **Framework:** .NET 10.0 (ASP.NET Core & Blazor WebAssembly)
* **UI Library:** MudBlazor 9.5.0 (Material Design for Blazor)
* **Architecture:** Domain-Driven Design (DDD), Clean Architecture
* **ORM & Database:** Entity Framework Core 10.0 with Microsoft SQL Server
* **Offline Storage:** LocalStorage (for GoldEx Mini's offline state and invoice archives)
* **Logging:** Serilog with Microsoft SQL Server sink and a built-in Serilog.UI admin dashboard
* **Reporting:** Blazor reports and browser-native invoice printing
* **Barcode & Scanning:** ZXingBlazor for scanning and Net.Codecrete.QrCodeGenerator for barcode generation
* **Rich Text Editing:** TinyMCE (via TinyMCE.Blazor)
* **Object Mapping:** Mapster
* **Monitoring:** ASP.NET Core Health Checks (SQL Server, URI, and UI Dashboard)
* **Deployment:** Docker support with Linux container integration

---

## Getting started

Use the .NET 10 SDK and a development SQL Server configured as `ConnectionStrings:GoldEx`. Each host applies database migrations on startup. Local commands and launch settings are in [Development tools](docs/ai/TOOLS.md).

The [architecture guide](docs/ai/ARCHITECTURE.md) covers rendering, store isolation and invoice printing. The [deployment guide](docs/ai/DEPLOYMENT.md) covers Docker image publishing and the GitHub rollout. Contributors and coding agents follow [AGENTS.md](AGENTS.md).

## Solution Project Structure

The main projects are listed in [GoldEx.sln](GoldEx.sln). The MCP tests live in their own project under `src/Tests`.

```
src/
├── App/
│   ├── Server/
│   │   ├── GoldEx.Server/               # ASP.NET Core Web API host, endpoints, & Docker support
│   │   ├── GoldEx.Server.Application/   # Application use cases, business logic, & background services
│   │   ├── GoldEx.Server.Domain/        # Core business domain models, entities, events, & rules
│   │   └── GoldEx.Server.Infrastructure/# Data access (EF Core), external integrations, & security
│   ├── Client/
│   │   ├── GoldEx.Client/               # Main Blazor WASM client entry, routing, & service worker
│   │   ├── GoldEx.Client.Abstractions/  # Client interface contracts and ViewModels
│   │   ├── GoldEx.Client.Components/    # Reusable Blazor UI components built with MudBlazor
│   │   └── GoldEx.Client.Services/      # API communication, HTTP clients, & state services
│   └── Shared/
│       └── GoldEx.Shared/               # DTOs, common models, validation, & shared utilities
├── Calculator/ (GoldEx Mini)
│   ├── Server/
│   │   └── GoldEx.Calculator.Server/    # Minimal backend host for the Calculator app
│   ├── Client/
│   │   └── GoldEx.Calculator.Client/    # Blazor WASM client for the offline GoldEx Mini app
│   └── Shared/
│       └── GoldEx.Calculator.Shared/    # Common models & DTOs specific to the Calculator app
├── Sdk/
│   ├── GoldEx.Sdk.Client/               # Client-side SDK wrapper for communicating with GoldEx API
│   ├── GoldEx.Sdk.Common/               # Shared SDK contracts, utilities, & configurations
│   └── GoldEx.Sdk.Server/               # Server-side SDK integration libraries
└── Tests/
    ├── GoldEx.Tests.Server/             # Server unit and integration tests
    └── GoldEx.Mcp.Tests/                # MCP integration and contract tests
```

---

## Architectural Design & Layer Management

GoldEx is designed using **Clean Architecture** and **Domain-Driven Design (DDD)** principles. The dependency flow is strictly unidirectional, pointing inwards toward the Core Domain. This decouples the core business logic from database systems, web frameworks, and external services, ensuring high maintainability and testability.

```mermaid
graph TD
    Server["GoldEx.Server (Presentation)"] --> Application["GoldEx.Server.Application"]
    Application --> Infrastructure["GoldEx.Server.Infrastructure"]
    Infrastructure --> Domain["GoldEx.Server.Domain (Core)"]
    
    style Domain fill:#f9f,stroke:#333,stroke-width:2px
```

### 1. Core Domain Layer (`GoldEx.Server.Domain`)
* **Role:** The heart of the application, capturing the core business rules and concepts of the jewelry industry.
* **Key Components:**
  * **Aggregates & Entities:** Business objects with identity and lifecycle boundaries (e.g., `InvoiceAggregate`, `ProductAggregate`, `CustomerAggregate`, `TransactionAggregate`).
  * **Value Objects:** Description concepts without unique identities (e.g., gold weights, price units, monetary amounts).
  * **Domain Events:** Side-effects and events triggered by state changes.
  * **Abstractions:** Repository interfaces (e.g., `ICustomerRepository`), database transactions, and specifications defining database queries.
* **Dependencies:** Shared contracts and SDK abstractions support the domain. EF Core, SQL Server and UI code stay in their owning layers.

### 2. Application Layer (`GoldEx.Server.Application`)
* **Role:** Orchestrates the flow of data and execution of business use cases.
* **Key Components:**
  * **Application Services:** Orchestrates business operations and validation flow.
  * **Validators:** Data validation logic (utilizing FluentValidation/custom validators).
  * **Background Services:** Asynchronous operations, such as background pricing synchronization engines.
  * **Seeders & Utilities:** System bootstrap tasks and general data format helper utilities.
* **Dependencies:** The project references Infrastructure and uses repository abstractions for data access.

### 3. Infrastructure Layer (`GoldEx.Server.Infrastructure`)
* **Role:** Implements data access, repository abstractions and external integrations.
* **Key Components:**
  * **Data Access (`GoldExDbContext`):** Entity Framework Core configurations and entity state persistence mapping.
  * **Concrete Repositories:** Physical data access implementation of repositories mapping queries to SQL Server.
  * **Specifications Execution:** Combines and compiles domain specifications into optimized LINQ-to-Entities database queries.
  * **External Services:** SMS gateway integrations and currency/gold rate API adapters.
* **Management:** Contains references to external libraries, packages (like Serilog, EF Core), and configuration bindings. It acts as the pipeline supplying technical solutions to the domain's abstract requirements.

### 4. Presentation / API Layer (`GoldEx.Server`)
* **Role:** The Web API Host, serving as the entry point and presentation layer of the backend application.
* **Key Components:**
  * **Controllers:** Standard ASP.NET Core API endpoints handling incoming HTTP requests.
  * **Authentication:** Setup for ASP.NET Core Identity, Google Auth, 2FA, and passkeys.
  * **Dependency Injection:** Enterprise service registrations in `Extensions/ServiceCollectionExtensions.cs`.
  * **Hosting:** Docker/Linux target packaging, middleware configurations, and API documentation (Swagger/Swashbuckle).

---

## Contributing

Open an issue or pull request and follow the [development guide](docs/ai/DEVELOPMENT_GUIDE.md).

---

## License

This project is licensed under the [MIT License](LICENSE.txt).

---

## Contact

For any questions or inquiries, please contact:

**Masoud Khodadadi**  
Email: masoud.xpress@gmail.com  
GitHub: [urmiaking](https://github.com/urmiaking)

## Development runtime

GoldEx and GoldEx Mini use .NET 11. Use the current stable .NET 11 SDK (11.0.101 or later patch in the same feature band). Both deployment images pin the Microsoft SDK 11.0.101 and ASP.NET Runtime 11.0.1 on Ubuntu 26.04 (Resolute). Use the repository-relative solution for the supported application, library and test build.

See docs/ai/DOTNET11_UPGRADE.md for dependencies, numeric-input behavior, and verification.

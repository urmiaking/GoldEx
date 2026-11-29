# GoldEx Enterprise Reporting UX

## Report page routing
- `Pages/Reporting/Index.razor` and the 14 `Pages/Reporting/Pages/Reports/*.razor` use the shared AppBar breadcrumb; do not reintroduce page-local `MudBreadcrumbs`. Their `MudContainer` carries `gex-report-page` for scoped legacy-report styling in `appearance.css`.
- Legacy report tables (13 report views) retain existing report DTOs, sorting, actions and printing. They have neutral `Elevation=0` and common lighter typography/spacing. This is transitional; their full per-report mobile card migrations are not yet complete. Never confuse a cosmetic table restyle with a replacement.

## Shared report filter
- `Components/ReportFiltersBase.razor[.css]` owns the header/filter grid, 1 date range picker (RTL leading calendar icon, `gex-filter-date-range`), responsive desktop/mobile apply action and existing `EditForm`/DataAnnotations validation. Report-specific `Filters/*.razor` supply their own MudItem fields via `ChildContent`.
- `OnSubmit.InvokeAsync(Model)` must occur only on valid submit. Maintain original filter DTO and API business query; date start/end and print URL semantics remain unchanged.
- CSS typography defaults 400 for prose, 500 headings/controls, no heavy shadows.

## Customer balance report first full migration
- `Components/Views/CustomerBalanceReportView.razor[.cs|.css]` has a semantic desktop table and compact mobile customer cards with Blazor Virtualize (no paginator), name/payable/receivable/net sorting, source navigation, one shared print action.
- Its `CustomerBalanceReportSummary` still groups **all Items** by price unit; never base ledger totals on rendered virtual rows. Existing positive/negative sign formatting, names and ledger navigation are preserved.
- `Items` may be replaced as filters change: rebuild the sorted virtualized item list then. `@key=row` avoids duplicate render keys if a customer appears with different currencies.
- Print route/components `ReportPrintBase`, `ReportBase` and all print markup were untouched.

## Validation & delivery
- Targeted `node --test scripts/tests/reporting-modernization.test.mjs`, client build on structural changes, `git diff --check`.
- Authenticated visual verification of desktop/mobile filters and report cards still needed before production.
- Follow the release notes and Git policies in [AGENTS.md](../../../AGENTS.md).
## User screenshot regression: duplicate report action and profit-analysis UX
- The previous report-filter layout had TWO buttons with ButtonType.Submit in separate desktop/mobile areas, and CSS isolation on generated MudItem markup did not hide one reliably. Keep EXACTLY ONE submit button in a native `div.report-filter-actions` after the shared MudGrid, with desktop end-alignment and mobile width:100%. Do not add a second breakpoint-dependent action. Date range and specialized fields remain editable in one EditForm.
- `ProfitAnalysisReportView.razor[.cs|.css]` now uses a native desktop semantic table and compact mobile cards, exactly one print control, per-row invoice navigation, expanded details/purchase reference and Blazor Virtualize with no client pagination. Preserve the original `ProfitAnalysisSummary Report="Report"` from the full report DTO, not just visible virtualized items, and maintain `ShowExchangeRate` conditional rows. Rendering/printing do not change API calculations.
- Do not use old thick-bordered, striped, bold MudTable here. RTL and dark-mode colors reference palette variables. Test with `scripts/tests/ux-regressions-oct30.test.mjs`. Authenticated desktop/mobile screenshots still require visual review.
## 2026-10-30 — reporting layout, virtualization, skeleton follow-up
- User rejected the detached full-width submit row and excessive gaps. ReportFiltersBase must render exactly ONE Submit button as the last MudItem INSIDE the existing MudGrid. Native div.report-filter-body is necessary for CSS-isolated ::deep .mud-grid and .mud-grid-item selectors to apply to MudBlazor-generated HTML. Desktop fields flex-grow with 10px gap, action is inline; mobile stacks.
- User rejected 10/25/50 pagination in reporting. Both custom report views use native Blazor Virtualize inside desktop tbody (SpacerElement=tr), plus mobile cards Virtualize. Desktop scroll is bounded with a sticky header. Keep sorting and drilldown intact. Full report summaries always use all source records.
- ALL 14 report view Loading branches render reusable ReportTableSkeleton rather than MudProgressLinear. The skeleton has desktop row shapes and mobile card shapes. Do not change report printing or PDF templates.
- Check `scripts/tests/report-virtualization-skeleton.test.mjs`, `scripts/tests/reporting-modernization.test.mjs` and `scripts/tests/ux-regressions-oct30.test.mjs`. Verify the UI in an authenticated browser.
## Enterprise report print system (2026-10-30)
- All **14** authenticated reporting print routes under `Pages/Reporting/Pages/Prints/*ReportPrint.razor` continue to call one `Components/ReportPrintBase.razor`. That shared component now owns the full premium branded document sheet (GoldEx wordmark; tenant store name, optional store logo/address/phone; report title, date range, time, genuine row count where the source is an ICollection; KPIs from the *actual first SummarySection*; original child table; full original ReportSummary; notes and footer).
- Do not hard-code fake amounts/percentages or sum different currencies. KPI unit scope MUST be visible via the first summary section title; complete multi-unit totals remain grouped in the bottom ReportSummary. If no summary exists, render a safe row-count card only when count is available.
- `GoldEx.Server/wwwroot/css/reports/report-enterprise.css` is loaded by ReportPrintBase after the legacy report CSS so that it can safely override their original blue header, heavy shadows and crowded summary. Uses self-hosted Vazirmatn. Maintain stable A4 portrait, the named A4 landscape page for reports with 7+ columns, CSS `@page` page/pagination counters, repeated `thead` on each print page, safe row breaks, low-ink gold accents, subtle watermark, monochrome-friendly contrast.
- Landscape route parameters explicitly set on CoinInventory, CustomerTransactions, LedgerAccountDetails, ProductInventory, SellInvoice and ProfitAnalysis. Do not landscape 3-6-column reports without a reason. Do not change the underlying report columns or finance formulae, receipt printing or the standalone HTML invoice preview.
- `Client/wwwroot/js/report-print.js` waits for CSS, document fonts, and optional store logo before showing print dialog, and closes only the popup after printing. Avoid arbitrary fixed 500ms races.
- The enterprise print page is **not a one-page poster**: it may span many A4 pages with repeated table headers and page numbers. Breaks must not cut rows, but the entire report must never be clipped to a fixed viewport or a single page.
- `node --test scripts/tests/enterprise-report-print.test.mjs` checks the 14 print routes and landscape mapping. Check a long report's print/PDF preview in an authenticated browser.
## Persian digits in printed reports (2026-10-30)
- All 14 print views inherit `ReportPrintBase`; after data has rendered, `printAndClose()` calls `window.localizeGoldExReportDigits()` before opening the browser print dialog. The function in `Client/wwwroot/js/report-print.js` uses a scoped `TreeWalker(SHOW_TEXT)` on `.gex-print-document` to turn Latin `0-9` and Arabic-Indic `٠-٩` into Persian `۰-۹`. It touches only text nodes, not values sent to services, hrefs, input values, scripts or styles. Never mutate accounting totals, APIs, filter parameters or identifiers.
- CSS page-margin page/page-count counters are not part of the HTML DOM. `report-enterprise.css` declares the `gex-persian-page` numeric counter style and an IRANSans FaNum fallback for generated margin text. The print CSS cache key is v2.
- Test with `scripts/tests/enterprise-report-persian-digits.test.mjs` + `scripts/tests/enterprise-report-print.test.mjs`. Regression cases include decimals, grouped currency amounts, grams, historical dates, barcode/phone display, Arabic digits, idempotence, and not editing scripts/styles/attributes. Actual PDF preview of page-margin counters should be checked in Edge/Chrome before production.

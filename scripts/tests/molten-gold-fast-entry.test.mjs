import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
const base = "src/App/Client/GoldEx.Client/Pages/Invoices/";
const markup = readFileSync(base + "MoltenGoldDesk.razor", "utf8");
const viewModel = readFileSync(base + "MoltenGoldDesk.razor.cs", "utf8");
const backend = readFileSync("src/App/Server/GoldEx.Server.Application/Services/MoltenGoldTradeService.cs", "utf8");

test("quick entry uses 18K gram price only, never mesghal selector", () => {
    assert.match(markup, /Label="نرخ هر گرم طلای ۱۸ عیار"/);
    assert.doesNotMatch(markup, /مبنای نرخ|مظنه \(مثقال|MudSelect T="MoltenGoldRateBasis"/);
    assert.match(viewModel, /MoltenGoldRateBasis\.Gram, _rate, _commission/);
    assert.doesNotMatch(viewModel, /ChangeRateBasis|GramRate =>|_rateBasis/);
});
test("loading keeps buy and sell visible and skeletonizes the ledger table", () => {
    assert.match(markup, /Class="desk-buy"/);
    assert.match(markup, /Class="desk-sell"/);
    assert.match(markup, /@if \(_loading \|\| _isInitializing\)/);
    assert.match(markup, /else if \(_settings is null\)/);
    assert.match(markup, /desk-table-loading/);
    assert.match(markup, /@for \(var i = 0; i < 5; i\+\+\)/);
    assert.doesNotMatch(markup, /در حال دریافت تنظیمات دفتر آب‌شده/);
});
test("rate freshness is in form heading, outside the inputs", () => {
    assert.match(markup, /class="desk-rate-updated"/);
    assert.ok(markup.indexOf("desk-rate-updated") < markup.indexOf("desk-primary-fields"));
    assert.doesNotMatch(markup, /desk-rate-note/);
});
test("fineness and commission are visible; calculation and settlement animate closed and opened", () => {
    const css = readFileSync(base + "MoltenGoldDesk.razor.css", "utf8");
    assert.equal((markup.match(/class="@\(_\w+ \? "desk-expand is-open"/g) || []).length, 2);
    assert.doesNotMatch(markup, /ToggleAdvanced|_advancedOpen|<details class="desk-price-breakdown">/);
    assert.match(markup, /aria-controls="desk-breakdown-content"/);
    assert.match(markup, /inert="@\(!_breakdownOpen\)"/);
    assert.ok(markup.indexOf('@bind-Value="_fineness"') < markup.indexOf('class="desk-total"'));
    assert.ok(markup.indexOf('@bind-Value="_commission"') < markup.indexOf('class="desk-total"'));
    assert.match(markup, /inert="@\(!_showImmediate\)"/);
    assert.match(css, /grid-template-rows:\s*0fr/);
    assert.match(css, /grid-template-rows:\s*1fr/);
    assert.match(css, /prefers-reduced-motion:reduce/);
});
test("balances use exact configured account units", () => {
    assert.match(viewModel, /b\.PriceUnit\.Id == _settings!\.GoldPriceUnitId/);
    assert.match(viewModel, /b\.PriceUnit\.Id == _settings!\.PriceUnitId/);
    assert.doesNotMatch(viewModel, /Contains\("مثقال"\)/);
});
test("unsettled trades include remaining physical gold", () => {
    assert.match(backend, /state\.Remaining <= 0 && trade\.RemainingWeight <= 0/);
});
test("commission differs by trade direction", () => {
    assert.match(viewModel, /_side == InvoiceType\.Sell \? _settings\.CommissionPercent : 0m/);
});

test("routine trade actions stay visible and advanced ones stay collapsed", () => {
    const details = readFileSync(base + "Components/MoltenGoldTradeDetails.razor", "utf8");
    assert.match(details, /trade-actions-bar/);
    assert.match(details, /<details class="trade-secondary-actions">/);
    assert.match(details, /MoltenGoldOperation\.GoldSettlement/);
});

test("selected immediate payments remain visible when collapsed", () => {
    assert.match(markup, /ImmediateSummary/);
    assert.match(viewModel, /if \(_immediatePayment is not null\)/);
    assert.match(viewModel, /if \(_immediateDelivery is not null\)/);
});

 test("mobile ledger renders cards and card-shaped loading on the invoice directory breakpoint", () => {
    const css = readFileSync(base + "MoltenGoldDesk.razor.css", "utf8");
    assert.match(css, /@media\s*\(max-width:\s*959\.98px\)\s*\{\s*\.desk-table-wrapper\s*\{\s*display:\s*none/);
    assert.match(markup, /desk-mobile-list desk-mobile-loading/);
    const mobile = markup.slice(markup.indexOf('class="desk-mobile-list desk-enter"'));
    assert.match(mobile, /@foreach \(var trade in FilteredRows\)/);
    for (const field of ["CustomerName", "Date", "Weight", "Fineness", "Total", "RemainingAmount", "RemainingWeight"]) {
        assert.ok(mobile.includes("trade." + field), field);
    }
    assert.match(mobile, /trade\.RemainingAmount <= 0 && trade\.RemainingWeight <= 0/);
    assert.match(mobile, /OpenTradeAsync\(trade\)/);
    assert.match(mobile, /MoltenGoldReceipt\.FormatRoute/);
    assert.match(mobile, /data-invoice-print-popup/);
    assert.match(mobile, /@if \(CanCancel\(trade\)\)/);
    assert.match(mobile, /OpenOperationAsync\(trade, MoltenGoldOperation.Cancel\)/);
    assert.match(markup, /ChangePageAsync\(30\)/);
    assert.match(css, /\.desk-mobile-list \{ display: none; \}/);
});

 test("mobile tabs hide native inactive panels and keep ledger spacing independent of MudPaper", () => {
    const css = readFileSync(base + "MoltenGoldDesk.razor.css", "utf8");
    assert.match(markup, /<section id="desk-entry-panel" class="@\(\$"desk-panel desk-entry desk-tab-panel \{\(_mobileTab == 0 \? "" : "desk-hide-on-mobile"\)\}"\)"/);
    assert.match(markup, /<section id="desk-ledger-panel" class="@\(\$"desk-panel desk-ledger desk-tab-panel \{\(_mobileTab == 1 \? "" : "desk-hide-on-mobile"\)\}"\)"/);
    assert.match(markup, /desk-account-panel desk-enter \{\(_mobileTab == 0 \? "" : "desk-hide-on-mobile"\)/);
    assert.match(markup, /aria-pressed="@\(_mobileTab == 1\)" aria-controls="desk-ledger-panel"/);
    assert.match(css, /\.desk-grid \.desk-hide-on-mobile \{ display: none !important; \}/);
    assert.match(css, /\.desk-side \{ display: contents; \}/);
    assert.match(css, /\.desk-grid \.desk-ledger \{ display: flex; flex-direction: column; gap: 16px/);
    assert.match(css, /\.desk-ledger-header \{ display: grid; grid-template-columns: minmax\(0, 1fr\); gap: 12px/);
});

test("every molten-gold numeric field follows calculator debounce input behavior", () => {
    for (const file of ["MoltenGoldDesk.razor", "Components/MoltenGoldOperationDialog.razor", "Components/MoltenGoldQuickStockDialog.razor"]) {
        const source = readFileSync(base + file, "utf8");
        const fields = source.match(/<MudNumericField\b[\s\S]*?\/>/g) ?? [];
        assert.ok(fields.length > 0, file);
        for (const field of fields) {
            assert.match(field, /Immediate="false"/, file);
            assert.match(field, /DebounceInterval="1"/, file);
            assert.match(field, /dir="ltr"/, file);
            assert.doesNotMatch(field, /Immediate="true"/, file);
        }
    }
});

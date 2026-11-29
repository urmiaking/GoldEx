import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';

const root = '../../src/App/Server/GoldEx.Server/';
const preview = readFileSync(new URL(root + 'Components/Invoices/InvoicePrintPreview.razor', import.meta.url), 'utf8');
const css = readFileSync(new URL(root + 'wwwroot/css/reports/invoice-print.v2.css', import.meta.url), 'utf8');
const summary = preview.split('<dl class="invoice-summary">')[1].split('</dl>')[0];

test('invoice print has two compact balance rows and one final customer balance box', () => {
    assert.deepEqual([...summary.matchAll(/<dt>([^<]+)<\/dt>/g)].map(m => m[1]).filter(label => label !== '@label'), ['مانده فاکتور', 'مانده قبلی', 'مانده نهایی مشتری']);
    assert.equal((summary.match(/class="invoice-balance-row"/g) ?? []).length, 2);
    assert.equal((summary.match(/class="invoice-remaining invoice-customer-final /g) ?? []).length, 1);
    assert.doesNotMatch(preview, /invoice-account-balances|invoice-account-scope|RemainingLabel/);
    assert.equal((preview.match(/class="invoice-panel-label"/g) ?? []).length, 1);
    assert.match(css, /\.invoice-balance-pair\s*\{[^}]*gap:\s*\.2em \.9em;/);
    assert.match(css, /\.invoice-summary > \.invoice-customer-final\s*\{[^}]*display:\s*grid;/);
});

test('invoice direction is normalized for purchase versus sale and final direction comes from signed ledger', () => {
    assert.match(summary, /Amount\(Math\.Abs\(Invoice\.Remaining\), Invoice\.Unit\)/);
    assert.match(summary, /BalanceDirection\(IsSale \? Invoice\.Remaining : -Invoice\.Remaining\)/);
    assert.match(preview, /BalanceDirection\(decimal amount\) => amount > 0 \? "بدهکار" : "بستانکار"/);
    assert.match(summary, /BalanceDirection\(balance\.Previous\)/);
    assert.match(summary, /BalanceDirection\(balance\.Final\)/);
    assert.match(summary, /Amount\(Math\.Abs\(balance\.Final\), balance\.Unit\)/);
});

test('only all-zero ledger balances settle the final box; keep independent units and QR privacy', () => {
    assert.match(summary, /@if \(!IsShared && Invoice\.CustomerBalances is \{ \} balances\)/);
    assert.match(summary, /balances\.Where\(b => b\.Previous != 0\)\.DefaultIfEmpty/);
    assert.match(summary, /var finalBalances = balances\.Where\(b => b\.Final != 0\)\.ToArray\(\);/);
    assert.match(summary, /@\(finalBalances\.Length == 0 \? "is-settled" : null\)/);
    assert.match(summary, /@if \(finalBalances\.Length == 0\)\s*\{\s*<div class="invoice-settled-label">تسویه کامل<\/div>/);
    assert.match(summary, /@foreach \(var balance in finalBalances\)/);
    assert.match(css, /\.invoice-remaining\.is-settled\s*\{[^}]*background:\s*#e8efdf/);
});

test('all balance labels are separated from amounts and final title inherits the box foreground', () => {
    assert.match(preview, /href="\/css\/reports\/invoice-print\.v2\.css"/);
    assert.equal((summary.match(/class="invoice-balance-pair"/g) ?? []).length, 3);
    assert.doesNotMatch(summary, /InvoiceBalanceDirection|FinalBalanceDirection|دریافت از مشتری|پرداخت به مشتری/);
    assert.match(css, /\.invoice-totals \.invoice-customer-final dt\s*\{[^}]*color:\s*inherit;/);
    assert.match(css, /\.invoice-remaining \.invoice-final-direction\s*\{[^}]*color:\s*inherit;/);
});

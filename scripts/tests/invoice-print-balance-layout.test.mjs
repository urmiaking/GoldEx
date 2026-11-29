import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';

const root = '../../src/App/Server/GoldEx.Server/';
const preview = readFileSync(new URL(root + 'Components/Invoices/InvoicePrintPreview.razor', import.meta.url), 'utf8');
const css = readFileSync(new URL(root + 'wwwroot/css/reports/invoice-print.css', import.meta.url), 'utf8');
const summary = preview.split('<dl class="invoice-summary">')[1].split('</dl>')[0];

test('invoice print uses exactly three compact balance rows in the summary', () => {
    assert.deepEqual([...summary.matchAll(/<dt>([^<]+)<\/dt>/g)].map(m => m[1]).filter(label => label !== '@label'), ['مانده فاکتور', 'مانده قبلی', 'مانده نهایی']);
    assert.equal((summary.match(/class="invoice-balance-row(?: invoice-total-final)?"/g) ?? []).length, 3);
    assert.doesNotMatch(preview, /invoice-account-balances|invoice-account-scope|class="invoice-remaining|RemainingLabel/);
    assert.equal((preview.match(/class="invoice-panel-label"/g) ?? []).length, 1);
    assert.match(css, /\.invoice-balance-value\s*\{\s*display:\s*block;/);
});

test('amounts retain ledger direction, zero display and public-copy privacy', () => {
    assert.match(summary, /Amount\(Math\.Abs\(Invoice\.Remaining\), Invoice\.Unit\)/);
    assert.match(summary, /BalanceDirection\(IsSale \? Invoice\.Remaining : -Invoice\.Remaining\)/);
    assert.match(summary, /@if \(!IsShared && Invoice\.CustomerBalances is \{ \} balances\)/);
    assert.match(summary, /balances\.Where\(b => b\.Previous != 0\)\.DefaultIfEmpty/);
    assert.match(summary, /balances\.Where\(b => b\.Final != 0\)\.DefaultIfEmpty/);
    assert.match(summary, /BalanceDirection\(balance\.Previous\)/);
    assert.match(summary, /BalanceDirection\(balance\.Final\)/);
});

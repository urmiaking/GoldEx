import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
const root = new URL('../../src/App/Client/GoldEx.Client/Pages/Settings/', import.meta.url);
const read = path => readFileSync(new URL(path, root), 'utf8');

test('all settings directory search bars share the shell sticky offset', () => {
    const layout = read('Shared/SettingsLayout.razor.css');
    assert.match(layout, /\.st-toolbar\s*\{[^}]*position:\s*sticky;[^}]*top:\s*var\(--gex-directory-sticky-top\)/s);
    assert.match(read('Shared/SettingsList.razor'), /class="st-toolbar"/);
    for (const name of ['FinancialAccounts', 'Stores', 'SmsLogs'])
        assert.match(read(name + '.razor'), /class="st-toolbar"/);
    assert.match(read('PriceSettings.razor.css'), /\.price-settings-toolbar\s*\{[^}]*position:\s*sticky;[^}]*top:\s*var\(--gex-directory-sticky-top\)/s);
});

test('server-backed settings pages use numbered pagination, not a select', () => {
    const pager = read('Shared/SettingsPager.razor');
    assert.doesNotMatch(pager, /<select\b/);
    assert.match(pager, /aria-current=/);
    assert.match(pager, /Table.NavigateTo\(page\)/);
    assert.match(pager, /Table.NavigateTo\(current - 1\)/);
    assert.match(pager, /Table.NavigateTo\(current \+ 1\)/);
    for (const name of ['FinancialAccounts', 'Stores', 'SmsLogs']) {
        const page = read(name + '.razor');
        assert.match(page, /ServerData=/);
        assert.match(page, /<SettingsPager\b/);
    }
});

test('attribute options expand below their own selection and are inert when collapsed', () => {
    const page = read('Components/Categories/CategoryAttributesDialog.razor');
    const css = read('Components/Categories/CategoryAttributesDialog.razor.css');
    assert.match(page, /class="attribute-head"[\s\S]*class="attribute-expand" inert="@\(!row.IsSelected\)"/);
    for (const prop of ['IsRequired', 'ShowInFilter', 'DisplayOrder'])
        assert.match(page, new RegExp('@bind-Value="row\\.' + prop + '"'));
    assert.match(css, /grid-template-rows:0fr/);
    assert.match(css, /grid-template-rows:1fr/);
    assert.match(css, /prefers-reduced-motion/);
});

test('rate scope aligns away from title and default currency remains guarded', () => {
    assert.match(read('PriceSettings.razor.css'), /\.price-settings-scope\s*\{[^}]*margin-inline-start:auto/);
    const page = read('PriceUnits.razor');
    assert.match(page, /item.IsDefault/);
    assert.match(page, /else if \(item.IsActive\)/);
    assert.match(page, /disabled="@IsBusy"/);
    assert.match(page, /OnSetAsDefault\(item.Id\)/);
    assert.match(page, /Icons.Material.Outlined.StarBorder/);
});

import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

const read = p => readFileSync(new URL('../../' + p, import.meta.url), 'utf8');
const base = 'src/App/Client/GoldEx.Client/Pages/';
const directory = read(base + 'InventoryStocks/Components/InventoryDirectory.razor.cs');
const markup = read(base + 'InventoryStocks/Components/InventoryDirectory.razor');
const picker = read(base + 'VitrineManagement/VitrineProductPicker.razor');
const selector = read(base + 'InventoryStocks/Components/InventoryStockSelection.razor.cs');
const selectorMarkup = read(base + 'InventoryStocks/Components/InventoryStockSelection.razor');

test('store entitlement loads before cancellable inventory requests and remains fail closed', () => {
    const init = directory.slice(directory.indexOf('protected override async Task OnInitializedAsync()'), directory.indexOf('protected override async Task OnAfterRenderAsync'));
    assert.match(init, /GetUserStoresAsync/);
    assert.match(init, /FirstOrDefault\(s => s.IsCurrent\)/);
    assert.match(directory, /_currentStore\?\.VitrineEnabled == true && item\.Product\?\.ProductType is ProductType\.Gold or ProductType\.Jewelry/);
    assert.equal((markup.match(/@onclick="\(\) => OnOpenVitrineDialog\(item\)"/g) || []).length, 2);
});

test('vitrine picker searches available jewelry regardless of current publication', () => {
    assert.match(picker, /ItemType="ItemType.Product" ItemStatus="ItemStatus.Available"/);
    assert.doesNotMatch(picker, /ShowInVitrine=/);
    assert.match(picker, /ShowVitrineStatus="true"/);
    assert.equal((selectorMarkup.match(/ShowVitrineStatus && item.Product is not null/g) || []).length, 2);
    assert.match(selector, /_search\?\.Trim\(\)/);
});

test('superseded searches cannot replace newer results or loading state', () => {
    assert.match(selector, /var version = \+\+_loadVersion/);
    assert.match(selector, /if \(IsDisposed \|\| version != _loadVersion\) return;\s*_items =/);
    assert.match(selector, /if \(!IsDisposed && version == _loadVersion\) _loadFailed = true/);
    assert.match(selector, /if \(!IsDisposed && version == _loadVersion\)\s*\{\s*_loading = false/);
});

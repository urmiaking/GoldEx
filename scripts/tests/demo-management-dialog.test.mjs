import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';
import test from 'node:test';

const root = '../../src/App/Client/GoldEx.Client/Pages/UserAccounts/';
const read = name => readFileSync(new URL(root + name, import.meta.url), 'utf8');
const page = read('DemoAccounts.razor');
const dialog = read('DemoAccountManagementDialog.razor');

test('demo management opens the responsive dialog for the selected account, not a panel below the directory', () => {
    assert.match(page, /OnClick="@\(\(\) => OpenManagementAsync\(item\)\)"/);
    assert.match(page, /ResponsiveDialogs\.Show<DemoAccountManagementDialog>/);
    assert.match(page, /\[nameof\(DemoAccountManagementDialog\.Row\)\] = row/);
    assert.match(page, /await dialog\.Result;\s*if \(!IsDisposed\) await LoadAsync\(\);/);
    assert.doesNotMatch(page, /_selected|class="[^"]*demo-details/);
});

test('management uses native dialog frame, affirmative nested confirmation and busy state', () => {
    assert.match(dialog, /<EditorDialogFrame>/);
    assert.match(dialog, /ResponsiveDialogs\.Show<ResponsiveConfirmation>/);
    assert.match(dialog, /if \(result\.Canceled \|\| result\.Data is not true\) return;/);
    assert.match(dialog, /Session\.SetBusy\(true\)/);
    assert.match(dialog, /Session\.SetBusy\(false\)/);
    assert.match(dialog, /ManageAsync\(_row\.Id, request, token\)/);
    assert.match(dialog, /if \(updated is null\) \{ Session\.Close\(\); return; \}/);
});

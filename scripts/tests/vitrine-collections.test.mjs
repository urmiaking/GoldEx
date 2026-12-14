import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
const root = new URL('../../', import.meta.url);
const read = path => readFileSync(new URL(path, root), 'utf8');
const app = 'src/App/';
const client = app + 'Client/GoldEx.Client/Pages/';
const server = app + 'Server/';
const service = read(server + 'GoldEx.Server.Application/Services/VitrineService.Collections.cs');
const dashboard = read(client + 'VitrineManagement/Index.razor');
const css = read(client + 'VitrineManagement/Index.razor.css');
test('dashboard keeps collections in a dedicated authorized workspace with drag ordering and accessible keyboard support', () => {
    assert.match(dashboard, /@page "\/vitrine-management"/);
    assert.match(dashboard, /Authorize\(Roles = BuiltinRoles.Administrators/);
    assert.match(dashboard, /draggable="@\(_busy \? "false" : "true"\)"/);
    assert.match(dashboard, /@ondragover:preventDefault @ondrop/);
    assert.match(dashboard, /@ontouchend="OnTouchEndAsync"/);
    assert.match(dashboard, /OnHandleKeyAsync/);
    assert.doesNotMatch(dashboard, /KeyboardArrowUp|KeyboardArrowDown/);
    assert.match(dashboard, /ReorderCollectionsAsync\(list, ct\)/);
    assert.match(css, /@media\(max-width:700px\)/);
    assert.match(css, /var\(--mud-palette-surface\)/);
});
test('public collections explicitly constrain tenant and product visibility', () => {
    assert.match(service, /c.StoreId == storeId && \(!isPublic \|\| c.IsActive\)/);
    assert.match(service, /l.StoreId == storeId && p.StoreId == storeId && ids.Contains\(l.CollectionId\)/);
    assert.match(service, /p.ShowInVitrine && \(p.ProductType == ProductType.Gold \|\| p.ProductType == ProductType.Jewelry\)/);
});
test('membership rejects unknown collections and reordering requires the complete distinct set', () => {
    assert.match(service, /CountAsync\(c => desired.Contains\(c.Id\), cancellationToken\) != desired.Count/);
    assert.match(service, /ids.Distinct\(\).Count\(\) != rows.Count/);
    assert.match(service, /rows.Any\(c => !ids.Contains\(c.Id\)\)/);
    assert.match(service, /dbContext.Remove\(collection\)/);
});
test('collection migration is additive and deletes only membership rows by cascade', () => {
    const dir = server + 'GoldEx.Server.Infrastructure/Migrations/';
    const name = readdirSync(new URL(dir, root)).find(x => x.endsWith('_AddVitrineCollections.cs'));
    assert.ok(name);
    const migration = read(dir + name);
    const up = migration.split('protected override void Down')[0];
    assert.equal((up.match(/migrationBuilder.CreateTable\(/g) || []).length, 2);
    assert.doesNotMatch(up, /migrationBuilder.(DropTable|DropColumn|AlterColumn|DeleteData)\(/);
    assert.match(up, /IX_VitrineCollections_StoreId_Slug/);
    assert.match(up, /unique: true/);
});
test('dashboard reuses GoldEx segmented tabs and transition classes, respects reduced motion', () => {
    assert.match(dashboard, /<WorkspaceTabs TKey="int"/);
    assert.match(dashboard, /<PanelContent Context="tab">/);
    assert.match(dashboard, /ResponsiveDialogs.Show<CollectionEditor>/);
    assert.match(css, /prefers-reduced-motion:reduce/);
    assert.match(css, /\.vm-collection\.drop-target/);
});
test('product filters compose and collection membership links open the product tab', () => {
    assert.match(dashboard, /_filter = result.Status/);
    assert.match(dashboard, /_collectionFilter = result.CollectionFilter/);
    assert.match(dashboard, /&& \(_collectionFilter switch/);
    assert.match(dashboard, /ShowCollectionProducts\(c.Id\)/);
    assert.match(dashboard, /ResetFilters\(\)/);
});
test('collection editor and removal share the standard responsive dialog and Persian validation', () => {
    const editor = read(client + 'VitrineManagement/CollectionEditor.razor');
    const remove = read(client + 'VitrineManagement/CollectionRemove.razor');
    const quick = read(client + 'Products/Components/VitrineQuickEditDialog.razor.cs');
    assert.match(editor, /<EditorDialogFrame>/);
    assert.match(editor, /RequiredError="نام کالکشن را وارد کنید."/);
    assert.match(editor, /Margin="Margin.Dense"/);
    assert.match(remove, /gex-delete-confirm/);
    assert.match(quick, /ResponsiveDialogs.Show<CollectionEditor>/);
    assert.match(quick, /_selectedCollections.Append\(created.Id\)/);
    assert.match(css, /\.vm-products-sticky \{ position:sticky; top:var\(--gex-directory-sticky-top\)/);
    assert.match(css, /\.vm-desktop-description \{ display:none;/);
});
test('filter dialog keeps changes local until apply and sticky contains only search and filter button', () => {
    const dialog = read(client + 'VitrineManagement/VitrineFiltersDialog.razor');
    const sticky = dashboard.split('<div class="vm-products-sticky">')[1].split('<div class="vm-results-heading">')[0];
    assert.match(sticky, /OpenFiltersAsync/);
    assert.match(sticky, /OnSearchChanged/);
    assert.doesNotMatch(sticky, /vm-section-head|vm-results-heading|vm-add|MudSelect/);
    assert.match(dialog, /Session\?\.Close\(new FilterResult/);
    assert.match(dialog, /Session\?\.Cancel\(\)/);
    assert.match(css, /grid-template-columns:minmax\(0,1fr\) 44px/);
});
test('collection selection uses a named value-change callback and typed value formatter', () => {
    const quick = read(client + 'Products/Components/VitrineQuickEditDialog.razor');
    const code = read(client + 'Products/Components/VitrineQuickEditDialog.razor.cs');
    assert.match(quick, /SelectedValuesChanged="OnCollectionsChanged"/);
    assert.match(quick, /ToStringFunc="CollectionName"/);
    assert.doesNotMatch(quick, /MultiSelectionTextFunc/);
    assert.match(code, /void OnCollectionsChanged\(IEnumerable<Guid>\? values\)/);
});
test('collections have their own SSR page and do not use catalog filters', () => {
    const page = read(client + 'Vitrine/VitrineCollection.razor');
    const catalog = read(client + 'Vitrine/VitrineCatalog.razor');
    const home = read(client + 'Vitrine/VitrineHome.razor');
    assert.match(page, /@page "\/collections\/\{CollectionSlug\}"/);
    assert.match(page, /@page "\/\{StoreSlug\}\/collections\/\{CollectionSlug\}"/);
    assert.match(page, /ExcludeFromInteractiveRouting/);
    assert.match(page, /Where\(p => ids.Contains\(p.Id\)\)/);
    assert.match(page, /<VitrineNotFound/);
    assert.match(page, /rel="canonical"/);
    assert.doesNotMatch(page, /shop-sidebar|FilterWidgetsContent|data-vitrine-catalog|sort-tabs/);
    assert.doesNotMatch(catalog, /@page "[^"]*collections/);
    assert.match(home, /Href="@CollectionUrl\(collection.Slug\)"/);
});
test('collection UI styles do not override the storefront globally', () => {
    const layout = read(client + 'Vitrine/VitrineLayout.razor');
    const styles = read(server + 'GoldEx.Server/wwwroot/assets/vitrine/css/vitrine.css');
    const extra = styles.split('/* Collection-only styles.')[1];
    assert.ok(extra);
    assert.doesNotMatch(layout, /editorial-vitrine/);
    assert.doesNotMatch(extra, /\.vitrine-root\s+\.(vitrine-header|vitrine-container|vitrine-logo|vitrine-campaign|product-card|product-title|vitrine-product-layout|vitrine-mobile-bar)\b/);
    assert.match(extra, /collection-product-grid \{ grid-template-columns:repeat\(2,minmax\(0,1fr\)\)/);
});
test('home shows collection cards only and navigation opens a standalone directory', () => {
    const home = read(client + 'Vitrine/VitrineHome.razor');
    const section = home.split('<section id="collections"')[1].split('</section>')[0];
    const layout = read(client + 'Vitrine/VitrineLayout.razor');
    const directory = read(client + 'Vitrine/VitrineCollections.razor');
    const detail = read(client + 'Vitrine/VitrineCollection.razor');
    const routes = read(app + 'Shared/GoldEx.Shared/Routings/ClientRoutes.cs');
    assert.match(section, /VitrineCollectionHero/);
    assert.match(section, /href="@CollectionsUrl"/);
    assert.doesNotMatch(section, /VitrineEditorialProductCard|collection-tabs|SelectedCollection/);
    assert.match(directory, /@page "\/collections"/);
    assert.match(directory, /@page "\/\{StoreSlug\}\/collections"/);
    assert.match(directory, /foreach \(var collection in _collections\)/);
    assert.match(layout, /class="boutique-head-nav"[\s\S]*?href="@CollectionsHref"/);
    assert.match(layout, /href="@CollectionsHref" class="vitrine-mobile-item/);
    assert.match(detail, /ParentUrl="@CollectionsUrl"/);
    assert.match(routes, /segments.Length is 2 or 3 && !IsReservedSegment\(segments\[0\]\) && segments\[1\].Equals\("collections"/);
});
test('home full-row editorial collection banners has at most three previews and a view-all link', () => {
    const home = read(client + 'Vitrine/VitrineHome.razor');
    const section = home.split('<section id="collections"')[1].split('</section>')[0];
    assert.match(section, /boutique-collection-banners/);
    assert.match(section, /_collections.Take\(3\)/);
    assert.match(section, /href="@CollectionsUrl"/);
    assert.doesNotMatch(home, /ویژه و برگزیده<\/span>/);
});
test('editorial collection directory shares full-row banners, detail retains dedicated hero and mobile navigation stays complete', () => {
    const directory = read(client + 'Vitrine/VitrineCollections.razor');
    const detail = read(client + 'Vitrine/VitrineCollection.razor');
    const styles = read(server + 'GoldEx.Server/wwwroot/assets/vitrine/css/vitrine.css');
    const layout = read(client + 'Vitrine/VitrineLayout.razor');
    assert.match(directory, /<VitrineCollectionHero @key="collection.Id"/);
    assert.match(directory, /boutique-collection-banners/);
    assert.match(detail, /<VitrineCollectionHero/);
    assert.match(styles, /\.boutique-v2 \.boutique-collection-banners/);
    const mobile = layout.split('class="vitrine-mobile-bar boutique-mobile-nav"')[1].split('</nav>')[0];
    assert.doesNotMatch(mobile, /tel:/);
    assert.equal((mobile.match(/class="vitrine-mobile-item/g)||[]).length, 5);
    assert.match(mobile, /href="@AboutHref"/);
});

test('dashboard uses standard page gutters and calculator tabs, and opens an inventory picker', () => {
    const picker = read(client + 'VitrineManagement/VitrineProductPicker.razor');
    const selector = read(client + 'InventoryStocks/Components/InventoryStockSelection.razor.cs');
    assert.match(dashboard, /<MudContainer MaxWidth="MaxWidth.ExtraLarge">/);
    assert.doesNotMatch(dashboard, /محصولات و کالکشن‌های آنلاین|class="vm-add"/);
    assert.match(dashboard, /ResponsiveDialogs.Show<VitrineProductPicker>/);
    assert.match(picker, /<InventoryStockSelection/);
    assert.match(picker, /SingleSelection="true" ShowVitrineStatus="true"/);
    assert.match(selector, /InventoryEntryId, InventoryExitId, ShowInVitrine\)/);
    assert.match(selector, /if \(SingleSelection\) _selected.Clear\(\)/);
});
test('editor opens before product lookup, shows skeleton and prevents premature save', () => {
    const editor = read(client + 'Products/Components/VitrineQuickEditDialog.razor');
    const code = read(client + 'Products/Components/VitrineQuickEditDialog.razor.cs');
    const edit = dashboard.split('private async Task OpenProductEditorAsync')[1].split('private Task NewCollection')[0];
    assert.match(edit, /ResponsiveDialogs.Show<VitrineQuickEditDialog>/);
    assert.doesNotMatch(edit, /GetAsync\(/);
    assert.match(editor, /@if \(_initialLoading\)/);
    assert.match(editor, /<MudSkeleton/);
    assert.match(editor, /Disabled="@\(_initialLoading \|\| _initialFailed/);
    assert.match(code, /await Task.WhenAll\(storesTask, collectionsTask, attributesTask\)/);
    assert.match(code, /if \(_initialLoading \|\| _initialFailed \|\| _isSaving/);
});
test('mobile stock picker hides only filter text, not the MudButton icon or label wrapper', () => {
    const picker = read(client + 'InventoryStocks/Components/InventoryStockSelection.razor');
    const styles = read(client + 'InventoryStocks/Components/InventoryStockSelection.razor.css');
    assert.match(picker, /StartIcon="@Icons.Material.Outlined.Tune"/);
    assert.match(picker, /class="stock-selector-filter-text"/);
    assert.match(styles, /\.stock-selector-filter-text\{display:none\}/);
    assert.doesNotMatch(styles, /stock-selector-filter-button\s*>?\s*span[^{}]*\{display:none\}/);
    assert.match(styles, /mud-button-icon-start\{margin:0;display:inline-flex\}/);
});

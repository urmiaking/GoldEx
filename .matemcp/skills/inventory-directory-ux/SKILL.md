# GoldEx Inventory Directory UI

Use for the enterprise `/inventory-stocks/list` route and responsive design.

## Component boundaries

- `src/App/Client/GoldEx.Client/Pages/InventoryStocks/List.razor` uses the route-only `InventoryDirectory.razor[.cs|.css]`, replacing MudTable only on the main list page.
- **Keep `InventoryStockList.razor` unchanged.** Its MudTable is reused by item-selection and stock workflows, including multi-selection. Refactoring that component would break important existing consumers.
- `InventoryDirectoryFiltersDialog` uses `ResponsiveDialogService` and shared native `EditorDialogFrame`. Sort is mobile-only inside the dialog since desktop sorting is in the toolbar. Product category appears only for Product; UsedProduct supports Melted rather than Sold. Date range uses the plain outlined MudDateRangePicker, no padded wrapper.
- `InventoryTraceTimeline` is custom non-Mud paged movement history, with its own isolated CSS; child-component elements do not receive a parent's Razor CSS-isolation attribute. Date, amount, In/Out action, description, source link, and 6-row Previous/Next pages are visible.
- Preserve actions and domain behavior: product/used/coin/currency/molten presentations with correct weight or count units; Vitrine management/link, label printing, product edit and delete if SoldAmount==0, and original IInventoryStockService.GetListAsync with InventoryFilter. Keep selected store behavior, no change to accounting or stock quantities.

## Interaction details

- Invoice-style directory heading, sticky filter/search/sort toolbar, desktop sticky semantic table, mobile touch cards, restrained green/red inventory status borders, responsive skeletons including pagination loads, retry/empty states, and 10 default rows with 25/50 options.
- URL persistence covers page/size/q/type/status/category/start/end/sort/asc; compare effective query state on OnParametersSetAsync so a replace-navigation after a successful API call does not issue a duplicate request. Reset defaults correctly when parameters disappear via browser Back.
- Loading sets StateHasChanged and yields before the async IInventoryStockService request; cancelPrevious: true. Use existing invoice-sticky-header.js trackFilterHeight; it sets the CSS property `--invoice-filters-block-size` even for inventory, so the inventory header CSS must reuse that exact variable. Dispose its JS observer/module.
- Use `var(--mud-palette-*)` for dark/light themes. Preserve RTL, keyboard accessible labels, reduced-motion and a compact pager. The new invoice dropdown's rounded edge is scoped in InvoicesList.razor.css.
- Static regression: manual UI review in the actual browser, full Node test suite. Full GoldEx.Client build is appropriate for a route/component refactor. Issue #267, version 1.0.115; local Dev commit only unless asked to push.

- Preserve GUID barcode/QR deep links: when a query resolves to an item despite the initial type filter, infer Product/Coin/Currency from the response item, set Available/Sold according to CurrentAmount, and keep WarehouseActionType consistent. This mirrors the legacy InventoryStockList special search behavior.
## #268 compact Polish
- Inventory stock timeline rows are visually compact: type + amount + date + small document-link pill share one flex-wrapping line; descriptions remain available below. Keep SourceUrl click behavior and In/Out semantic colors.
- The InventoryDirectory header new-entry action must NOT have negative desktop inline-end margin; match CustomersList button's outer edge. No separate selected-filter chip strip under the toolbar: only the badge count on the filter action.
- Mobile inventory card fineness/barcode/category use stock-card-identifiers inline under the item title. Display current/sold quantities in two separate compact colored/neutral value panes. Operations: semantic store success, link/print info, edit primary, delete error; all theme-derived.
- Check visually in the actual browser and full node suite. 1.0.116 / issue #268.
## Vitrine filter and RTL calendar adornments (2026-10-30)
- The inventory directory has an optional nullable `vitrine` query value (true/false/absent) only for ItemType.Product. `InventoryFilter.ShowInVitrine` is optional and serialized through the existing API; repository filters on `Product.ShowInVitrine` BEFORE grouping/count/paging. Keep GUID/QR deep-link bypass by clearing this filter on resolved scans.
- `InventoryDirectoryFiltersDialog` exposes All / Inside / Outside only for Product, and resets the value on type changes. Include it in active count, URL state/signature, dialog apply/reset, and server request.
- `gex-filter-date-range` on the inventory/customer/invoice MudDateRangePicker instances is styled in appearance.css: RTL flex and leading adornment order move the calendar icon to the right without affecting other text boxes. Confirm in live authenticated UI after publishing. No database migration is required.

## #273 — Editing Product / Vitrine via ResponsiveDialog
- InventoryDirectory product edit and vitrine quick edit are now ResponsiveDialogs.Show, wide, with cloned input model. Both child components use EditorDialogFrame (the same New Customer dialog UI) and optional cascading ResponsiveDialogSession. Session.Close(data)/Cancel and SetBusy manage fixed-footer behavior and guard upload/save; old MudDialog fallback retained for other callers. Product update, vitrine update, attributes, image gallery/upload and public URL actions unchanged. Styling lives in Products/Components/Editor.razor.css and VitrineQuickEditDialog.razor.css.
- Product editor's New Category nested modal MUST use ResponsiveDialogs.Show<Settings.Components.Categories.Editor> when Session != null. A MudDialog cannot reliably sit atop native modal top layer. The category editor also supports EditorDialogFrame/Session with its original MudDialog fallback; ResponsiveDialog.razor.css supports nested EditForm flex. Guard busy requests.
- Keep user-friendly typography/spacing, responsive gallery and session busy handling; regression manual UI review in the actual browser. v1.0.121, issue #273.
## Shared selection migration (2026-10-30)
- Previous rule "keep InventoryStockList unchanged" applied to earlier inventory page refactor; now `InventoryStockList.razor` **delegates only when Selectable=true** to `InventoryStockSelection.razor[.cs|.css]`. Non-selectable InventoryStockList remains the original MudTable (inventory entry/exit history) until separately migrated.
- Selection component is reused by invoice `InventoryItemSelector`, melting `ProductSelectionStep` and reporting `InventoryKardexSelector`. Required parameters: ItemType/Status, SelectableTypes, ShowItemStatus, InventoryEntryId/ExitId, SearchQuery, `SelectedItemsChanged: EventCallback<HashSet<InventoryStockVm>?>`. Maintain the server request `IInventoryStockService.GetListAsync(RequestFilter, InventoryFilter)`, no API changes.
- New native desktop table, mobile checkable cards, search/type/status, optional date/category/sort, 10/25/50 server paging. `Dictionary<string,InventoryStockVm> _selected` retains chosen model objects across pages; emit full selection on toggle. On type/status changes clear the selection and notify consumers. `ItemKey` must stay stable across API pages.
- Invoice consumer MUST reset `_products/_coins/_currencies` to null and return early on empty selection; otherwise switching category retains stale item models. Kardex consumer accepts empty event to clear its selection and avoid selecting an old product.
- Check `scripts/tests/shared-stock-selector.test.mjs`, related invoice and melting tests, and the UI in an authenticated browser.
## Selection and melting follow-up: Query binding and modal-only filters (2026-10-30)
- Do NOT pass `SearchQuery="SearchQuery"` as a string literal to `InventoryStockSelection`; the parent wrapper must use `SearchQuery="@SearchQuery"`, and the child `MudTextField T="string"` uses `Value="@_search"`. This exact regression displayed "SearchQuery" to users, filtered everything out, and broke used-gold selection in the melting wizard.
- All filters for `InventoryStockSelection` are now in native `InventoryStockSelectionFiltersDialog` using `EditorDialogFrame` and `ResponsiveDialogService`. Keep search plus one filter action in the page toolbar, not a massive inline multi-column filter row. If SelectableTypes has length 1 (melting used gold), do not show an inert product-type selector. Preserve all filters: type, status, date, product category, appropriate server sort. Only clear previously selected items when type/status changes; pagination and searching preserve choice across pages. The dialog operates on a copy and applies only on confirmation.
- `MeltingBatchForm` header Back icon in RTL is `Icons.Material.Outlined.ArrowForward` and there must not be a redundant Back action in the stepper footer.
- Static regressions `scripts/tests/ux-regressions-oct30.test.mjs` and `scripts/tests/shared-stock-selector.test.mjs`, plus client compilation. Real authenticated browser visual validation remains outstanding.

## Mobile wage and vitrine status (2026-11-04)
- In InventoryDirectory mobile cards, render the existing GetWageDisplay(item) in a compact product-only stock-card-meta row after the header; this preserves fixed/percentage pricing, sold-item wage semantics, and the "without wage" fallback from desktop.
- Only ProductType.Gold/Jewelry can be in the public vitrine (CanShowVitrine(item)). Show explicit chip text "در ویترین" / "خارج از ویترین" from item.Product.ShowInVitrine and style visible/hidden states using palette colors and wrapping CSS. Do not show misleading vitrine flags for molten gold, coins, or currencies.
- Keep mobile identifier, two-column quantity cards, actions and trace timeline unchanged; no API or persistence changes. Regression: scripts/tests/inventory-mobile-commerce-meta.test.mjs.

## Inventory vitrine entitlement and picker (2026-12-13)
- Resolve the current store in InventoryDirectory.OnInitializedAsync, before its initial cancellable inventory query. Loading the entitlement in OnAfterRenderAsync can race with the component's shared cancellation token and hide actions. Preserve the fail-closed VitrineEnabled and product-type gates; never substitute another store.
- VitrineProductPicker uses the same available Product inventory search without a hidden ShowInVitrine=false filter; published and unpublished items are both editable, with publication status shown in both responsive views. Keep latest-request guards in the shared selector so superseded searches cannot overwrite results or loading state. Regression: scripts/tests/vitrine-inventory-regression.test.mjs.

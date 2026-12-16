import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, statSync } from 'node:fs';
const read = path => readFileSync(new URL('../../' + path, import.meta.url), 'utf8');
const base = 'src/App/Client/GoldEx.Client/Pages/Vitrine/';
const assets = 'src/App/Server/GoldEx.Server/wwwroot/assets/vitrine/';
const card = read(base + 'VitrineEditorialProductCard.razor');
const catalog = read(base + 'VitrineCatalog.razor');
const product = read(base + 'VitrineProduct.razor');
const js = read(assets + 'js/vitrine.js');
test('compact product card keeps weight, fineness, price and independent favorite action', () => {
  assert.match(card, /compact-product-specs/);
  assert.match(card, /Product.Weight/);
  assert.match(card, /Product.Fineness/);
  assert.match(card, /Product.EstimatedPrice/);
  assert.match(card, /Product.IsPartiallySold/);
  assert.doesNotMatch(card, /Product.CategoryTitle/);
  assert.match(card, /<\/a>\s*<button[^>]*data-vitrine-favorite/);
  for (const page of ['VitrineCatalog.razor','VitrineHome.razor','VitrineCollection.razor'])
    assert.match(read(base + page), /<VitrineEditorialProductCard/);
});
test('wishlist is scoped by storefront and only filters public catalog results', () => {
  assert.match(js, /GoldEx\.Vitrine\.Favorites\.v1\./);
  assert.match(js, /root\.dataset\.vitrineStore/);
  assert.match(js, /localStorage\.setItem/);
  assert.match(js, /guid\.test/);
  assert.match(catalog, /Favorites\.Split/);
  assert.match(catalog, /Take\(100\)/);
  assert.match(catalog, /Guid\.TryParse/);
  assert.match(read(base + 'VitrineLayout.razor'), /data-vitrine-store="@StoreSlug"/);
});
test('product detail has responsive breadcrumb, favorite, zoom and inline inquiry', () => {
  assert.match(product, /<VitrineBreadcrumb/);
  assert.match(product, /data-vitrine-favorite/);
  assert.match(product, /data-vitrine-image-dialog/);
  assert.match(product, /class="product-purchase-panel"/);
  assert.match(read(base + 'VitrineBreadcrumb.razor'), /aria-current="page"/);
});
test('new storefront architecture uses responsive discovery sidebar', () => {
  const layout = read(base + 'VitrineLayout.razor');
  const home = read(base + 'VitrineHome.razor');
  const css = read(assets + 'css/vitrine.css');
  assert.match(layout, /boutique-category-nav/);
  assert.match(layout, /boutique-footer/);
  assert.match(home, /boutique-hero/);
  assert.match(home, /boutique-category-grid/);
  assert.match(home, /boutique-discover/);
  assert.doesNotMatch(home, /vitrine-showcase-box/);
  assert.match(catalog, /<aside class="shop-sidebar boutique-desktop-filters"/);
  assert.match(catalog, /role="dialog" aria-modal="true"/);
  assert.match(css, /\.boutique-v2 \.vitrine-catalog \.vitrine-grid/);
  assert.match(product, /_relatedProducts.Count > 0/);
  assert.match(product, /p.Id != _product.Id && p.IsAvailable/);
  assert.match(read(base + 'VitrineAbout.razor'), /boutique-contact-grid/);
  assert.match(read(base + 'VitrineNotFound.razor'), /boutique-notfound/);
});
test('boutique card polish keeps photo overlays, themed footer and mobile category access', () => {
  const layout = read(base + 'VitrineLayout.razor');
  const home = read(base + 'VitrineHome.razor');
  const css = read(assets + 'css/vitrine.css');
  assert.match(card, /class="compact-fineness"/);
  assert.match(css, /compact-product-specs\{position:absolute;inset:0/);
  assert.match(css, /product-info\{background:var\(--primary-color\)/);
  assert.match(css, /product-price\{justify-content:flex-end;text-align:left/);
  assert.match(layout, /data-boutique-category-open/);
  assert.match(css, /boutique-category-grid\{display:grid;grid-template-columns:repeat\(3/);
  assert.doesNotMatch(home, /کشف محصولات/);
});
test('collections have share metadata and structured data; private catalog filters are noindex', () => {
  const detail = read(base + 'VitrineCollection.razor');
  const directory = read(base + 'VitrineCollections.razor');
  assert.match(detail, /GetCollectionJsonLd/);
  assert.match(detail, /GetCollectionBreadcrumbJsonLd/);
  assert.match(detail, /twitter:image/);
  assert.match(directory, /GetDirectoryJsonLd/);
  assert.match(catalog, /categoryId=\{_selectedCategoryId\}/);
  assert.match(catalog, /noindex, follow/);
  assert.doesNotMatch(detail, /UnsafeRelaxedJsonEscaping/);
});
test('collections use full-width editorial banners instead of product-like cards', () => {
  const home = read(base + 'VitrineHome.razor');
  const directory = read(base + 'VitrineCollections.razor');
  const hero = read(base + 'VitrineCollectionHero.razor');
  const css = read(assets + 'css/vitrine.css');
  for (const page of [home, directory]) {
    assert.match(page, /boutique-collection-banners/);
    assert.match(page, /<VitrineCollectionHero/);
    assert.doesNotMatch(page, /<VitrineCollectionCard/);
  }
  assert.match(hero, /collection-hero-banner/);
  assert.match(hero, /href="@Href"/);
  assert.match(css, /boutique-collection-banners\s*\{\s*display: grid;\s*grid-template-columns: minmax\(0, 1fr\)/);
  assert.match(css, /collection-hero-banner:nth-child\(even\)/);
  assert.match(css, /linear-gradient\(to bottom, transparent 70%, var\(--primary-color\) 100%\)/);
});
test('mobile discovery uses modal top layer and compact accessible catalog controls', () => {
  const layout = read(base + 'VitrineLayout.razor');
  const search = read(base + 'VitrineSearchPanel.razor');
  const home = read(base + 'VitrineHome.razor');
  const css = read(assets + 'css/vitrine.css');
  assert.match(layout, /id="boutique-category-panel"/);
  assert.match(search, /<dialog id="boutique-search-dialog"/);
  assert.match(js, /searchDialog.showModal\(\)/);
  assert.match(css, /boutique-popup::backdrop/);
  assert.match(home, /boutique-hero-actions/);
  assert.match(catalog, /boutique-search-filter-row/);
  assert.match(catalog, /boutique-filter-icon-button/);
  assert.match(catalog, /<details class="boutique-sort"/);
  assert.match(catalog, /data-boutique-sort-option/);
  assert.doesNotMatch(catalog, /data-vitrine-sort-select|catalog-toolbar-summary/);
  assert.doesNotMatch(card, /قیمت بخش باقی‌مانده/);
});
test('desktop catalog has three columns and sticky filters; header search modal works at all widths', () => {
  const css = read(assets + 'css/vitrine.css');
  assert.match(catalog, /boutique-sidebar-scroll/);
  assert.match(css, /boutique-desktop-filters\{display:flex;position:sticky/);
  assert.match(css, /grid-template-columns:repeat\(3,minmax\(0,1fr\)\)!important/);
  assert.match(js, /if \(open && searchDialog\)/);
  assert.match(js, /sidebar.scrollTop = sidebarScroll/);
  assert.match(css, /boutique-category-panel:not\(\[hidden\]\)\{position:absolute/);
});
test('product focus page avoids duplicate specs and price while preserving inquiry and gallery', () => {
  const markup = product.split('@code {')[0];
  assert.match(markup, /product-key-specs/);
  assert.match(markup, /product-extra-section/);
  assert.equal((markup.match(/class="product-focus-price-value"/g) || []).length, 2); // mutually exclusive priced/unpriced states
  assert.doesNotMatch(markup, /tag-fineness|موجود در گالری|detail-trust/);
  assert.match(markup, /class="product-purchase-panel"/);
  assert.equal((markup.match(/data-product-price/g) || []).length, 1);
  assert.equal((markup.match(/@PrimaryInquiry/g) || []).length, 1);
  assert.match(markup, /_product.RemainingWeight/);
  assert.match(markup, /_product.OriginalWeight/);
  assert.match(markup, /data-product-gallery-step/);
  assert.match(js, /initProductGallery/);
});
test('product price and inquiry share one themed responsive purchase panel', () => {
  const css = read(assets + 'css/vitrine.css');
  assert.match(product, /product-purchase-panel[\s\S]*?data-product-price[\s\S]*?@PrimaryInquiry/);
  assert.doesNotMatch(css, /product-purchase-panel\{[^}]*position:\s*(fixed|sticky)/);
  assert.match(css, /product-purchase-panel\{display:flex;flex-direction:column;gap:17px;background:var\(--primary-color\)/);
  assert.match(css, /product-key-specs\{background:color-mix/);
});
test('product purchase panel remains in normal document flow directly after key specs', () => {
  const css = read(assets + 'css/vitrine.css');
  const markup = product.split('@code {')[0];
  assert.match(markup, /product-key-specs[\s\S]*?<\/dl>[\s\S]*?class="product-purchase-panel"[\s\S]*?data-product-price[\s\S]*?@PrimaryInquiry/);
  assert.doesNotMatch(markup, /detail-mobile-bar/);
  assert.doesNotMatch(js, /initProductPurchaseDock|product-purchase-height/);
  assert.doesNotMatch(css, /product-purchase-height|product-purchase-panel\{[^}]*position:\s*(fixed|sticky)/);
});
test('sold product badges have a distinct red background in both catalog views', () => {
  const css = read(assets + 'css/vitrine.css');
  assert.match(card, /!Product.IsAvailable\) \{ <span class="compact-sold">فروخته شد<\/span>/);
  assert.match(css, /\.compact-product-states \.compact-sold\s*\{background:#b91c1c;color:#fff\}/);
});

test('storefront CSS and JS use framework content fingerprinted assets, not release notes', () => {
  const app = read('src/App/Server/GoldEx.Server/Components/App.razor');
  const code = read('src/App/Server/GoldEx.Server/Components/App.razor.cs');
  assert.ok(app.includes('href="@Assets["assets/vitrine/css/vitrine.css"]"'));
  assert.ok(app.includes('src="@Assets["assets/vitrine/js/vitrine.js"]"'));
  assert.doesNotMatch(app, /vitrine\.(css|js)\?v=/);
  assert.doesNotMatch(code, /AppVersion|AppReleaseService/);
});

test('homepage categories use stable names for backgrounds across stores', () => {
  const home = read(base + 'VitrineHome.razor');
  assert.match(home, /GetCategoryImageUrl\(cat\)/);
  assert.match(home, /\["النگو"\] = "bangles"/);
  assert.match(home, /\["پابند"\] = "anklets"/);
  assert.doesNotMatch(home, /Dictionary<Guid, string> CategoryPhotos/);
  for (const path of ['bangles.webp', 'anklets.webp']) {
    assert.ok(statSync(new URL('../../' + assets + 'images/categories/' + path, import.meta.url)).size > 10000);
  }
});
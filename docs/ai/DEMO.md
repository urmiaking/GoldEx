# Shared read-only enterprise demo (#290)

Demo is disabled by default. No schema migration, separate database, OTP, SMS provider or external CAPTCHA service is needed. The demo login also uses the local challenge after three failures; existing store login is unchanged.
An administrator creates an active store with slug demo and populates only fictitious data (including settings, names, contacts, photos, and opening balances). Never copy production customer data. The store GUID must be explicitly configured; no default-store fallback is allowed for demo sessions.

Configure the existing enterprise host:
- Demo__Enabled=true
- Demo__Host=demo.goldexsoft.ir
- Demo__StoreId=<GUID of the active demo store>
- Demo__DurationDays=7 (1–30)
- Route the demo hostname via HTTPS to the existing application with the correct Host header. Do not CDN-cache authentication responses or API data.

Registration: /Account/Demo. Valid Iranian mobile + locally generated PNG CAPTCHA (session-bound, single-use, 3-minute expiry); repeated numbers are allowed. Unverified mobile is a separate identity claim, never AppUser.PhoneNumber. Secure random credentials are used for server-side automatic sign-in after successful CAPTCHA registration, with a persistent cookie capped by the existing absolute demo expiry. The dashboard is opened directly; credentials are displayed only if automatic sign-in fails. After manual logout, a new demo can be requested. Demo role, store membership and absolute expiry are created in one transaction.

Access: DemoSignInManager and DemoAccessMiddleware validate role, expiry, exact host and sole store membership; the middleware pins StoreContext and allows only explicit DemoRead GET endpoints, selected WASM business pages and logout/assets. The exact public market-price hub transport is allowed (no business methods); tenant SmartTrayHub remains blocked. A stale authenticated demo login or logout clears the old identity cookie and redirects to a fresh login form, rather than permitting a write under a demo principal. Public market icons and active help articles are available; store app icons are pinned to the demo store. GoldExDbContext also refuses tracked writes for demo principals. Never grant Demo a normal business role or add blanket GET access. Keep SSR circuits, shared invoice links, integrations, store switching, settings mutations and user management closed unless separately audited.

The demo can open and print the same HTML invoice preview as the main app. It reads the pinned demo store and omits the share QR. Shared links and legacy customer QR redirects remain closed to demo sessions.

Before enabling publicly: verify signup with local CAPTCHA, login, logout, login again with the same browser session, price negotiation, page help, demo-only reads, forbidden writes (including direct API calls), expiry, ordinary user regression, and browser layout on mobile and desktop. Test against a non-production database. Review read endpoints and uploaded files for store isolation. Seed sufficient demo data manually. Landing CTA should only be deployed once the demo endpoint works.

Hourly cleanup (first run 30 seconds after startup) deletes only expired demo identities with exactly the Demo role, exactly one valid expiry/store claim, generated demo username, and sole membership of the configured active demo store. Rechecks occur in a serializable transaction before deleting the membership and Identity user. No demo store data or normal accounts are removed. Contact claims are deleted with the expired account. User-list creation dates come from UUIDv7 IDs, with unknown dates for legacy random GUIDs.

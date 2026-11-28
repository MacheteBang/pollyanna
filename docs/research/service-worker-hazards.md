# Service worker and manifest hazards

Research for #109 (map #107, "Pollyanna as an installable web app"). Researched November 28,
2026. The question: what are the current rules and hazards for a service worker and a web
app manifest in Pollyanna, and what strategy should it follow?

This note records facts and a recommendation. It decides nothing: every item under
"Decisions for Pollyanna" goes to the user and, once answered, into SPEC.md.

## Summary

- **Installing needs no service worker anywhere.** Chrome and Edge need HTTPS and a manifest
  with a name, 192 px and 512 px icons, `start_url` and a standalone-like `display`. Safari
  26 on iOS and iPadOS has no installability requirements at all. Firefox installs only on
  Windows (since 143) and on Android as a shortcut. The service worker is only for the fast
  app shell and the offline page.
- **Recommended strategy: cache only what is listed, and never a page.** Precache the
  public shell (CSS, JS, fonts, icons, a static offline page) under its versioned URLs.
  Send navigations to the network, using navigation preload, and show the offline page only
  when the network fails. Leave everything else alone: no `respondWith` for non-GET
  requests, `/live`, live refetches, `/auth/*`, pictures or other origins.
- **Sign-out has to clear the browser's copy.** `Clear-Site-Data: "storage"` (and possibly
  `"cache"`) on the sign-out response unregisters the worker and empties its caches. It
  only works if the response comes from the network, not through the worker. Avoid
  `"cookies"`, which wipes cookies across the whole registrable domain.
- **Releases reach installed apps on the next navigation** if `sw.js` stays at one URL,
  changes byte for byte with each release, and is never served stale. With no front-end
  build step, the simplest way to get that is a small endpoint that writes the release
  version and the shell's versioned URLs into `sw.js`.
- **Hazards for the user to decide** are listed at the end. The main ones: whether any
  private page may ever be cached, what sign-out clears, whether every signed-in page
  gets `Cache-Control: no-store`, how updates take over, whether a proxy's 502 counts as
  offline, and the iOS quirk that an installed app has its own sign-in.

## 1. Installability, late 2026

### Chrome and Edge (Chromium)

web.dev's criteria page ([install-criteria][webdev-criteria]) lists what Chrome requires
before it offers to install:

- HTTPS (or localhost).
- A manifest with `short_name` or `name`; `icons` including a 192 px and a 512 px icon;
  `start_url`; `display` of `fullscreen`, `standalone`, `minimal-ui` or
  `window-controls-overlay`; and `prefer_related_applications` absent or `false`.
- Engagement: at least one click or tap, and at least 30 seconds on the page, at any time.
- Not already installed.

No service worker is required:

- Chrome dropped the fetch-handler requirement for installing from the menu in Chrome 108
  (Android) and 112 (desktop) ([Revisiting Chrome's installability criteria][cr-criteria]).
  When that post was written the automatic prompt still wanted a fetch handler.
- In Chromium's current source, the error codes `NO_MATCHING_SERVICE_WORKER`,
  `NOT_OFFLINE_CAPABLE` and `SERVICE_WORKER_NOT_REQUIRED` are all marked `(DEPRECATED)`
  (`components/webapps/browser/installable/installable_logging.h`, last changed December
  19, 2024), and the current web.dev criteria list no service worker. So neither the menu
  nor the prompt needs one now.
- The icon check in the current source (`installable_evaluator.cc`) wants a PNG, SVG or WebP
  icon of at least 144 px, with `sizes` set and `purpose` including `any` or `maskable`
  (`kMinimumPrimaryIconSizeInPx = 144`). The 192 px and 512 px pair from web.dev is the safe
  target: it also covers the Android splash screen.

Install UI ([MDN: Making PWAs installable][mdn-installable], last modified October 6,
2026):

- **Chrome and Edge on desktop:** an install icon in the address bar, then a dialog with the
  name and icon. Desktop Edge can also install any site as an app, with or without a
  manifest.
- **Chrome on Android with Google Play services:** a **WebAPK**, a real entry in the
  launcher, app switcher and system settings. The manifest's `description` and
  `screenshots` turn the prompt into a larger app-store-style dialog, on Android only.
  Chromium's source says WebAPK manifests are stored on Chrome's WebAPK server, which
  is why manifest URLs with a user name or password can't become WebAPKs
  (`components/webapps/browser/android/webapps_utils.cc`, `IsUrlWebApkCompatible`).
  This happens between the browser and Google, not from Pollyanna, but it is worth knowing
  given §1's "self-hosted" goal.
- **Other Android browsers (Firefox, Edge, Opera, Chrome without Google Play):** a
  home-screen shortcut, badged with the browser's icon.

### Safari (iOS, iPadOS, macOS)

[WebKit Features in Safari 26.0][webkit-26] (September 15, 2025):

- "By default, every website added to the Home Screen opens as a web app" on iOS 26 and
  iPadOS 26. Users can turn off "Open as Web App" when adding it.
- "There are now zero requirements for 'installability' in Safari." A manifest is optional,
  and "if you define your icons in the manifest, they're used."
- "Home Screen web apps on iOS and iPadOS never required Service Workers."
- On macOS, File > Add to Dock (Safari 17, macOS Sonoma, September 2023) always opens
  the site as a web app.
- Since iOS 16.4, Chrome, Edge, Firefox and Orion on iOS can also add to the Home Screen
  from their Share menu ([MDN][mdn-installable]). web.dev's
  [installation prompt page][webdev-prompt] still says they can't, which is out of date.
- `beforeinstallprompt` doesn't exist on iOS, so the only "install" is the Share menu.

Pollyanna already has `apple-touch-icon.png` (180×180, linked at
`src/Pollyanna/Pages/Shared/_Tablecloth.cshtml:30`). Safari 26 prefers manifest icons when
they exist.

### Firefox

- **Windows:** Firefox 143 (September 16, 2025) added web apps: "sites that you can pin and
  run as simplified windows directly from the taskbar", not available for Microsoft Store
  installs ([Firefox 143 release notes][ff-143]). It uses a button in the address bar
  ("Add to taskbar"). MDN still says Firefox desktop doesn't install from a manifest, so
  how much of the manifest it reads is unverified. Check by hand.
- **macOS and Linux:** no install.
- **Android:** a browser-badged home-screen shortcut ([MDN][mdn-installable]).

### What this means for Pollyanna

A manifest alone (`name` "Pollyanna", `id`, `start_url` and `scope` all "/", `display`
"standalone", 192 px and 512 px PNG icons plus a 512 px `maskable` icon, and
`theme_color` and `background_color` from Tablecloth) makes Pollyanna installable everywhere
that installs at all. The map's destination is a home-screen icon, so the service worker
is a bonus.

Set `id` from the start. It defaults to `start_url`, and changing `start_url` without a
fixed `id` makes the browser see a different app ([MDN: id][mdn-id]; Manifest spec
"identity").

## 2. Session cookie, sign-out and shared devices

### What Pollyanna does today

- The session cookie is `__Host-pollyanna`: HttpOnly, Secure, SameSite=Lax, Path=/
  (`src/Pollyanna/Auth/SessionAuthenticationHandler.cs:15`, `:114-120`). Sign-out deletes
  the session row, ends the live connection and deletes the cookie (`:99-109`).
  `POST /auth/signout` then redirects to `/auth/signed-out`
  (`src/Pollyanna/Pages/Auth/SignOut.cshtml.cs:15-19`). No `Clear-Site-Data` is sent.
- Pages set no `Cache-Control` of their own. The ones that render an antiforgery token
  (any `<form>` from a tag helper) get `Cache-Control: no-cache, no-store` and
  `Pragma: no-cache` from ASP.NET Core's antiforgery (`DefaultAntiforgery.SetDoNotCacheHeaders`,
  dotnet/aspnetcore `src/Antiforgery/src/Internal/DefaultAntiforgery.cs:357-375`). A
  signed-in page without a form gets no `Cache-Control` at all.
- `/live` sends `no-cache,no-store` (`src/Pollyanna/Live/LiveEndpoint.cs:36`). Pictures
  send `private, max-age=300` (`src/Pollyanna/People/PictureEndpoint.cs:27`). Provider
  icons send `public, max-age=86400` (`src/Pollyanna/Auth/ProviderIconEndpoint.cs:24`).
- Static files come from `UseStaticFiles` (`src/Pollyanna/Program.cs:126`), ahead of
  authentication, so they're anonymous. The fallback policy requires sign-in for
  everything else (`Program.cs:92`).

### What a service worker cache can keep

- **The Cache API ignores HTTP caching headers.** "The caching API doesn't honor HTTP
  caching headers", and entries "don't expire unless deleted" ([MDN: Cache][mdn-cache],
  November 10, 2026). A worker that calls `cache.put` on a `no-store` page keeps it anyway.
  `no-store` protects the HTTP cache only. It does nothing for a worker that caches pages
  on its own.
- So the only sure way to keep nothing private is to **cache only a fixed list of public
  URLs** and never put a response into a cache just because it was fetched. That list is
  CSS, JS, fonts, icons, the manifest and the offline page.
- Cached signed-in HTML would also hold a stale antiforgery token tied to whoever was signed
  in. A different person signing in on the same device could see the first person's page
  (a pairing, behind the bow) and get a 400 when posting from it.

### Clearing on sign-out

[Clear-Site-Data][csd-spec] (W3C Editor's Draft, November 10, 2023) and
[MDN][mdn-csd] (November 21, 2025):

- `"storage"` clears localStorage, sessionStorage and IndexedDB, **unregisters every
  service worker** for the origin, and deletes "any other script-accessible storage", so the
  Cache API too (spec §4.2.5).
- `"cache"` clears the HTTP cache. Browser compatibility data (mdn/browser-compat-data,
  `http/headers/Clear-Site-Data.json`): Chrome 127+ is marked partial ("some requests may
  still be taken from the cache", and "may cause seconds-long hangs"). Firefox supports it
  from 138, Safari from 17.
- `"cookies"` "applies to the whole registered domain, including subdomains". If Pollyanna
  ran at `pollyanna.family.example`, it would also sign the family out of anything else on
  `family.example`, including an identity provider at `id.family.example`. **Don't send
  `"cookies"`**: sign-out already deletes Pollyanna's own cookie.
- `"executionContexts"` (reload every tab) is gone from Safari (removed in 18.3) and never
  shipped in Chrome. Don't rely on it.
- The header works over HTTPS only. Support: Chrome 61, Firefox 63, Safari 17 (baseline
  since September 2023).
- **The header is ignored on responses a service worker supplies** (spec §5.2). If the
  worker calls `respondWith(fetch(request))` for the sign-out POST, the browser never acts
  on the header. The worker must not call `respondWith` for the sign-out request (or for
  any non-GET), so it goes to the network and the header counts.
- The spec suggests the worker's own update check as a "kill switch": the browser fetches
  `sw.js` from the network roughly every 24 hours or on navigation, so a `Clear-Site-Data`
  on that response can remove a broken worker.

Unregistering on sign-out isn't a loss: the next page load registers the worker again and
refills the public shell.

### Back/forward cache

Since its 2025 rollout, Chrome lets `no-store` pages into the back/forward cache but
"will evict a page from the bfcache on changes to cookies", so Back after sign-out doesn't
restore a private page ([Chrome: bfcache and Cache-Control: no-store][cr-bfcache], updated
September 9, 2025). Pollyanna's script already handles `pageshow`
(`src/Pollyanna/wwwroot/js/site.js:857`). This is a reason to keep `no-store` on every
signed-in page, not only the ones with forms.

### iOS: an installed app has its own storage

A WebKit engineer wrote that "Home Screen apps are created as isolated entities without
shared state with the browser" (WebKit bug [181849][wk-181849], February 1, 2022, still
open). In practice someone signed in in Safari has to sign in again inside the installed
app. The OIDC redirect leaves Pollyanna's origin, out of scope, and should come back into
the app. Browsers show their own address bar for out-of-scope pages and don't block them
([MDN: scope][mdn-scope]). Developer reports over the years differ on whether iOS brings the
callback back into the app or into Safari, so **this needs a by-hand check on iOS 26 with
each kind of provider**.

On storage lifetime: Safari's 7-day cap on script-writable storage ("Service Worker
registrations and cache") counts days of use separately for Home Screen apps, which "are not
part of Safari" ([WebKit, March 24, 2020][wk-itp]). Since Safari 17 a standalone app shares
the origin's quota, and WebKit can evict an origin's data as a whole
([WebKit: Updates to storage policy][wk-storage], August 10, 2023). The shell has to be
re-fetchable at any time, which a precache always is.

## 3. `/live`, live refetches and form posts

When a fetch handler doesn't call `respondWith`, the request goes to the network as if the
worker weren't there (Service Workers spec, Handle Fetch). So the safe way is for the
handler to **return early** for everything it doesn't own. The following must stay out:

- **`GET /live`** (`text/event-stream`, `src/Pollyanna/Live/LiveEndpoint.cs:23-40`). The
  `EventSource` request goes through the worker's fetch event like any other subresource.
  Passing it through `respondWith(fetch())` would put a never-ending stream behind the
  worker's lifetime and buffering, for no gain. Answering it from a cache would be wrong:
  it's per session. Skip it by path.
- **Live refetches**: `fetch(location.href, { headers: { "Pollyanna-Live": … }, redirect:
  "manual", cache: "no-store" })` (`site.js:806-808`). They're GETs of page URLs, so a
  careless "cache GETs" rule would catch them. The script reads `response.type ===
  "opaqueredirect"` to notice a move (`site.js:810`). Skip any request with the
  `Pollyanna-Live` header, and any request that isn't a navigation or on the shell list.
- **Form posts**, plain and scripted. The scripted send uses `redirect: "manual"` and the
  `Pollyanna-Tab` header (`site.js:254-255`). Antiforgery uses the `pollyanna-af` cookie
  with SameSite=Strict (`Program.cs:93-98`). Skip every non-GET. That also keeps
  `Clear-Site-Data` working on sign-out (§2).
- **`/auth/*` and the provider callback paths**: redirects with cookies on the way. A
  navigation passed through to the network is fine. They must never be cached.
- **Pictures** (`/people/{id}/picture`, private and per viewer) and **other origins**
  (profile pictures from providers' hosts, §1). Leave them to the HTTP cache.

A precache-list design gets all of this by default: the handler answers only (a) URLs on its
list and (b) navigations it passes to the network, with the offline page as the fallback.
Everything else returns without `respondWith`.

## 4. Releases and staying current

### How a new worker arrives

- The browser checks for a new `sw.js` on every navigation in scope, and on functional
  events if it hasn't checked in 24 hours ([web.dev: service worker lifecycle][webdev-life]).
  By default (`updateViaCache: "imports"`) the main script's update request uses cache mode
  `no-cache`, so it is revalidated with the server and a stale HTTP cache can't hold it back.
  Once a registration is stale (more than 86,400 seconds since its last check), imports are
  revalidated too (Service Workers spec, Editor's Draft November 23, 2026, "Update" and
  "fetch hook").
- The update request carries `Service-Worker: script`. Its redirect mode is `"error"`, and
  the response must have a JavaScript MIME type. **`sw.js` must never redirect.** If it
  went through the fallback sign-in policy (`Program.cs:92`), a signed-out update check
  would redirect to `/auth/login` and fail. A static file or an `AllowAnonymous` endpoint
  avoids that.
- A worker counts as updated only if it's byte-different. web.dev says imported scripts are
  "being extended" to count, so **put the release version in `sw.js` itself** and avoid
  `importScripts`.
- The new worker installs, then **waits** until no page uses the old one. "Refreshing the
  page isn't enough", because during a refresh the old worker still controls the page.
  `skipWaiting()` makes it take over at once, at the cost that "your new service worker is
  likely controlling pages that were loaded with an older version"
  ([web.dev][webdev-life]).
- Don't rename `sw.js` per release. Changing its URL "is usually bad practice". Update it in
  place ([web.dev][webdev-life]). The same goes for the manifest: changing its URL can stop
  browsers from updating the app ([web.dev: manifest updates][webdev-manifest]).

### Manifest updates

Chrome rechecks the manifest at most once every 24 hours, when the app launches. Desktop
applies changes after every window closes and doesn't support icon changes yet. Android
rebuilds the WebAPK once the app is closed and the phone is charging on Wi-Fi, and backs off
to every 30 days if it can't fetch the manifest ([web.dev: manifest updates][webdev-manifest]).
A renamed app or a new icon reaches phones slowly. Pick the manifest's fields carefully the
first time.

### Versioned asset URLs without a build step

- Today Pollyanna versions its CSS and JS with `asp-append-version`
  (`_Tablecloth.cshtml:28`, `:31`): `?v=<hash>` on the URL, served by `UseStaticFiles`.
  It sends `ETag`, `Last-Modified` and `Content-Type`, no `Cache-Control`
  ([Microsoft Learn: static files][ms-static], updated November 11, 2026). The server
  ignores the query, so **an old `?v=` URL still returns the new file**.
- `MapStaticAssets` (shared framework, build-time, no front-end tooling) fingerprints every
  `wwwroot` file with a SHA-256 hash. It serves fingerprinted URLs with
  `Cache-Control: max-age=31536000, immutable` and everything else with
  `Cache-Control: no-cache` plus a content `ETag` (dotnet/sdk
  `src/StaticWebAssetsSdk/Tasks/DefineStaticWebAssetEndpoints.cs:199-211`). Moving to it is
  optional. It would give `sw.js` and `manifest.webmanifest`, which must keep fixed URLs,
  `no-cache` for free. Fonts, icons and CSS would get immutable caching. It is its own
  change, though.
- The worker needs its precache list of the shell's versioned URLs to match the pages in
  each release. Two ways that need no build step:
  1. **A `/sw.js` endpoint** (anonymous, `text/javascript`, `Cache-Control: no-cache`) that
     writes the app version and each shell file's versioned URL into a script template. It
     asks the same file-version provider `asp-append-version` uses. One source of truth,
     and the script changes byte for byte with each release.
  2. **A static `wwwroot/sw.js`** with a version constant that the release process bumps,
     and that precaches the plain URLs. It's simpler, but the list and the pages can drift
     apart, and a forgotten bump means no update.
- With navigations always going to the network, a page always comes from the current
  release. A worker that is a release behind can then only serve an older copy of a shell
  file the page doesn't ask for, because the URLs differ. So **`skipWaiting()` plus
  `clients.claim()` is low-risk for Pollyanna**. The worst case, a page from the old
  release fetching a file the new cache lacks, falls through to the network, which is what
  happens today without a worker. Deleting the old caches in `activate` keeps one copy.

### Never stuck on an old version

- `sw.js` and the manifest with `no-cache` (or `MapStaticAssets`) and never
  `immutable`/long `max-age`. The spec notes "the user agent obeys Cache-Control header's
  max-age value in the network layer" for update checks that aren't `no-cache`.
- Network-only navigations: the HTML is never older than the server.
- A kill switch: if a bad worker ships, the next `sw.js` can be a no-op that unregisters
  itself, or its response can carry `Clear-Site-Data: "storage"` (§2).
- Operators: a proxy or CDN in front must not cache `sw.js` or the manifest longer than
  the app says. That belongs in DEPLOYMENT.md, with the troubleshooting entry the map lists
  ("the installed app shows an old version").

## 5. Offline fallback page

- Recipe ([web.dev: offline fallback page][webdev-offline], September 24, 2020): precache
  `offline.html` in `install`. For `request.mode === "navigate"`, use the navigation-preload
  response, or `fetch`, and on a thrown network error return the cached page.
- "If fetch() returns a valid HTTP response with a response code in the 4xx or 5xx range,
  the catch() will NOT be called." A proxy answering **502/503/504 while the container is
  down or restarting for an upgrade** is not "offline". The family sees the proxy's error
  page, not Pollyanna's. Treating those statuses as offline too is a decision (below).
- **Navigation preload** starts the network request while the worker boots. Supported in
  Chrome 59, Edge 18, Firefox 99 and Safari 15.4 ([web.dev: navigation preload][webdev-np]).
  Enable it in `activate`, and always use `event.preloadResponse`: "Don't enable navigation
  preload then forget to use it", or navigations go out twice. Preload requests carry
  `Service-Worker-Navigation-Preload: true`. Pollyanna can ignore that header, since it
  serves the same page either way.
- With network-only navigations, the worker adds almost nothing to an online page load:
  preload hides its start-up, and nothing is read from a cache. The speed-up comes from the
  shell (CSS, JS, fonts) served cache-first under versioned URLs.
- The offline page should be a static file with no personal content and no antiforgery
  token. It should also work without script (§11), carry its own styles or the cached
  `tablecloth.css`, and say Pollyanna can't be reached. "Retry" can be a plain link to `/`.

## 6. How ASP.NET Core serves `sw.js` and `manifest.webmanifest`

- **Content types:** ASP.NET Core's `FileExtensionContentTypeProvider` maps `.webmanifest`
  to `application/manifest+json` and `.js` to `text/javascript` (dotnet/aspnetcore
  `src/Middleware/StaticFiles/src/FileExtensionContentTypeProvider.cs:150`, `:348`), so both
  work out of the box from `wwwroot`. A `/sw.js` endpoint sets `text/javascript` itself. A
  worker script without a JavaScript MIME type is rejected (Service Workers spec §6.6).
- **Scope:** a worker's default and maximum scope is its own directory. A broader scope
  needs `Service-Worker-Allowed` on the script ([MDN: register][mdn-register], October 12,
  2026). Pollyanna runs at the root of its host with no path base (map #107), so `/sw.js`
  with scope `/` needs **no `Service-Worker-Allowed` header**.
- **Credentials:** the manifest is fetched with `mode: "cors"` and credentials mode from the
  link's `crossorigin` attribute. With no attribute that is `"same-origin"`, so cookies go
  along for a same-origin manifest (HTML Standard, link type "manifest", CORS settings
  attribute credentials mode). Browsers may also fetch the manifest with no page, such as
  Chrome's update check and the WebAPK server. **The manifest must be anonymous and the
  same for everyone.** From `wwwroot` it already is (`UseStaticFiles` runs before
  authentication, `Program.cs:126-128`).
- **CSP:** the current policy, `default-src 'self'` (`src/Pollyanna/Infrastructure/Middleware.cs:29`),
  covers a same-origin worker. `worker-src` falls back through `child-src` and `script-src`
  to `default-src` ([MDN: worker-src][mdn-worker-src]). It covers a same-origin manifest too.
  No change is needed. An inline registration script would break CSP, so register from
  `site.js`.
- **Headers to set explicitly** under `UseStaticFiles`, which sends no `Cache-Control`:
  `Cache-Control: no-cache` on `/sw.js` and `/manifest.webmanifest`. Without it, browsers and
  proxies may use heuristic freshness from `Last-Modified`.
- **Fingerprinting:** never fingerprint or `?v=` the `sw.js` URL or the manifest link. Their
  URLs are their identity (§4).
- **Registration:** from `site.js`, only if `"serviceWorker" in navigator`, on every page
  (signed in or not), so the shell and offline page are ready before anyone signs in. Pages
  keep working with no script and no worker.

## Decisions for Pollyanna

Each of these goes to the user, one at a time, then into SPEC.md:

1. **Is any private page ever cached?** The recommendation is no: only a fixed list of
   public files is cached, and navigations always go to the network. Anything else (for
   example, a read-only offline copy of the event page) means deciding what a shared or
   switched device may show, and conflicts with §5.2, ADR-0001 and §16.
2. **What sign-out clears.** The recommendation is `Clear-Site-Data: "storage"` on
   `POST /auth/signout` and account deletion. Adding `"cache"` is a choice: Chrome marks
   it partial and it may hang for seconds. `"cookies"` is out, because it reaches the whole
   registrable domain. The worker must never answer non-GET requests, or the header is
   ignored.
3. **`Cache-Control: no-store` on every signed-in page**, not only those that happen to
   carry an antiforgery token. Today a signed-in page without a form has no
   `Cache-Control`.
4. **How a new release takes over.** The recommendation is `skipWaiting()` plus
   `clients.claim()`, with no forced reload. The other choice is waiting until every window
   closes, which can leave an installed app a release behind for days.
5. **How `sw.js` learns the release and its precache list.** A `/sw.js` endpoint built
   from the file-version provider (recommended), or a static file bumped by hand. A related
   choice is whether to move from `UseStaticFiles` to `MapStaticAssets`.
6. **What counts as offline.** Only network errors (the standard recipe), or also
   502/503/504 from the proxy, so the branded page shows during an upgrade or outage.
7. **The iOS sign-in.** Installed Home Screen apps have their own cookies. Accept "sign in
   again inside the app", and check by hand that each kind of provider's redirect returns
   into the app on iOS 26.
8. **Manifest identity and fields that are slow to change:** `id: "/"` fixed for good, the
   name, icons (192, 512, maskable 512) and colors. Chrome desktop doesn't update icons, and
   Android rebuilds the WebAPK only now and then.
9. **The proxy in front.** What DEPLOYMENT.md tells operators about not caching `sw.js` and
   the manifest, and the "old version" troubleshooting entry.

## Sources

- W3C Service Workers, Editor's Draft November 23, 2026: <https://w3c.github.io/ServiceWorker/>
  (registration staleness and `updateViaCache`; §6.5 path restriction; §6.6 script
  request; "fetch hook" cache mode; Handle Fetch).
- W3C Web Application Manifest, Editor's Draft: <https://w3c.github.io/manifest/> (identity,
  processing).
- W3C Clear Site Data, Editor's Draft November 10, 2023:
  <https://w3c.github.io/webappsec-clear-site-data/>
- HTML Standard, link type "manifest" and CORS settings attributes:
  <https://html.spec.whatwg.org/multipage/links.html#link-type-manifest>,
  <https://html.spec.whatwg.org/multipage/urls-and-fetching.html#cors-settings-attribute-credentials-mode>
- Chromium source: `components/webapps/browser/installable/installable_logging.h`,
  `installable_logging.cc`, `installable_evaluator.cc`,
  `components/webapps/browser/android/webapps_utils.cc`.
- dotnet/sdk `src/StaticWebAssetsSdk/Tasks/DefineStaticWebAssetEndpoints.cs` (last changed
  June 18, 2026); dotnet/aspnetcore `src/Antiforgery/src/Internal/DefaultAntiforgery.cs`,
  `src/Middleware/StaticFiles/src/FileExtensionContentTypeProvider.cs`.
- mdn/browser-compat-data `http/headers/Clear-Site-Data.json`.

[webdev-criteria]: https://web.dev/articles/install-criteria
[cr-criteria]: https://developer.chrome.com/blog/update-install-criteria
[mdn-installable]: https://developer.mozilla.org/en-US/docs/Web/Progressive_web_apps/Guides/Making_PWAs_installable
[webkit-26]: https://webkit.org/blog/17333/webkit-features-in-safari-26-0/
[webdev-prompt]: https://web.dev/learn/pwa/installation-prompt
[ff-143]: https://www.firefox.com/en-US/firefox/143.0/releasenotes/
[mdn-id]: https://developer.mozilla.org/en-US/docs/Web/Progressive_web_apps/Manifest/Reference/id
[mdn-cache]: https://developer.mozilla.org/en-US/docs/Web/API/Cache
[csd-spec]: https://w3c.github.io/webappsec-clear-site-data/
[mdn-csd]: https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Clear-Site-Data
[cr-bfcache]: https://developer.chrome.com/docs/web-platform/bfcache-ccns
[wk-181849]: https://bugs.webkit.org/show_bug.cgi?id=181849
[mdn-scope]: https://developer.mozilla.org/en-US/docs/Web/Progressive_web_apps/Manifest/Reference/scope
[wk-itp]: https://webkit.org/blog/10218/full-third-party-cookie-blocking-and-more/
[wk-storage]: https://webkit.org/blog/14403/updates-to-storage-policy/
[webdev-life]: https://web.dev/articles/service-worker-lifecycle
[webdev-manifest]: https://web.dev/articles/manifest-updates
[ms-static]: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/static-files?view=aspnetcore-11.0
[webdev-offline]: https://web.dev/articles/offline-fallback-page
[webdev-np]: https://web.dev/blog/navigation-preload
[mdn-register]: https://developer.mozilla.org/en-US/docs/Web/API/ServiceWorkerContainer/register
[mdn-worker-src]: https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Content-Security-Policy/worker-src

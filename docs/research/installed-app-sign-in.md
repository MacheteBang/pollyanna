# Signing in from an installed app

Research for #108 (map #107), November 28, 2026. The question: how OIDC sign-in,
sessions and email links behave when Pollyanna is opened from the home screen in
standalone mode on iOS Safari and Android Chrome, with desktop Chrome/Edge as a
check, and what Pollyanna should do about it without loosening §3.

Every claim below is tied to a source. Where the only sources are third-party
write-ups or bug reports that never got a first-party answer, the text says so.
Those points go in the real-device checklist at the end.

## What Pollyanna does today (from the code)

These details decide most of the answers below:

- Sign-in is a plain top-level redirect: `/auth/login` (or `/auth/login/<key>`)
  sends the browser to the provider. The provider then redirects back to
  `/auth/callback[/<key>]` with `response_mode=query`, so the callback is a
  top-level GET (`src/Pollyanna/Auth/ProviderSchemes.cs`). No popups and no
  script are involved.
- The OIDC correlation and nonce cookies are `SameSite=Lax`, `Secure`. They are
  set before the redirect and must still be there when the callback arrives.
- The session cookie is server-set, `HttpOnly`, `Secure`, `SameSite=Lax`, and
  persistent: it carries an `Expires` (the 30-day sliding expiry of §3), so it
  is not a browser-session cookie
  (`src/Pollyanna/Auth/SessionAuthenticationHandler.cs`).
- The layout already has `<link rel="apple-touch-icon">` but no manifest.
- The app always runs at the root of its host (map #107), so a manifest `scope`
  of `/` covers every Pollyanna URL, `/auth/callback` included. The identity
  providers (a self-hosted provider at, say, `id.pollyanna.example`, and
  `accounts.google.com`) are always on another origin, so they are always out of
  scope.

## The rules that apply everywhere (W3C manifest spec)

From the Web Application Manifest Working Draft of November 18, 2026
([W3C TR](https://www.w3.org/TR/appmanifest/), which warns that it "is not
stable"):

- **Out of scope is allowed, and must show the URL.** "Nothing prevents an
  application context from navigating to a URL that is outside of the manifest's
  navigation scope". When the document is out of scope, "the user agent SHOULD
  show a prominent UI element indicating the URL or at least its origin". User
  agents "are no longer required or allowed to block off-scope navigations".
  The spec says blocking them "broke some sites that navigate to an off-scope
  URL (e.g., to perform third-party authentication)". That is exactly
  Pollyanna's case.
- **What exactly happens out of scope is up to the browser.** For a navigation
  in an existing app window, "If the URL is not within scope, the resulting
  behavior is implementation-defined." So platform behavior below comes from
  vendor sources, not the spec.
- **Display modes fall back** `fullscreen → standalone → minimal-ui → browser`.
  `browser` is the default when `display` is missing or invalid.
- **Scope** defaults to the start URL with its filename, query and fragment
  removed. The spec recommends declaring it.

The reason for the URL bar is security: it "ensures that users are always aware
of which origin they are interacting with". The spec admits that an installed
app could still spoof it (§5.1). Matt Giuca's comments on
[w3c/manifest#747](https://lists.w3.org/Archives/Public/public-webapps-github/2018Dec/0133.html)
(December 5, 2018) name fake OAuth pages as "the main attack vector". This is
why the provider's origin should stay visibly out of scope and should not be
pulled into the app (see "What not to do").

## Question 1: where does the provider page open, and where does the callback land?

### iOS and iPadOS (Home Screen web app)

- **Out-of-scope pages open in Safari View Controller.** Apple's WWDC23 session
  [*What's new in web apps*](https://developer.apple.com/videos/play/wwdc2023/10120/)
  (June 2023) says: "In Home Screen web apps on iOS, links outside the scope
  will open in Safari View Controller." In other words, an in-app browser sheet
  with the URL shown and a Done button, not the standalone window itself and not
  the Safari app.
- **This replaced the old "opens in Safari, can't come back" behavior.**
  [WebKit bug 187198](https://bugs.webkit.org/show_bug.cgi?id=187198)
  ("External URLs cannot redirect back to 'Add to homescreen' apps", filed June
  2018) was closed in February 2022 by Brent Fulgham (Apple): "This should now be
  fixed in shipping software". The fix was made outside WebKit, and the bug
  gives no details. Nick Doty's comment on w3c/manifest#399
  ([May 27, 2020](https://lists.w3.org/Archives/Public/public-webapps-github/2020May/1406.html))
  describes the iOS 12.2+ model as "a shared navigation context" (a mini in-app
  browser) that "separates storage in the PWA and its in-app browser from the
  Safari browser". He frames this as his understanding, not as a confirmed fact.
- **What Apple has not documented** is whether the callback that comes back into
  scope (`/auth/callback`) is handed back to the standalone window or finishes
  inside the sheet. Apple also hasn't said whether the sheet shares the web
  app's cookie jar (Doty's understanding is that it does). Two things depend on
  that jar:
  - The correlation and nonce cookies were set in the standalone window before
    the redirect. If the sheet couldn't see them, every sign-in from the
    installed app would land on "Sign-in didn't work".
  - The session cookie is set by the callback response. If it were set in a
    jar the standalone window doesn't read, the person would be signed in
    inside the sheet only.

  Third-party reports from developers (for example progressivewebapps.com's iOS
  guide) say the callback stays in the sheet. On that account the person ends
  up looking at Pollyanna inside the sheet, taps Done, and is back on the page
  they left. That page still shows the sign-in chooser until it is reloaded.
  None of this is first-party: **real-device test**.
- **Apple's suggested way around it needs script.** In the same WWDC23 session:
  "Links loaded through window.open will always open in the web app regardless
  of scope … If you want to ensure your OAuth flows do not open in the user's
  default browser, you can use window.open." The talk also says macOS keeps
  "OAuth on a third-party domain … in your web app … through heuristics". The
  context of both lines is macOS ("Add to Dock"). Whether `window.open` behaves
  the same in an iOS Home Screen web app is not stated: **real-device test**.
- **Since iOS 26, any site added to the Home Screen opens as a web app** by
  default, manifest or not, unless the person turns off "Open as Web App" in the
  add sheet
  ([WebKit, Safari 26.0 features](https://webkit.org/blog/17333/webkit-features-in-safari-26-0/),
  September 15, 2025). Without a manifest, the scope is "the host of the webpage
  used to create the web app" (WWDC23). So family members on iOS 26 who add
  Pollyanna to the Home Screen today already get standalone mode and this
  sign-in behavior. A manifest doesn't introduce the issue. It only pins the
  scope to `/` (otherwise iOS may take it from the page being viewed when it was
  added).

### Android (Chrome, WebAPK)

- An installed Chrome PWA on Android is a WebAPK. Out-of-scope pages show "a
  URL bar at the top", meaning the page is loaded in a Custom Tab, per Glenn
  Hartmann (Chrome) on w3c/manifest#989
  ([September 6, 2024](https://lists.w3.org/Archives/Public/public-webapps-github/2024Sep/0127.html)).
  This is a mailing-list statement by a Chrome engineer, not a docs page.
- Chrome documents the general rule for a standalone PWA that navigates to
  another origin: users "are shown a window UI indicating that they are moving
  outside of the PWA experience" ([Scope
  extensions](https://developer.chrome.com/docs/capabilities/scope-extensions),
  undated). Navigation continues in the same app window, so when the provider
  redirects back to `/auth/callback` (in scope) the URL bar disappears and the
  person is in the app, signed in. Chrome's docs don't spell out the "returns
  to the app" part. It follows from the out-of-scope UI being a toolbar on the
  same window. Quick **real-device check**.
- Cookies: the WebAPK runs in Chrome, on the same profile. No first-party page
  I found states outright that an installed PWA shares the browser profile's
  cookie jar. It is the long-standing behavior, but it's worth confirming on the
  device.

### Desktop Chrome and Edge

- Same rule: the provider page opens inside the app window with an "out of
  scope" bar that shows the origin
  ([Chrome docs](https://developer.chrome.com/docs/capabilities/scope-extensions)).
  The callback is in scope, so the bar goes away and the window is signed in.
- The app window uses the browser profile, so someone already signed in to
  Pollyanna in the browser is signed in in the app (**quick check**).

## Question 2: does Google refuse any of these as an embedded browser?

- Google's policy ([OAuth 2.0
  Policies](https://developers.google.com/identity/protocols/oauth2/policies),
  last updated August 5, 2026): "A developer must not direct a Google OAuth 2.0
  authorization request to an embedded user-agent under the developer's
  control". Embedded user-agents include "software libraries that allow a
  developer to insert arbitrary scripts", and "All browsing environments must
  allow the user to verify the current connection to the Google OAuth server".
- Google's announcement ([Google Developers Blog, June 29,
  2021](https://developers.googleblog.com/2021/06/upcoming-security-changes-to-googles-oauth-2.0-authorization-endpoint.html))
  names the non-compliant ones: "Embedded webviews implementing or extending
  Android WebView" and those "implementing or extending WKWebView, or the
  deprecated UIWebView". The alternatives it recommends are the OS default
  handling, "Android Custom Tabs" and "SFSafariViewController". These requests
  fail with `disallowed_useragent`, and `disallow_webview=true` on the
  authorization URL forces the check, which is handy for testing.
- Applied to Pollyanna:
  - **iOS Home Screen web app:** the provider page opens in Safari View
    Controller (Apple, above), which is one of Google's named alternatives. It
    shows the URL, and no developer controls it. It should be allowed.
  - **Android WebAPK:** the provider page is shown by Chrome in a Custom Tab-like
    view. That's allowed.
  - **Desktop app windows:** Chrome itself, with the origin shown. Allowed.
  - None of these is "an embedded user-agent under the developer's control":
    Pollyanna ships no native code. No source I found reports
    `disallowed_useragent` for installed PWAs. Still, Google enforces this with
    user-agent heuristics it doesn't publish, so the iOS case is worth one
    **real-device test** with `disallow_webview=true`.
- **The real risk is somewhere else: email links.** A mail or chat app that
  opens links in its own WKWebView or Android WebView (not Safari View
  Controller or a Custom Tab) is exactly what Google blocks. A family member
  who taps a §15 email link in such an app and has to sign in with Google gets
  `disallowed_useragent`. This has nothing to do with installing Pollyanna, and
  Pollyanna can't fix it from the server. A self-hosted provider has no such
  policy and works there. This is worth a line in DEPLOYMENT.md or the help
  text, not in the manifest.

## Question 3: sessions on iOS

- **Separate jar, so sign in again after installing on iOS.** "Home Screen web
  apps have a standalone, app-like experience on iOS, with separate cookies and
  storage from the browser" (WWDC23). web.dev's PWA course says the same: "Each
  installation has its own isolated storage and is treated as a different
  application" ([Learn PWA:
  Installation](https://web.dev/learn/pwa/installation)).
- **macOS copies cookies, iOS doesn't (as far as anyone has documented).** On
  macOS Sonoma and later, "When a user adds a website to their Dock, Safari will
  copy the website's cookies to the web app"
  ([WebKit, WWDC23 news](https://webkit.org/blog/14205/news-from-wwdc23-webkit-features-in-safari-17-beta/)).
  A request to do the same on iOS,
  [WebKit bug 257786](https://bugs.webkit.org/show_bug.cgi?id=257786) (June
  2023), was moved to Apple's internal tracker in August 2023. No Apple source
  says it shipped. So on iOS, expect one more sign-in the first time the
  installed app is opened. Whether iOS 26 copies cookies is a **real-device
  test**.
- **The 30-day session is not cut short by ITP.** John Wilander (Apple) on
  [WebKit bug 237350](https://bugs.webkit.org/show_bug.cgi?id=237350) (March
  2022): "Non CNAME-cloaked server-set cookies and HTML storage should not be
  deleted for the main domain of Home Screen web apps". On a server-set
  `HttpOnly` cookie with a 28-day expiry: "Yes" (it's honored), and "In shipping
  software, there's no cap on the expiry of server-set first-party cookies".
  The 7-day cap applies to cookies set by script and to third-party CNAME-cloaked
  responses. Pollyanna's session cookie is neither, as long as the operator
  serves Pollyanna from its own host. The 2020 ITP post adds that "Web
  applications added to the home screen are not part of Safari and thus have
  their own counter of days of use" and "We do not expect the first-party in
  such a web application to have its website data deleted"
  ([WebKit, March 24, 2020](https://webkit.org/blog/10218/full-third-party-cookie-blocking-and-more/)).
  That 7-day deletion of script-writable storage does matter for the service
  worker cache on the map (its own ticket), but not for the session.
- **A known iOS bug loses *session* cookies.**
  [WebKit bug 272325](https://bugs.webkit.org/show_bug.cgi?id=272325),
  "REGRESSION (iOS 17.x): Session cookies being reset randomly in a Home Screen
  web app" (April 2024, still NEW at its last update on November 21, 2024, with
  a report on iOS 18.1). The reporter saw session cookies lost when the app was
  closed. Apple couldn't reliably reproduce it. Pollyanna's cookie has an
  `Expires`, so in the browser's sense it is a persistent cookie, not a session
  cookie, and the bug as described shouldn't apply. Whether a person stays
  signed in after force-quitting and relaunching is a **real-device test**.

## Question 4: email links (§15)

| Platform | Where a link from an email opens | Source and confidence |
|---|---|---|
| iOS / iPadOS | The default browser (Safari), **never** the Home Screen web app. Safari has its own cookie jar, so the person may have to sign in there even though the installed app is signed in. | Apple, WWDC23: "Since links from email will open in the default browser, this will not automatically sign users in to the web app that they already have." (The talk is about macOS, but iOS has no web-app link capturing at all.) |
| Android | Probably the installed app: a WebAPK registers intent filters for its scope, so "the app will be opened, rather than opening within a browser tab" ([web.dev, WebAPKs](https://web.dev/articles/webapks), undated). But mail apps can open links in their own in-app browser first (Gmail's "open web links in Gmail"), and Android 12+ link verification rules may affect unverified filters. I found no source for the current behavior from Gmail. | **Real-device test.** Either way the cookie jar is Chrome's, so the person is signed in wherever it opens (if it's Chrome or a Chrome Custom Tab). |
| Desktop Chrome / Edge | From Chrome 139 (Windows, Mac, Linux), a link click "selects the installed PWA if available otherwise opens the target in a browser tab", unless the user opted out in the app's settings ([Navigation management into installed PWAs](https://developer.chrome.com/docs/capabilities/pwa-navigation-management), August 19, 2025). The page talks about links clicked in the browser. It doesn't say whether links handed to Chrome by a desktop mail client are captured the same way. | Chrome docs for browser-tab clicks. **Check** a mail-client link. The jar is shared, so the person is signed in either way. |

So only iOS has a sign-in cost: the email opens Safari, and Safari may need its own
sign-in. That is a fact of iOS, not something Pollyanna can change from the server.
Apple's suggested fix is a one-time code in the email. That would be a second way
to authenticate, which §3 ("The only way to authenticate is OpenID Connect", "No
local passwords and no fallback login") rules out. Emails could also carry a
"link to the app" hint, but iOS offers nothing to open a Home Screen web app
from a link.

## Question 5: what would make it smoother without loosening §3

Recommendations, roughly in order of value:

1. **`"scope": "/"`, `"start_url": "/"`, `"display": "standalone"`.** The app
   runs at the root of its host, so this puts every Pollyanna URL, the callbacks
   included, in scope. The provider is always out of scope, which is what both
   the spec's security reasoning and Google's "allow the user to verify the
   current connection" want. Pinning the scope matters most on iOS 26, where
   without a manifest the scope comes from whatever page was open when the
   person added it. Avoid `fullscreen`: it hides the status bar and gains
   nothing here. `minimal-ui` buys a back button, but Pollyanna has its own
   navigation, and the spec's fallback chain makes `standalone` the safer
   choice.
2. **Keep the plain-redirect flow as it is.** §3 already does what all three
   platforms support best: a top-level redirect, `response_mode=query`, `Lax`
   cookies, no popup, no script. Nothing in the sources argues for changing
   PKCE, `state`, `nonce` or the cookie attributes for installed apps.
3. **Keep the session cookie server-set, `HttpOnly` and persistent (with
   `Expires`).** This is what keeps the 30-day session safe from ITP's 7-day cap
   (Wilander) and probably from the iOS session-cookie bug. Pollyanna does this
   already. Write it down as a rule so a later change doesn't swap it for a
   browser-session cookie or move any auth state into script storage. On macOS,
   cookies (but nothing else) are copied when the app is added to the Dock
   (WWDC23).
4. **Decide what to do about iOS after the device test, not before.** If the
   callback does finish inside the Safari View Controller sheet, the options
   are:
   - (a) Accept it. The person taps Done and sees the chooser again. One reload
     shows them signed in. Explain it in help text.
   - (b) A small script on `/auth/login` that reloads the page when it becomes
     visible again (`pageshow`/`visibilitychange`). The next request then
     carries the new session cookie and the server redirects away from the
     chooser. It's progressive enhancement: with no script you get (a). It only
     helps if the sheet and the app share the cookie jar.
   - (c) Apple's `window.open` route for the "Continue with" buttons. This needs
     script to keep the window in the app, Apple documents it only for macOS,
     and it changes how the chooser works. Last resort.

   Each of these is a product decision for SPEC.md, so it goes to the user.
5. **Explain it to people.** On iOS: you'll sign in once more the first time you
   open the installed app, and email links open in Safari. This belongs in the
   in-app install hint, if the map adds one, and in DEPLOYMENT.md's operator
   notes. Also mention (outside the manifest) that Google sign-in refuses mail
   apps that show links in their own embedded browser.

### What not to do

- **Don't pull the provider into scope** (`scope_extensions`, or a scope that
  tries to cover the provider's origin). The URL bar on the provider's page is
  the anti-phishing signal the spec and Google both rely on. `scope_extensions`
  is Chromium-only, was an origin trial (Chrome 121 to 126), and can't work for
  a third-party provider like Google anyway, because it needs a
  `/.well-known/web-app-origin-association` file on the other origin
  ([Chrome docs](https://developer.chrome.com/docs/capabilities/scope-extensions)).
- **Don't add a second way in** (a one-time code in emails, or a long-lived
  "magic link") to work around iOS's separate jar. §3 rules it out ("No local
  passwords and no fallback login").
- **Don't keep any auth state in `localStorage` or IndexedDB.** It isn't copied
  anywhere, it's subject to the 7-day script-storage rule, and it would weaken
  `HttpOnly`.

## Real-device checklist

Settle these on real devices before `/to-spec` fixes the wording. "Provider A"
means a self-hosted provider on another origin (for example
`id.pollyanna.example`). Test with Google too.

**iOS 26 (and iOS 18 if family members still use it), installed from Safari, with
and without a manifest:**

1. Tap "Continue with" for provider A, then for Google. Does the provider open
   in a Safari View Controller sheet? After the callback, is the person in the
   standalone window or still in the sheet?
2. If it's in the sheet: does sign-in succeed at all? (A failure here means the
   correlation and nonce cookies weren't visible to the sheet.) After tapping
   Done and reloading, is the standalone window signed in?
3. With a single provider (`/auth/login` redirects straight away), is the
   behavior the same as with a link tap?
4. Google with `disallow_webview=true` on the authorization URL (added by hand
   or in a test build): any `disallowed_useragent`?
5. Signed in to Safari before installing: is the installed app signed in on
   first launch (cookie copying)?
6. Signed in in the app: force-quit, relaunch, and again after a day and after
   a week. Still signed in?
7. Passkey sign-in at provider A inside the sheet (relevant for passkey-only
   providers): does the passkey prompt appear and work?
8. Tap a §15 email link in Apple Mail and in Gmail. Where does it open, and is
   the person signed in there?

**Android (Chrome, installed as a WebAPK):**

9. Provider A and Google: URL bar on the provider page, back in the app after
   the callback, signed in?
10. Signed in in Chrome before installing: signed in in the app on first
    launch?
11. Tap a §15 email link in Gmail (with "open web links in Gmail" on and off)
    and in one other mail app: installed app, Chrome tab, or in-app browser?
    Signed in?

**Desktop Chrome and Edge (installed app window):**

12. Sign-in from the app window: out-of-scope bar on the provider, back in the
    app signed in?
13. A link from the web mail client in a browser tab, and one from a desktop
    mail client: captured into the app window or not?

## Sources

- W3C, [Web Application Manifest](https://www.w3.org/TR/appmanifest/), Working
  Draft, November 18, 2026: §1.6 scope, §1.8 display, §1.17.5 launching, §5
  navigation scope, §6 display modes.
- W3C public-webapps-github archive: Matt Giuca on
  [w3c/manifest#747](https://lists.w3.org/Archives/Public/public-webapps-github/2018Dec/0133.html)
  (December 5, 2018); Nick Doty on
  [w3c/manifest#399](https://lists.w3.org/Archives/Public/public-webapps-github/2020May/1406.html)
  (May 27, 2020); Glenn Hartmann on
  [w3c/manifest#989](https://lists.w3.org/Archives/Public/public-webapps-github/2024Sep/0127.html)
  (September 6, 2024).
- Apple, WWDC23 session 10120,
  [*What's new in web apps*](https://developer.apple.com/videos/play/wwdc2023/10120/)
  (transcript).
- WebKit blog:
  [Full Third-Party Cookie Blocking and More](https://webkit.org/blog/10218/full-third-party-cookie-blocking-and-more/)
  (March 24, 2020);
  [News from WWDC23](https://webkit.org/blog/14205/news-from-wwdc23-webkit-features-in-safari-17-beta/)
  (June 2023);
  [WebKit Features in Safari 26.0](https://webkit.org/blog/17333/webkit-features-in-safari-26-0/)
  (September 15, 2025).
- WebKit Bugzilla: [187198](https://bugs.webkit.org/show_bug.cgi?id=187198),
  [237350](https://bugs.webkit.org/show_bug.cgi?id=237350),
  [257786](https://bugs.webkit.org/show_bug.cgi?id=257786),
  [272325](https://bugs.webkit.org/show_bug.cgi?id=272325).
- Chrome for Developers:
  [Web App Scope Extensions](https://developer.chrome.com/docs/capabilities/scope-extensions);
  [Navigation management into installed PWAs](https://developer.chrome.com/docs/capabilities/pwa-navigation-management)
  (August 19, 2025).
- web.dev: [WebAPKs on Android](https://web.dev/articles/webapks);
  [Learn PWA: Installation](https://web.dev/learn/pwa/installation).
- Google:
  [OAuth 2.0 Policies, "Use secure browsers"](https://developers.google.com/identity/protocols/oauth2/policies)
  (updated August 5, 2026);
  [Upcoming security changes to Google's OAuth 2.0 authorization endpoint in embedded webviews](https://developers.googleblog.com/2021/06/upcoming-security-changes-to-googles-oauth-2.0-authorization-endpoint.html)
  (June 29, 2021).
- Pollyanna source: `src/Pollyanna/Auth/ProviderSchemes.cs`,
  `src/Pollyanna/Auth/SessionAuthenticationHandler.cs`,
  `src/Pollyanna/Pages/Shared/_Tablecloth.cshtml`.

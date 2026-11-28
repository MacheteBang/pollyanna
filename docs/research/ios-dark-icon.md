# The installed icon in iOS dark mode

Research for [#116](https://github.com/MacheteBang/pollyanna/issues/116), part of the
installable web app map (#107). Gathered November 28, 2026. It sets out facts and open
questions; it doesn't pick a design.

## The question, restated

The touch icon (`docs/assets/touch-icon.svg`, rendered to `apple-touch-icon.png`) is an
opaque 180px square: a white ground, two 50%-opacity layers of ribbon blue `#3F6E8C`
making gingham (single-thread squares come out `#9EB6C5`, crossings `#6D91A8`), and a
ribbon-blue bow with a white edge and an ink `#1E1A16` knot. Today it's the only icon the
app links (`<link rel="apple-touch-icon">` in `_Tablecloth.cshtml`); the manifest from
#110 isn't built yet.

On an iPhone running iOS 26, with the icon installed from Chrome for iOS: Light looks
right. With Dark, iOS recolors it. The single-thread squares turn black, the crossings
look pale, and the white squares and the bow stay roughly as they are.

## Short answer

- **iOS has no documented way for a web app to supply its own dark or tinted icon.**
  Apple's guidance for dark, clear and tinted variants covers native apps only (asset
  catalogs and Icon Composer). No Apple or WebKit document mentions a `media` attribute on
  `apple-touch-icon`, and the W3C manifest has no dark icon member. Developers asked on
  Apple's forums for iOS 18 and iOS 26, and Apple didn't answer either thread.
- **Apple does document what it does to a flat bitmap icon, though only in outline.** "The
  system attempts to segment your icon, isolating the foreground elements from the
  background," and uses those two layers for the dark and tinted variants. Apple doesn't
  say how the segmentation works or what color mapping it applies. Nothing says web clips
  go through the same pipeline, but the device result fits it.
- **Android** leaves a launcher icon alone in dark theme. Themed icons (an opt-in setting,
  Android 13 and later) tint a monochrome layer with the wallpaper colors. Chrome's WebAPK
  format doesn't currently carry a manifest `monochrome` icon into the launcher icon, so an
  installed web app probably isn't themed unless Android 16 QPR 2's automatic theming
  applies to it. That needs a device test.
- **Desktop:** Windows and Chrome's desktop install have no dark icon mechanism. On
  macOS 26, Chrome gives the system an unmasked icon and lets macOS mask it. macOS 26 has
  the same default, dark, clear and tinted appearances as iOS, so an installed Chrome or
  Safari web app on a Mac probably gets the same automatic treatment. That's undocumented
  and needs testing.

## 1. Can a Home Screen web app supply its own dark or tinted icon on iOS?

### What exists for native apps

- Xcode's asset catalog takes Any, Dark and Tinted images: "Provide your tinted app icon
  as a grayscale image. Provide your dark app icon with a transparent background so the
  system-provided background can show through." Without them, "you can take advantage of
  the system's automatically generated treatment that is applied to all app icons. It is
  crafted intelligently to preserve design intent and maintain legibility."
  ([Configuring your app icon](https://developer.apple.com/documentation/xcode/configuring-your-app-icon))
- In iOS 26, Icon Composer files carry layers plus "default, dark, and mono" annotations
  (mono covers clear and tinted).
  ([Creating your app icon using Icon Composer](https://developer.apple.com/documentation/xcode/creating-your-app-icon-using-icon-composer);
  [HIG: App icons](https://developer.apple.com/design/human-interface-guidelines/app-icons))
- The HIG lists the iOS appearances as "Default, dark, clear light, clear dark, tinted
  light, tinted dark" and says "the system automatically generates variants you don't
  provide." ([HIG: App icons](https://developer.apple.com/design/human-interface-guidelines/app-icons),
  last changed October 28, 2026)

All of that ships inside an app bundle. Nothing on these pages covers web clips or Home
Screen web apps.

### What a web page can declare, and what WebKit does with it

- **`apple-touch-icon` with `media`:** WebKit's `LinkIconCollector` gathers every
  `<link rel="apple-touch-icon">` and `apple-touch-icon-precomposed`, sorts them by size,
  and passes each one's raw attributes along. It doesn't evaluate `media` itself.
  ([LinkIconCollector.cpp](https://github.com/WebKit/WebKit/blob/main/Source/WebCore/html/LinkIconCollector.cpp))
  The embedder gets those attributes as a dictionary through the `_WKLinkIconParameters`
  SPI (iOS 12 and later).
  ([_WKLinkIconParameters.h](https://github.com/WebKit/WebKit/blob/main/Source/WebKit/UIProcess/API/Cocoa/_WKLinkIconParameters.h))
  So only the closed-source side (Safari, or whatever code builds the Home Screen icon)
  could act on a `media="(prefers-color-scheme: dark)"`. No Apple document says it does.
  The archived
  [Safari Web Content Guide](https://developer.apple.com/library/archive/documentation/AppleApplications/Reference/SafariWebContent/ConfiguringWebApplications/ConfiguringWebApplications.html)
  describes `apple-touch-icon` and `sizes` and nothing else.
- **Manifest icons:** WebKit's manifest parser reads `src`, `sizes`, `type` and `purpose`
  (`any`, `maskable`, `monochrome`).
  ([ApplicationManifestParser.cpp](https://github.com/WebKit/WebKit/blob/main/Source/WebCore/Modules/applicationmanifest/ApplicationManifestParser.cpp),
  [ApplicationManifest.h](https://github.com/WebKit/WebKit/blob/main/Source/WebCore/Modules/applicationmanifest/ApplicationManifest.h))
  There's no per-icon color scheme. Safari 26 says "if you define your icons in the
  manifest, they're used," and adds SVG icons "everyplace there are icons in the
  interface," including the Home Screen.
  ([WebKit Features in Safari 26.0](https://webkit.org/blog/17333/webkit-features-in-safari-26-0/))
  Neither post says what iOS does with a `monochrome` icon.
- **The W3C manifest spec:** `color_scheme_dark` was merged in April 2026
  ([w3c/manifest#1207](https://github.com/w3c/manifest/pull/1207)), and WebKit shipped it
  ([bug 311727](https://bugs.webkit.org/show_bug.cgi?id=311727), fixed May 28, 2026). It
  overrides only the "themeable members" `theme_color` and `background_color`. Icons
  aren't on that list ([Web App Manifest](https://w3c.github.io/manifest/)). The earlier
  proposal for a `color_scheme` on each icon,
  [w3c/manifest#758](https://github.com/w3c/manifest/issues/758), moved to the
  Image Resource spec in 2020. The
  [Image Resource](https://www.w3.org/TR/image-resource/) draft (June 2021) still has only
  `src`, `sizes`, `type` and `label`. The broader "manifest overrides" idea
  ([#1045](https://github.com/w3c/manifest/issues/1045)) was closed in January 2026 in
  favor of the colors-only change.
- **The `monochrome` purpose**, as the manifest spec defines it: "The color information in
  the icon is discarded and only the alpha data is used." ([Web App Manifest](https://w3c.github.io/manifest/))

### What developers report on devices (not primary, but first-hand)

- [Apple forums 761615](https://developer.apple.com/forums/thread/761615), August to
  December 2024, iOS 18.0. One tester reports that with Automatic and the system in dark
  mode, the Home Screen icon *stayed light*, while Settings and notifications showed an
  automatically generated dark version. Tinted did change the Home Screen icon. Another
  poster says a transparent background "renders black" in dark mode. A third swaps the
  `apple-touch-icon` href in script from `matchMedia('(prefers-color-scheme: dark)')`
  before adding to the Home Screen. That captures whichever scheme is active at install
  time and never switches afterward. Apple didn't reply.
- [Apple forums 801448](https://developer.apple.com/forums/thread/801448), September 2025,
  iOS 26. The poster asks whether `apple-touch-icon` or the manifest can make a web
  shortcut icon follow the mode the way Icon Composer icons do. There are no replies.

The iOS 18.0 report (the Home Screen icon stays light) and Pollyanna's iOS 26 result
(recolored) don't match. The treatment of web clip icons looks like it changed between
iOS 18 and iOS 26, or between iOS 18 point releases. Nothing documents that change.

## 2. How iOS derives the automatic versions, and what that does to colors

What Apple documents:

- For a flat bitmap: "the system attempts to segment your icon, isolating the foreground
  elements from the background to create an icon with two layers. These two layers help
  make your icon compatible with dark and tinted appearance variants, ensuring the use of
  a consistent background." It applies Liquid Glass effects to "foreground layers that
  feature large, simple shapes," but not to "smaller, more complex elements in an icon
  like text and thin lines."
  ([HIG: App icons](https://developer.apple.com/design/human-interface-guidelines/app-icons))
- Dark icons: "dark icons are more subdued, and clear and tinted icons are even more so."
  "Color backgrounds generally offer the greatest contrast in dark icons." (same page)
- A hand-made dark icon gets "a transparent background so the system-provided background
  can show through." A hand-made tinted icon is grayscale.
  ([Configuring your app icon](https://developer.apple.com/documentation/xcode/configuring-your-app-icon))
  So the system's model is a foreground over a system-drawn dark background, with tinting
  driven by luminance.
- WWDC25 [session 220](https://developer.apple.com/videos/play/wwdc2025/220/) describes
  the modes: "a dark tint that adds color to the foreground, and a light tint where the
  color gets directly infused into the glass." It recommends Apple's System Light and
  System Dark gradients "instead of pure white or black backgrounds." It doesn't describe
  the automatic dark transform.

What Apple doesn't document:

- how the segmentation chooses foreground and background
- what color mapping the dark treatment applies to each layer (darkening, inversion, or
  replacing the background)
- whether a web clip's icon goes through the same pipeline as a native app's bitmap icon,
  and at what point (when it's added, or each time it's drawn)

A reading of Pollyanna's result that fits the documented model, **but is only a
hypothesis**: the segmenter takes the white squares and the white-edged bow as foreground,
since they're the light, connected shapes, and keeps them. It takes the blue checks as
background. The dark treatment then maps the background by luminance, roughly inverted:
the lighter single-thread blue (`#9EB6C5`) goes to near black and the darker crossing blue
(`#6D91A8`) comes out lighter than it. That would explain why white stays white while the
pale blue turns black. Only a calibration test on a device (below) can confirm it.

## 3. Android

- **Dark theme doesn't touch launcher icons.** The
  [adaptive icons page](https://developer.android.com/develop/ui/views/launch/icon_design_adaptive)
  names only one way an icon changes with the user's theme. "Starting with Android 13
  (API level 33), users can theme their adaptive icons": with themed icons turned on, the
  launcher tints the app's `monochrome` layer "using the coloring of the user's chosen
  wallpaper and theme." "Starting with Android 16 QPR 2, Android automatically themes app
  icons for apps that don't provide their own." Otherwise the normal icon shows: themed
  icons off, no monochrome layer before 16 QPR 2, or a launcher without support.
- **Chrome's WebAPKs and `monochrome`:** in Chromium's
  [`webapk.proto`](https://chromium.googlesource.com/chromium/src/+/main/components/webapk/webapk.proto),
  the image purposes sent to the WebAPK server are `ANY` and `MASKABLE`. `MONOCHROME` is
  commented out ("This is not currently used, so ignore it") and reserved. Chrome does
  fetch a monochrome icon, but sized at 24dp (`webapk_monochrome_icon_size` in
  `components/webapps/browser/android/java/res/values/dimens.xml`). That's a
  notification-badge size, not a 108dp launcher layer. So a manifest `monochrome` icon
  **probably doesn't make a themed launcher icon** for a Chrome-installed web app today.
  In the 2023 discussion of themed icons for web apps
  ([w3c/manifest#1091](https://github.com/w3c/manifest/issues/1091)), Chromium
  contributors treat `monochrome` as the intended input. I found no Chrome release note
  saying WebAPKs use it.
- **What follows:** with themed icons off, Android shows the `maskable` icon (or `any`)
  in light and dark alike. With themed icons on, before Android 16 QPR 2 the web app
  probably keeps its full-color icon among tinted ones. On 16 QPR 2 and later, Android's
  automatic theming may recolor it in a way nobody has documented.

## 4. Desktop

- **Windows (Chrome, Edge):** Microsoft's PWA icon guide lists sizes and the purposes
  `any`, `maskable` and `monochrome`. It says nothing about dark mode or icon variants
  ([Define icons and a theme color](https://learn.microsoft.com/en-us/microsoft-edge/progressive-web-apps/how-to/icon-theme-color)).
  No source describes Windows recoloring an installed app's icon.
- **macOS (Chrome):** on macOS 26 and later, Chrome writes the manifest's `maskable` icon
  into the app shim's `.icns` without masking it and leaves the masking to the system
  (`ShouldUseSystemAppIconMasking()` returns true for macOS 26 and later, and
  `kWebAppMaskableIconsOnMac` is on by default,
  [web_app_shortcut_creator.mm](https://chromium.googlesource.com/chromium/src/+/main/chrome/browser/web_applications/os_integration/mac/web_app_shortcut_creator.mm)).
  The HIG gives macOS the same six appearances as iOS. Chrome supplies only one flat
  image, so macOS's automatic dark, clear and tinted treatment probably applies to it.
  That's undocumented.
- **macOS (Safari "Add to Dock"):** it takes the site's icons, and the user can change the
  icon ([Safari 18.0](https://webkit.org/blog/15865/webkit-features-in-safari-18-0/)).
  Nothing documents how it looks in dark mode.
- **Linux desktops:** I found no source on a mechanism that themes an installed web
  app's icon. This is unsourced, but expect the icon to be drawn as it is.

## 5. Not documented: needs a device test

Each item below needs a real device. Screenshots in Light, Dark, Clear and Tinted settle
it.

1. **`media` on `apple-touch-icon`:** two `<link rel="apple-touch-icon">` tags, one with
   `media="(prefers-color-scheme: dark)"`. Does iOS 26 store both and switch between them,
   pick one when the icon is added, or ignore `media`? Try from Safari and from Chrome for
   iOS. They may build the icon by different routes, and nothing documents Chrome's.
2. **An SVG icon with `@media (prefers-color-scheme: dark)` inside it** (Safari 26 takes
   SVG icons). Is it drawn again when the appearance changes, or rasterized once?
3. **Manifest icons and `apple-touch-icon` together:** which one iOS 26 uses for the Home
   Screen, and whether a `monochrome` manifest icon has any effect on Tinted or Clear.
4. **A transparent icon:** whether iOS 26 still fills the transparent parts with black
   (reported for iOS 18) or with a system background, in Light and in Dark.
5. **A calibration icon:** a throwaway PNG with a grid of known swatches (white, the two
   gingham blues, ribbon blue, ink, a gray ramp, the bow on its own). Installed and
   screenshotted in each appearance, it maps what iOS's automatic dark treatment does to
   each color and tests the segmentation hypothesis in §2. It also shows what happens to a
   plain or a ribbon-blue ground.
6. **Automatic vs Dark:** whether "Automatic" after dark gives the same result as "Dark",
   and whether the result changes after reinstalling or rebooting (a cached rendering).
7. **Android:** a Chrome-installed WebAPK with a `monochrome` manifest icon, themed icons
   on, on Android 13 to 16 and on 16 QPR 2 or later. Is it themed, and how?
8. **macOS 26:** a Chrome-installed app and a Safari "Add to Dock" app, under the Dark and
   Tinted icon styles.

## Sources

Apple
- [HIG: App icons](https://developer.apple.com/design/human-interface-guidelines/app-icons)
- [Configuring your app icon](https://developer.apple.com/documentation/xcode/configuring-your-app-icon)
- [Creating your app icon using Icon Composer](https://developer.apple.com/documentation/xcode/creating-your-app-icon-using-icon-composer)
- [WWDC25 session 220, "Say hello to the new look of app icons"](https://developer.apple.com/videos/play/wwdc2025/220/)
- [WWDC25 session 233, "What's new in Safari and WebKit"](https://developer.apple.com/videos/play/wwdc2025/233/) (SVG icons, nothing about appearance)
- [Safari Web Content Guide: Configuring Web Applications](https://developer.apple.com/library/archive/documentation/AppleApplications/Reference/SafariWebContent/ConfiguringWebApplications/ConfiguringWebApplications.html) (archived)
- Developer forums: [761615](https://developer.apple.com/forums/thread/761615), [801448](https://developer.apple.com/forums/thread/801448)

WebKit
- [WebKit Features in Safari 26.0](https://webkit.org/blog/17333/webkit-features-in-safari-26-0/), [Safari 18.0](https://webkit.org/blog/15865/webkit-features-in-safari-18-0/)
- Source: [LinkIconCollector.cpp](https://github.com/WebKit/WebKit/blob/main/Source/WebCore/html/LinkIconCollector.cpp), [_WKLinkIconParameters.h](https://github.com/WebKit/WebKit/blob/main/Source/WebKit/UIProcess/API/Cocoa/_WKLinkIconParameters.h), [ApplicationManifestParser.cpp](https://github.com/WebKit/WebKit/blob/main/Source/WebCore/Modules/applicationmanifest/ApplicationManifestParser.cpp)
- [Bug 311727: Implement `color_scheme_dark`](https://bugs.webkit.org/show_bug.cgi?id=311727)

W3C
- [Web App Manifest](https://w3c.github.io/manifest/) (editor's draft); [PR #1207](https://github.com/w3c/manifest/pull/1207); issues [#758](https://github.com/w3c/manifest/issues/758), [#1045](https://github.com/w3c/manifest/issues/1045), [#1091](https://github.com/w3c/manifest/issues/1091)
- [Image Resource](https://www.w3.org/TR/image-resource/) (working draft, June 2021)

Android and Chromium
- [Adaptive icons](https://developer.android.com/develop/ui/views/launch/icon_design_adaptive)
- [webapk.proto](https://chromium.googlesource.com/chromium/src/+/main/components/webapk/webapk.proto), [web_app_shortcut_creator.mm](https://chromium.googlesource.com/chromium/src/+/main/chrome/browser/web_applications/os_integration/mac/web_app_shortcut_creator.mm)

Microsoft
- [Define icons and a theme color](https://learn.microsoft.com/en-us/microsoft-edge/progressive-web-apps/how-to/icon-theme-color)

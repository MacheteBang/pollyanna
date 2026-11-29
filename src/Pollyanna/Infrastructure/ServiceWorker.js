// Pollyanna's service worker, release {{release}} (spec §17). The app serves this template at
// /sw.js and fills in the release, the cache's name and the shell files' versioned URLs. A changed
// shell file is a changed script, so the browser installs it, and it takes over at once.
//
// It is deliberately minimal: it keeps the stylesheet, the script, the fonts, the favicon and the
// offline page, and nothing else. Pages always come from the network, so no page, and nobody's
// recipient, is ever kept on the device. Offline, only the offline page shows.
"use strict";

const CACHE = "{{cache}}";

// The precache list: fixed and written out, never "whatever got fetched". Never the manifest, the
// installed icons, the touch icon, the font licenses or the provider logos.
const SHELL = [
    "{{/css/tablecloth.css}}",
    "{{/js/site.js}}",
    "/fonts/figtree-latin-400-normal.woff2",
    "/fonts/figtree-latin-ext-400-normal.woff2",
    "/fonts/figtree-latin-600-normal.woff2",
    "/fonts/figtree-latin-ext-600-normal.woff2",
    "/fonts/figtree-latin-800-normal.woff2",
    "/fonts/figtree-latin-ext-800-normal.woff2",
    "/fonts/playpen-sans-latin-500-normal.woff2",
    "/fonts/playpen-sans-latin-ext-500-normal.woff2",
    "/favicon.svg",
];
// Always rendered signed out; fetched without cookies as well, so nobody's name is kept.
const OFFLINE = "/offline";

// What a proxy answers when Pollyanna is down. The app's own 500 is a real answer and passes.
const UNREACHABLE = new Set([502, 503, 504]);

self.addEventListener("install", event => {
    event.waitUntil((async () => {
        const cache = await caches.open(CACHE);
        // "reload" skips the browser's HTTP cache, so the plain-URL files come fresh from the server.
        await cache.addAll([
            ...SHELL.map(url => new Request(url, { cache: "reload" })),
            new Request(OFFLINE, { cache: "reload", credentials: "omit" }),
        ]);
        await self.skipWaiting();
    })());
});

self.addEventListener("activate", event => {
    event.waitUntil((async () => {
        for (const name of await caches.keys())
            if (name !== CACHE) await caches.delete(name);
        await self.registration.navigationPreload?.enable();
        await self.clients.claim();
    })());
});

self.addEventListener("fetch", event => {
    const request = event.request;
    const url = new URL(request.url);
    // Passed by, so the browser sees the server's own answer (Clear-Site-Data on sign-out, for one):
    // posts, other sites, the live stream and its refetches, sign-in and pictures.
    if (request.method !== "GET" || url.origin !== self.location.origin) return;
    if (url.pathname === "/live" || request.headers.has("Pollyanna-Live")
        || url.pathname.startsWith("/auth/") || /^\/people\/[^/]+\/picture$/.test(url.pathname)) {
        // The browser has already sent a navigation's preload request. Left alone, it would send the
        // navigation a second time, and the sign-in callback can't be redeemed twice. So a navigation
        // gets the preload's answer as it is, with no offline page.
        if (request.mode === "navigate")
            event.respondWith(preloadOrNetwork(event));
        return;
    }

    if (request.mode === "navigate")
        event.respondWith(navigate(event));
    else if (SHELL.includes(url.pathname + url.search))
        event.respondWith(shellFile(request));
    // Anything else, such as an older page's stylesheet that this release no longer keeps,
    // goes to the network as if there were no worker.
});

async function preloadOrNetwork(event) {
    return (await event.preloadResponse) ?? fetch(event.request);
}

async function navigate(event) {
    let response;
    try {
        response = await preloadOrNetwork(event);
        if (!UNREACHABLE.has(response.status)) return response;
    } catch {
        // No network.
    }
    return (await caches.match(OFFLINE, { cacheName: CACHE })) ?? response ?? Response.error();
}

async function shellFile(request) {
    return (await caches.match(request, { cacheName: CACHE })) ?? fetch(request);
}

// Breakdance.Blazor.Headless JS initializer.
//
// Blazor calls these functions as each runtime starts. Each one writes a line to the console, which is the only place a
// Starling host can read page state from. BlazorHeadlessBreakdanceTestBase serves this file and adds it to the app's list
// of JS initializers, so the app under test needs no change.
//
// A line is: "[Breakdance.Headless] <state> document=<id>". HeadlessInitializer.cs parses it; keep the two in step.
//
// Cost to the page: every callback returns at once, so Blazor's start never waits on this file. The only repeated work is
// the check in reportWhenResourcesAreCached, one localStorage read every 250 ms. It runs only when the host asked for it
// (an app that can run on WebAssembly), stops for good the first time the item is there, and gives up after 5 minutes on
// a page that never downloads WebAssembly.

const prefix = '[Breakdance.Headless] ';

// The console keeps lines from earlier documents after a navigation, so every line names the document that wrote it. A
// module is evaluated once per document, which makes this id one per document.
const documentId = `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 10)}`;

// The host adds "?download=watch" to this module's URL when the app can run on WebAssembly. A Server-only app downloads
// no WebAssembly, so there is nothing to watch for and no timer is ever started.
const watchesDownload = new URL(import.meta.url).searchParams.get('download') === 'watch';

// blazor.web.js writes this localStorage item once every WebAssembly resource has loaded. Interactive Auto runs the next
// visit on WebAssembly only when the item is there, so this is the exact "WebAssembly is ready" signal.
const resourceHashKey = 'blazor-resource-hash';
const pollIntervalMs = 250;

// Longer than the host waits (WasmDownloadMaxPumps), so the host always times out first and reports why.
const pollLimitMs = 5 * 60 * 1000;

function report(state) {
    console.info(`${prefix}${state} document=${documentId}`);
}

function reportWhenResourcesAreCached(giveUpAt) {
    let cached = false;
    try {
        cached = window.localStorage.getItem(resourceHashKey) !== null;
    } catch {
        // Storage is unavailable to this document, so the item can never be read: stop checking.
        return;
    }

    if (cached) {
        report('webassembly-resources-cached');
        return;
    }

    if (Date.now() < giveUpAt) {
        setTimeout(reportWhenResourcesAreCached, pollIntervalMs, giveUpAt);
    }
}

export function afterWebStarted() {
    report('web-started');
    if (watchesDownload) {
        reportWhenResourcesAreCached(Date.now() + pollLimitMs);
    }
}

export function afterServerStarted() {
    report('server-started');
}

export function afterWebAssemblyStarted() {
    report('webassembly-started');
}

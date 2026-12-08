# Spec: Headless (ASP.NET Core and Blazor on Starling)

Status: Built

Every capability is marked **Verified** (prototyped and run, or covered by an automated test that is named) or **Proposed**.

## 1. What it is

`Breakdance.AspNetCore.Headless` starts the app on loopback Kestrel and drives it with a Starling `PageSession`: type, click, hover, screenshots, console and network logs. `Breakdance.Blazor.Headless` adds the Blazor render modes on top and waits until the selected runtime is interactive. Both target `net11.0` only, because Starling.Engine does.

The public guides are `guides/web/aspnetcore-headless.mdx` and `guides/web/blazor-headless.mdx`. This spec records what the guides leave out: the decisions, the history, and what is still open.

## 2. Starling version

| Item | Value | Status |
|---|---|---|
| Package reference | `Starling.Engine` `[0.6.*, 1.0.0)` | Built |
| Why 0.6 is the floor | 0.6.0 is the first release with WebAssembly exception handling (Wasmtime 50.0.1), which a stock Blazor WebAssembly client needs to boot ([starling#331](https://github.com/voltern-org/starling/issues/331)), and with the fix for re-entrant wasm calls on Linux and macOS ([starling#364](https://github.com/voltern-org/starling/issues/364)) | Verified (below) |

Measured on 2026-12-08 with Starling.Engine 0.6.0, on Windows 11 x64 and Ubuntu 26.04 under WSL2:

| Check | Windows | Linux |
|---|---|---|
| Stock WebAssembly client, typeahead test, 10 runs | 10 of 10 | 10 of 10 |
| Whole `Tests.Blazor.Headless` suite | passes | passes, 3 runs in a row |
| `Tests.AspNetCore.Headless` suite | passes | not run |

macOS was not run locally; CI runs it.

## 3. Render modes

| Mode | Behavior | Status |
|---|---|---|
| Interactive Server | A circuit opens; setup waits until the first `setListener` batches have applied | Verified: `BlazorHeadlessBreakdanceTestBaseCircuitTests` |
| Interactive WebAssembly | A stock client boots Mono in the page; setup waits until the page reports interactive WebAssembly | Verified: `WebAssembly_Stock_TypeaheadSelectsApple` |
| Interactive Auto, cold visit | Runs on a Server circuit; the framework files download in the background | Verified: `Auto_ColdVisit_UsesServerCircuit`, `AutoStartupNetworkTests.ColdVisit_RequestsTheBaselineFiles` |
| Interactive Auto, warm visit | A reload after the download runs on WebAssembly | Verified: `AutoStartupNetworkTests.WarmVisit_UsesWebAssembly`; see §6 |

After a navigation in Auto mode, the wait counts only circuits opened by that navigation, or interactive WebAssembly. Before 2026-12-08 it accepted a circuit from an earlier page, so a reload could return while the new page was still static. Fixed in `WaitForAutoAsync(previousOpened)`.

## 4. HTTP status

Starling 0.6 renders an error response like any other page and reports its status; before 0.6 a 404 was a navigation error.

| Decision | Source | Status |
|---|---|---|
| `BrowserState.StatusCode` carries the status of the shown document; it and `BrowserNetworkEntry.StatusCode` are `System.Net.HttpStatusCode?`, written to JSON as numbers | User decision, 2026-12-08 | Verified: `GetCurrentStateAsync_OnAMappedPage_ReportsHttpStatus200`, `GoToAsync_ToAnUnmappedRoute_LoadsThePage_AndReportsHttpStatus404` |
| `GoToAsync` to a page that answers 404 or 500 succeeds, so a test can cover the app's error pages | Follows Starling and browsers | Verified: same test |
| `TestSetupAsync` still fails when the start page answers with an error status, because that almost always means the host maps nothing there | Kept from before 0.6 | Verified: `TestSetupAsync_WithoutConfigureApp_NavigateFails` |

## 5. Startup network baselines

`Tests.Blazor.Headless` keeps one baseline per render mode of the files the app requests while it starts (`Baselines/net11.0/StartupNetwork_Server.txt`, `_WebAssembly.txt`, `_Auto.txt`), written by `[BreakdanceBaseline]` methods and checked by `ServerStartupNetworkTests`, `WebAssemblyStartupNetworkTests` and `AutoStartupNetworkTests` (user suggestion, 2026-12-08).

A network log cannot be compared like other baselines, so `StartupNetworkTestBase.Describe` keeps only what is stable:

- One line per distinct request: method, path, status.
- Left out: durations, the loopback port, query strings, how often and in what order a file was requested.
- The build's fingerprint is removed from file names (`dotnet.native.x4ni8ean3v.wasm` becomes `dotnet.native.wasm`; `resource-collection.<hash>.js` becomes `resource-collection.js`).
- Debug-only requests (hot reload, symbols) are left out, so one baseline serves Debug and Release. Verified: a Release build passes the baselines generated from Debug.

The test compares the lines as sets and lists what is missing and what is unexpected. It pumps until every baseline line has been seen, so a slow download is waited for, not reported.

What the baselines show (0.6.0, .NET 11):

| Mode | Requests | Notes |
|---|---|---|
| Server | 4 | The page, `blazor.web.js`, `/_blazor/initializers`, `/_blazor/negotiate` |
| WebAssembly | 212 | `dotnet.js`, `dotnet.runtime.js`, `dotnet.native.js`, `dotnet.native.wasm`, about 200 assemblies, the ICU data; every status 200 |
| Auto, cold visit | 210 | The Server requests plus the assemblies and ICU data, but not the three `dotnet.runtime`/`dotnet.native` files, which load only when WebAssembly boots |

The baselines generated on Windows pass on Linux.

## 6. `WaitForWebAssemblyReadyAsync`

Added on user decision, 2026-12-08, so a test can put an Auto app on its warm visit.

How Blazor decides (read from `blazor.web.js` 11.0.0, quoted in [starling#378](https://github.com/voltern-org/starling/issues/378#issuecomment-7509623172)): after every WebAssembly resource has loaded on the first visit, it writes `blazor-resource-hash` and `blazor-resource-hash:<mainAssemblyName>` to `localStorage`. The next visit runs on WebAssembly only when that item matches the build's resource hash. Blazor itself sends nothing to the DOM, the console or the network.

| Item | Detail | Status |
|---|---|---|
| Server mode | Throws: Server never loads WebAssembly | Verified: `WaitForWebAssemblyReadyAsync_InServerMode_Throws` |
| Page already on WebAssembly | Returns once the runtime is interactive | Verified: `WaitForWebAssemblyReadyAsync_OnAWebAssemblyPage_ReturnsWithThePageInteractive` |
| Auto page on a circuit | Waits for the JS initializer's `webassembly-resources-cached` line (§7); a `/_framework/` file that failed throws and is named | Built; exact |
| `ReadNetworkAsync` | New `protected internal` method on the ASP.NET Core base: the network log without a screenshot, for polling | Built |

**Superseded: the network-log wait.** The first version stood in for the `localStorage` item with the network log (every `/_framework/` response in, unchanged for 5 looks). The item is written after the last response is processed, not when it arrives, so a reload straight after the wait landed on Server in 1 of 6 suite runs (2 of 5 when only `.wasm` files were watched), and the warm-visit test retried. Replaced on 2026-12-08 by §7; the test now reloads once and asserts that no circuit opened.

## 7. The JS initializer

Added on user decision, 2026-12-08: readiness comes from a script Breakdance adds to the hosted app, so the app under test needs no markup and no startup code.

| Item | Detail | Status |
|---|---|---|
| Script | `Scripts/Breakdance.Blazor.Headless.lib.module.js`, an embedded resource. Exports Blazor's `afterWebStarted`, `afterServerStarted`, `afterWebAssemblyStarted`; each writes `[Breakdance.Headless] <state> document=<id>` with `console.info` | Built |
| States | `web-started`, `server-started`, `webassembly-started`, `webassembly-resources-cached` (the `blazor-resource-hash` item is in `localStorage`) | Verified in all three modes |
| Registration | `HeadlessInitializerFileProvider` wraps the host's `WebRootFileProvider` and answers `<ApplicationName>.modules.json` with the app's own list plus the script. Blazor reads that manifest for both the list it renders into each page and `/_blazor/initializers` | Verified: `HeadlessInitializerTests` |
| Serving | `HeadlessInitializer.ServeScriptAsync` middleware at `/_breakdance/Breakdance.Blazor.Headless.lib.module.js` | Verified |
| WebAssembly readiness | `IsWebAssemblyInteractiveAsync` reads `webassembly-started`. The `[data-renderer][data-interactive='true']` element the app had to render is no longer needed; the test app keeps it only so tests can assert which renderer ran | Built |
| Documents | Starling keeps the latest 512 console entries across navigations, so each line carries a per-document id. `GoToAsync`, `ReloadAsync`, `BackAsync` and `ForwardAsync` note the ids seen before they navigate. The current document is the one that wrote the last `web-started` line, unless it was noted. All of it is reset when a host is configured, because some frameworks reuse one test class instance | Verified: `Reload_ReportsItsStatesUnderANewDocumentId` |
| Cost to the page | Callbacks return at once. The download check is one `localStorage` read every 250 ms; it runs only when the manifest entry ends in `?download=watch` (WebAssembly and Auto), stops the first time the item is there, and gives up after 5 minutes (longer than the host waits). A Server-only app gets no timer | Built (user requirement, 2026-12-08) |

Rejected alternatives:

- **Blazor's own discovery** (a Razor class library shipping `<PackageId>.lib.module.js`). The host looks the list up by application name, so it is not found when a project's package id and assembly name differ, as in this repo's test projects. It would also have turned the package into a Razor class library.
- **Rewriting the `/_blazor/initializers` response.** Only the circuit reads that endpoint; `blazor.web.js` takes its list from the page. Tried: Server pages reported `server-started` only, WebAssembly pages nothing.
- **Injecting a hidden element.** The console needs no change to the app's DOM, and enhanced navigation can remove elements Blazor did not render.

Limit: a page that writes more than 512 console entries after a state can push that state out of Starling's log. `webassembly-resources-cached` is remembered once read; `webassembly-started` is read during setup, before the app has logged much.

Script evaluation or storage access on `PageSession` ([starling#379](https://github.com/voltern-org/starling/issues/379)) would make the script unnecessary.

## 8. History: the EhOff projects

Two projects existed from the first Headless commit until 2026-12-08 and were then removed (user decision):

- `CloudNimble.Breakdance.Tests.Blazor.Headless.Client.EhOff`: the same client sources as `Tests.Blazor.Headless.Client`, linked, built with `<WasmEnableExceptionHandling>false</WasmEnableExceptionHandling>`.
- `CloudNimble.Breakdance.Tests.Blazor.Headless.EhOff`: a host for that client, with one test, `WebAssembly_EhOff_TypeaheadSelectsApple`.

Why they existed: Starling up to 0.5 ran on Wasmtime 44, which had no WebAssembly exception handling. A stock .NET 10 or 11 client asserts on startup without it, so the only WebAssembly client that could boot was one rebuilt with exception handling off. That is a native relink and needs the `wasm-tools` workload. The stock client's test asserted the failure (`WebAssembly_ReportsMissingExceptionHandling`), and `ThrowIfWasmUnsupportedAsync` turned the console message into a setup error.

What happened to them:

- On Linux the EhOff test failed on 0.5.0 with `wasm trap: call stack exhausted`. The cause was Starling running a re-entrant wasm export on a new thread while Wasmtime kept the outer call's stack limit ([starling#364](https://github.com/voltern-org/starling/issues/364), diagnosed by IL-patching `Starling.Bindings.dll` to trace calls). The test was Windows-only from 2026-12-07 until 0.6.0.
- On 0.6.0 both the stock client and the EhOff client pass on Windows and Linux (EhOff: 13 of 13 runs on Linux).
- With stock clients working, the EhOff pair tested only a build configuration Breakdance has no code for, at the cost of a second WebAssembly build in every CI job. They were removed, together with `ThrowIfWasmUnsupportedAsync` and the failure-asserting test.

A client built with exception handling off still works; nothing in Breakdance depends on the setting either way.

## 9. Open

| Item | Detail | Status |
|---|---|---|
| Pump counts | `CircuitReadyMaxPumps`, `CircuitSettlePumps`, `WasmReadyMaxPumps` are tuned by hand | Blocked on [starling#330](https://github.com/voltern-org/starling/issues/330) |
| SignalR fallbacks | Only WebSockets are exercised | [starling#329](https://github.com/voltern-org/starling/issues/329) |
| `dotnet breakdance generate` | Passes `--breakdance-generate` to `Tests.Analyzers`, which has no baselines and no Breakdance build integration, so the run prints "Unknown option" for it and a "Failed" summary while exiting 0 | Open |

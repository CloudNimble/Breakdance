# Breakdance.AspNetCore.Headless

Host an ASP.NET Core app on loopback Kestrel and drive its pages with the Starling engine's `PageSession`. Tests type, click, hover, and capture `BrowserState` without managing a browser or its event loop.

[![Breakdance.AspNetCore.Headless on NuGet](https://img.shields.io/nuget/vpre/Breakdance.AspNetCore.Headless?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.AspNetCore.Headless) [![Breakdance.AspNetCore.Headless downloads](https://img.shields.io/nuget/dt/Breakdance.AspNetCore.Headless?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.AspNetCore.Headless)

## What it does

- `TestSetupAsync` starts Kestrel on `http://127.0.0.1:0`, opens a page session at `AppUrl`, and waits until the page is ready.
- Page actions pump the event loop for you: `TypeAsync`, `ClickAsync`, `ClickAtAsync`, `PressAsync`, `CheckAsync`, `SubmitAsync`, `HoverAsync`, `GoToAsync`, `BackAsync`, `ForwardAsync`, `ReloadAsync`, `ResizeAsync`, `SetScaleAsync`, and `ScrollToAsync`.
- `ShouldSeeAsync`, `ShouldBeOnAsync`, and `StyleOfAsync` assert on the painted page.
- `GetCurrentStateAsync` returns a `BrowserState` with the screenshot, console, network, URL, title, viewport, scroll, and history. `SaveAsync` writes the screenshot and a JSON file.

Use it for Razor Pages, MVC views, HTMX, or static HTML: anything that needs CSS, layout, screenshots, or a real form. For in-memory HTTP APIs, use Breakdance.AspNetCore.

## Install

```bash
dotnet add package Breakdance.AspNetCore.Headless
```

The package targets .NET 11 only, because Starling.Engine does.

## Example

```csharp
using CloudNimble.Breakdance.AspNetCore.Headless;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;

[TestClass]
[DoNotParallelize]
public class HomeTests : AspNetCoreHeadlessBreakdanceTestBase
{
    private const string Html = "<html><body><h1>Home</h1><input id='name'><button id='go' onclick=\"document.querySelector('h1').textContent = 'Hi ' + document.getElementById('name').value\">Go</button></body></html>";

    public HomeTests()
    {
        ConfigureApp = app => app.MapGet("/", () => Results.Content(Html, "text/html"));
    }

    [TestInitialize]
    public Task SetupAsync() => TestSetupAsync();

    [TestCleanup]
    public Task TearDownAsync() => TestTearDownAsync();

    [TestMethod]
    public async Task TypingAndClicking_UpdatesTheHeading()
    {
        await ShouldSeeAsync("h1", containing: "Home");

        await TypeAsync("#name", "Ada");
        await ClickAsync("#go");

        await ShouldSeeAsync("h1", containing: "Hi Ada");
        (await GetCurrentStateAsync()).ShouldHaveNoErrors();
    }
}
```

Keep `[DoNotParallelize]` on classes that start Kestrel. Set `ConfigureApp`, and optionally `ConfigureHost`, before `TestSetupAsync` runs.

## Target frameworks

.NET 11. Depends on Starling.Engine.

## Related packages

- [Breakdance.Blazor.Headless](https://www.nuget.org/packages/Breakdance.Blazor.Headless): builds on this package and waits for a Blazor circuit or WebAssembly runtime.
- [Breakdance.AspNetCore](https://www.nuget.org/packages/Breakdance.AspNetCore): in-memory `TestServer` tests for APIs.

## Links

- [Guide: headless ASP.NET Core testing](https://easyaf.nimbleapps.cloud/breakdance/guides/web/aspnetcore-headless)
- [API reference: AspNetCore.Headless](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/AspNetCore/Headless)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

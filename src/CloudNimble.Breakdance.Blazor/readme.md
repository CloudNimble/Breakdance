# Breakdance.Blazor

Render and test Razor components with bUnit on Breakdance's `IHost`, so component tests get the same dependency injection, configuration, and lifecycle as the rest of your suite.

[![Breakdance.Blazor on NuGet](https://img.shields.io/nuget/vpre/Breakdance.Blazor?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.Blazor) [![Breakdance.Blazor downloads](https://img.shields.io/nuget/dt/Breakdance.Blazor?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.Blazor)

## What it does

- `BlazorBreakdanceTestBase` creates bUnit's `BunitContext` in `TestSetupAsync`, uses the host as bUnit's fallback service provider, and exposes `Render<TComponent>`.
- Helpers set up what components read from the framework: navigation (`NavigateTo`, `Refresh`, `NotFound`, `NavigationHistory`), `AddAuthorization`, `AddPersistentComponentState`, `SetRendererInfo`, `SetTimeProvider`, and keyed services.
- `BlazorWebAppBreakdanceTestBase` hosts Razor Components on `TestServer` for static server rendering.
- Probe components such as `AuthStatusComponent`, `JsConstructorComponent`, and `RendererInfoComponent` let component vendors check auth, JavaScript, and render-mode wiring.

## Install

```bash
dotnet add package Breakdance.Blazor
```

Use the Razor SDK (`Microsoft.NET.Sdk.Razor`) when the test project contains `.razor` files.

## Example

```csharp
using Bunit;
using CloudNimble.Breakdance.Blazor;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MyApp.Components;
using System.Threading.Tasks;

[TestClass]
public class CounterTests : BlazorBreakdanceTestBase
{
    [TestInitialize]
    public Task SetupAsync() => TestSetupAsync();

    [TestCleanup]
    public Task TearDownAsync() => TestTearDownAsync();

    [TestMethod]
    public void Clicking_IncrementsTheCount()
    {
        var cut = Render<Counter>();

        cut.Find("button").Click();

        Assert.AreEqual("Current count: 1", cut.Find("[role='status']").TextContent);
    }
}
```

Register extra services on `TestHostBuilder` before `TestSetupAsync`. The first `Render` or `GetService` freezes bUnit's service provider.

## Target frameworks

.NET 11 and .NET 10. Depends on bUnit 2.15.2 or later.

## Related packages

- [Breakdance.Blazor.Headless](https://www.nuget.org/packages/Breakdance.Blazor.Headless): test a live Interactive Server, WebAssembly, or Auto app instead of an isolated component.
- [Breakdance.AspNetCore](https://www.nuget.org/packages/Breakdance.AspNetCore): the `TestServer` support this package builds on.

## Links

- [Guide: testing Blazor components](https://easyaf.nimbleapps.cloud/breakdance/guides/web/blazor-controls)
- [API reference: Blazor](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/Blazor)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

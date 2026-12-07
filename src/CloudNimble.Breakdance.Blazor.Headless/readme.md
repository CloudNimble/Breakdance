# Breakdance.Blazor.Headless

Host a Blazor Web App on loopback Kestrel and drive it with the Starling engine's `PageSession`. Setup waits until the app is interactive, then tests type and click without managing a browser.

[![Breakdance.Blazor.Headless on NuGet](https://img.shields.io/nuget/vpre/Breakdance.Blazor.Headless?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.Blazor.Headless) [![Breakdance.Blazor.Headless downloads](https://img.shields.io/nuget/dt/Breakdance.Blazor.Headless?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.Blazor.Headless)

## What it does

- `BlazorHeadlessBreakdanceTestBase<TRoot>` maps `TRoot` with `MapRazorComponents` and waits in `TestSetupAsync` until the Interactive Server circuit is ready.
- `UseClientAssembly<TClient>(mode)` switches to `InteractiveMode.WebAssembly` or `InteractiveMode.Auto` and adds the client assembly.
- `Circuit` and `CircuitProbe` assert on circuits opened, closed, and events handled.
- Every page action, assertion, and `BrowserState` method from Breakdance.AspNetCore.Headless is inherited.

## Install

```bash
dotnet add package Breakdance.Blazor.Headless
```

The test project uses the Web SDK (`Microsoft.NET.Sdk.Web`) so that `_framework/blazor.web.js` is served.

## Example

```csharp
using CloudNimble.Breakdance.Blazor.Headless;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MyApp.Components;
using System.Threading.Tasks;

[TestClass]
[DoNotParallelize]
public class CounterTests : BlazorHeadlessBreakdanceTestBase<App>
{
    [TestInitialize]
    public Task SetupAsync() => TestSetupAsync();

    [TestCleanup]
    public Task TearDownAsync() => TestTearDownAsync();

    [TestMethod]
    public async Task Clicking_IncrementsTheCount()
    {
        Circuit.ShouldHaveOpened();

        await ClickAsync("button");

        await ShouldSeeAsync("[role='status']", containing: "Current count: 1");
        (await GetCurrentStateAsync()).ShouldHaveNoErrors();
    }
}
```

`App` is your root component: the one that renders `<Routes>` and loads `blazor.web.js`. Interactive Server is the default mode.

Stock .NET 10 and .NET 11 WebAssembly builds don't boot in Starling, which has no WebAssembly exception handling. To test WebAssembly or Auto, rebuild the client project with exception handling off. That rebuild needs the `wasm-tools` workload (`dotnet workload install wasm-tools`), and the package doesn't set the property for you:

```xml
<PropertyGroup>
  <WasmEnableExceptionHandling>false</WasmEnableExceptionHandling>
</PropertyGroup>
```

## Target frameworks

.NET 11. Depends on Breakdance.AspNetCore.Headless and Microsoft.AspNetCore.Components.WebAssembly.Server.

## Related packages

- [Breakdance.AspNetCore.Headless](https://www.nuget.org/packages/Breakdance.AspNetCore.Headless): the Kestrel and Starling driver this package builds on.
- [Breakdance.Blazor](https://www.nuget.org/packages/Breakdance.Blazor): test one component in isolation with bUnit.

## Links

- [Guide: headless Blazor testing](https://easyaf.nimbleapps.cloud/breakdance/guides/web/blazor-headless)
- [API reference: Blazor.Headless](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/Blazor/Headless)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

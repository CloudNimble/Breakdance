# Breakdance.Blazor.Headless

Kestrel-hosted Blazor tests driven by Starling `PageSession`. Choose Server, WebAssembly, or Auto with `UseClientAssembly<T>(mode)`. Setup waits until that runtime is interactive, then tests type and click without managing the browser.

```csharp
public class TypeaheadTests : BlazorHeadlessBreakdanceTestBase<App>
{
    public TypeaheadTests()
    {
        UseClientAssembly<Client._Imports>(InteractiveMode.Server);
    }

    [TestInitialize]
    public Task SetupAsync() => TestSetupAsync();

    [TestCleanup]
    public Task TearDownAsync() => TestTearDownAsync();

    [TestMethod]
    public async Task Typing_SelectsApple()
    {
        Circuit.ShouldHaveOpened();
        await TypeAsync("input[role='combobox']", "ap");
        await ShouldSeeAsync("[data-option='Apple']");
        await ClickAsync("[data-option='Apple']");
        await ShouldSeeAsync("[data-selected]", containing: "Apple");
        var state = await GetCurrentStateAsync();
        state.ShouldHaveNoErrors();
        await state.SaveAsync("artifacts");
    }
}
```

Inherits `AspNetCoreHeadlessBreakdanceTestBase` from `Breakdance.AspNetCore.Headless`. This package adds render-mode wiring, `CircuitProbe`, and the wait for `setListener` or a WebAssembly `RendererInfo` probe.

Interactive Server is the default. Auto's cold visit uses a Server circuit. Stock .NET 10/11 WebAssembly fails fast in Starling (no WASM exception handling). Rebuild the Client with EH off so Mono boots and `@onclick` runs:

```xml
<PropertyGroup>
  <WasmEnableExceptionHandling>false</WasmEnableExceptionHandling>
</PropertyGroup>
```

That native rebuild needs the `wasm-tools` workload (`dotnet workload install wasm-tools`). Headless does not set the property for you.

Targets `net11.0`.

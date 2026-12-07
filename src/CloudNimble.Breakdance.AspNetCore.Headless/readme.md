# Breakdance.AspNetCore.Headless

Kestrel-hosted ASP.NET Core tests driven by Starling `PageSession`. Setup starts a loopback host, opens a page session, and pumps the event loop. Tests type, click, hover, and capture `BrowserState` without managing the browser.

```csharp
public class HomeTests : AspNetCoreHeadlessBreakdanceTestBase
{
    public HomeTests()
    {
        ConfigureApp = app =>
        {
            app.MapGet("/", () => Results.Content(html, "text/html"));
        };
    }

    [TestInitialize]
    public Task SetupAsync() => TestSetupAsync();

    [TestCleanup]
    public Task TearDownAsync() => TestTearDownAsync();

    [TestMethod]
    public async Task Home_ShowsHeading()
    {
        await ShouldSeeAsync("h1", containing: "Home");
        var state = await GetCurrentStateAsync();
        state.ShouldHaveNoErrors();
        await state.SaveAsync("artifacts");
    }
}
```

Drive the page with `GoToAsync` / `BackAsync` / `ForwardAsync` / `ReloadAsync`, `HoverAsync` + `StyleOfAsync`, `CheckAsync` / `SubmitAsync`, `PressAsync`, `ResizeAsync`, `SetScaleAsync`, and `ScrollToAsync`. Set `RefuseAppNavigations` before setup so page-started link clicks keep the current document. `GetCurrentStateAsync` returns pixels, console, and network; `SaveAsync` writes `{object}_{timestamp}.*` files.

`Breakdance.Blazor.Headless` inherits this base and waits for an Interactive Server circuit. Razor Pages, MVC, and static HTML testers use this package directly.

Targets `net11.0`. Depends on `Starling.Engine`.

# Breakdance.AspNetCore

Test ASP.NET Core apps and APIs on an in-memory `TestServer`, with the same host, dependency injection, and lifecycle as the rest of your Breakdance tests.

[![Breakdance.AspNetCore on NuGet](https://img.shields.io/nuget/vpre/Breakdance.AspNetCore?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.AspNetCore) [![Breakdance.AspNetCore downloads](https://img.shields.io/nuget/dt/Breakdance.AspNetCore?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.AspNetCore)

## What it does

- `AspNetCoreBreakdanceTestBase` builds a `TestServer` from `TestHostBuilder` in `TestSetup` or `TestSetupAsync`, and resolves services from it with `GetService`.
- `AddApis`, `AddMinimalMvc`, `AddViews`, and `AddRazorPages` register the matching MVC services, and take an optional `IApplicationBuilder` callback for the pipeline.
- `AspNetCoreBreakdanceTestBase<TStartup>` hosts an app's own `Startup` class.
- `AspNetCoreTestHelpers.GetTestableHttpServerAsync` and `HttpClientHelpers.GetTestableHttpRequestMessage` build a server or a request without a base class.

## Install

```bash
dotnet add package Breakdance.AspNetCore
```

## Example

```csharp
using CloudNimble.Breakdance.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net;
using System.Threading.Tasks;

[TestClass]
public class HelloTests : AspNetCoreBreakdanceTestBase
{
    [TestInitialize]
    public void Setup()
    {
        AddMinimalMvc(app: builder => builder.Run(context => context.Response.WriteAsync("Hello from TestServer")));
        TestSetup();
    }

    [TestCleanup]
    public void TearDown() => TestTearDown();

    [TestMethod]
    public async Task Root_ReturnsGreeting()
    {
        var response = await TestServer.CreateClient().GetAsync("/");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("Hello from TestServer", await response.Content.ReadAsStringAsync());
    }
}
```

## Target frameworks

.NET 11 and .NET 10. Depends on Microsoft.AspNetCore.Mvc.Testing and Flurl.

## Related packages

- [Breakdance.AspNetCore.Headless](https://www.nuget.org/packages/Breakdance.AspNetCore.Headless): drive pages in a live Kestrel host when the test needs a painted page.
- [Breakdance.DotHttp](https://www.nuget.org/packages/Breakdance.DotHttp): write API tests as `.http` files.
- [Breakdance.Assemblies](https://www.nuget.org/packages/Breakdance.Assemblies): the core package this one builds on.

## Links

- [Guide: ASP.NET Core API testing](https://easyaf.nimbleapps.cloud/breakdance/guides/web/aspnet-core-rest)
- [API reference: AspNetCore](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/AspNetCore)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

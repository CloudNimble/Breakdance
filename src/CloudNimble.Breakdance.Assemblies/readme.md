# Breakdance.Assemblies

The core of Breakdance: a test base class with a real `IHost`, baselines generated from real output, Public API tests, and a generated `CurrentTestContext` for every test framework.

[![Breakdance.Assemblies on NuGet](https://img.shields.io/nuget/vpre/Breakdance.Assemblies?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.Assemblies) [![Breakdance.Assemblies downloads](https://img.shields.io/nuget/dt/Breakdance.Assemblies?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.Assemblies)

## What it does

- `BreakdanceTestBase` keeps an `IHost` with configuration, logging, and dependency injection, with `GetService`, `GetServices`, keyed and scoped service helpers, and setup and teardown methods for test, class, and assembly.
- `[BreakdanceBaseline]` marks a method that writes baseline files. `dotnet breakdance generate` runs it once on the default target framework, or on every target framework with `PerTfm = true`, each on its own runtime.
- `BreakdancePublicApi="Assembly"` on a `ProjectReference`, or `[BreakdancePublicApi<T>]` on a class, generates a baseline writer and a test that fails when that assembly's public API changes.
- `CurrentTestContext` is generated in every test project and typed to its framework: MSTest 3.10 and later, NUnit, xUnit v3, or TUnit. A `LogAndReturnMessageContentAsync` extension is generated with it.
- `ResponseSnapshotCaptureHandler` records real HTTP responses to files, and `ResponseSnapshotReplayHandler` serves them back.
- The package carries Breakdance's analyzers, source generators, and code fixes, which report misconfiguration as `BREAK` diagnostics at build time.

## Install

```bash
dotnet add package Breakdance.Assemblies
```

Breakdance requires C# 14, the default for .NET 10 projects.

## Example

```csharp
using CloudNimble.Breakdance.Assemblies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class WidgetTests : BreakdanceTestBase
{
    public WidgetTests()
    {
        TestHostBuilder.ConfigureServices(services => services.AddSingleton<WidgetService>());
    }

    [TestInitialize]
    public void Setup() => TestSetup();

    [TestCleanup]
    public void TearDown() => TestTearDown();

    [TestMethod]
    public void WidgetService_Resolves()
    {
        var service = GetService<WidgetService>();

        Assert.IsNotNull(service);
        CurrentTestContext.WriteLine($"Resolved {service.GetType().Name}.");
    }
}
```

To fail a test whenever a library's public API changes, mark its project reference, then run `dotnet breakdance generate` once to write `Baselines/<tfm>/MyLibrary.txt`:

```xml
<ProjectReference Include="..\MyLibrary\MyLibrary.csproj" BreakdancePublicApi="Assembly" />
```

## Target frameworks

.NET 11, .NET 10, .NET Standard 2.0, and .NET Framework 4.8.

## Related packages

- [Breakdance](https://www.nuget.org/packages/Breakdance): the `dotnet breakdance` tool that generates baselines.
- [Breakdance.AspNetCore](https://www.nuget.org/packages/Breakdance.AspNetCore), [Breakdance.Blazor](https://www.nuget.org/packages/Breakdance.Blazor), [Breakdance.DotHttp](https://www.nuget.org/packages/Breakdance.DotHttp), [Breakdance.Roslyn](https://www.nuget.org/packages/Breakdance.Roslyn), and the other test packages build on this one.

## Links

- [Quickstart](https://easyaf.nimbleapps.cloud/breakdance/quickstart)
- [Guide: baselines](https://easyaf.nimbleapps.cloud/breakdance/guides/baselines)
- [Guide: test context](https://easyaf.nimbleapps.cloud/breakdance/guides/test-context)
- [API reference: Assemblies](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/Assemblies)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

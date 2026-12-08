# Breakdance

<p align="center">
  <img src="src/breakdance-logo.png" width="128" alt="Breakdance logo: a breakdancer above a city skyline">
</p>

A testing framework for managing the dangerous dance of shipping public APIs.

[![Build and Deploy to NuGet](https://github.com/CloudNimble/Breakdance/actions/workflows/build-and-deploy.yml/badge.svg?branch=main)](https://github.com/CloudNimble/Breakdance/actions/workflows/build-and-deploy.yml)
[![Breakdance.Assemblies on NuGet](https://img.shields.io/nuget/vpre/Breakdance.Assemblies?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.Assemblies)
[![Breakdance.Assemblies downloads](https://img.shields.io/nuget/dt/Breakdance.Assemblies?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.Assemblies)
[![MIT license](https://img.shields.io/github/license/CloudNimble/Breakdance)](LICENSE)

With most tools, you don't know you've broken someone until the GitHub issues arrive. Breakdance puts surface testing in your build, so a change to your public API breaks your build first, and you decide what to do about it before your users find out.

## What it does

- **Baselines from real output.** Mark a method with `[BreakdanceBaseline]` and `dotnet breakdance generate` runs it in your test project, on each target framework's own runtime (.NET Framework 4.8 included), to write the files your tests compare against.
- **Public API tests with no boilerplate.** Add `BreakdancePublicApi="Assembly"` to a `ProjectReference` and Breakdance generates the baseline writer and a test that fails when that assembly's public API changes. The report is written by the compiler from metadata, so nothing loads the assembly at run time.
- **Tests against real hosts.** `BreakdanceTestBase` gives every test an `IHost` with configuration, logging, and dependency injection. Other packages add an in-memory ASP.NET Core `TestServer`, bUnit for Blazor components, live Kestrel pages driven by a headless browser engine, Azurite, `.http` files, and Roslyn analyzer and generator tests.
- **One `CurrentTestContext` for every framework.** Breakdance generates a `CurrentTestContext` property typed to your test framework (MSTest 3.10 and later, NUnit, xUnit v3, TUnit), so no class needs a base class or a `TestContext` property to reach the running test.
- **Build-time diagnostics.** Analyzers in Breakdance.Assemblies report misconfiguration at build time as `BREAK` diagnostics, several with a code fix.

Breakdance works with MSTest, NUnit, xUnit, and TUnit, on Microsoft.Testing.Platform and VSTest.

## Packages

| Package | Version | Downloads | Use it to |
| --- | --- | --- | --- |
| [Breakdance.Assemblies](src/CloudNimble.Breakdance.Assemblies/readme.md) | [![Breakdance.Assemblies version](https://img.shields.io/nuget/vpre/Breakdance.Assemblies?label=)](https://www.nuget.org/packages/Breakdance.Assemblies) | [![Breakdance.Assemblies downloads](https://img.shields.io/nuget/dt/Breakdance.Assemblies?label=)](https://www.nuget.org/packages/Breakdance.Assemblies) | Get `BreakdanceTestBase`, baselines, Public API tests, `CurrentTestContext`, response snapshots, and the analyzers. The test packages below build on it. |
| [Breakdance](src/CloudNimble.Breakdance.Tools/readme.md) (tool) | [![Breakdance version](https://img.shields.io/nuget/vpre/Breakdance?label=)](https://www.nuget.org/packages/Breakdance) | [![Breakdance downloads](https://img.shields.io/nuget/dt/Breakdance?label=)](https://www.nuget.org/packages/Breakdance) | Run `dotnet breakdance generate` to write baselines, and `dotnet breakdance upgrade` to move a solution to 10.0. |
| [Breakdance.AspNetCore](src/CloudNimble.Breakdance.AspNetCore/readme.md) | [![Breakdance.AspNetCore version](https://img.shields.io/nuget/vpre/Breakdance.AspNetCore?label=)](https://www.nuget.org/packages/Breakdance.AspNetCore) | [![Breakdance.AspNetCore downloads](https://img.shields.io/nuget/dt/Breakdance.AspNetCore?label=)](https://www.nuget.org/packages/Breakdance.AspNetCore) | Test ASP.NET Core apps and APIs on an in-memory `TestServer`. |
| [Breakdance.AspNetCore.Headless](src/CloudNimble.Breakdance.AspNetCore.Headless/readme.md) | [![Breakdance.AspNetCore.Headless version](https://img.shields.io/nuget/vpre/Breakdance.AspNetCore.Headless?label=)](https://www.nuget.org/packages/Breakdance.AspNetCore.Headless) | [![Breakdance.AspNetCore.Headless downloads](https://img.shields.io/nuget/dt/Breakdance.AspNetCore.Headless?label=)](https://www.nuget.org/packages/Breakdance.AspNetCore.Headless) | Type, click, hover, and screenshot pages served by a live Kestrel host. |
| [Breakdance.Blazor](src/CloudNimble.Breakdance.Blazor/readme.md) | [![Breakdance.Blazor version](https://img.shields.io/nuget/vpre/Breakdance.Blazor?label=)](https://www.nuget.org/packages/Breakdance.Blazor) | [![Breakdance.Blazor downloads](https://img.shields.io/nuget/dt/Breakdance.Blazor?label=)](https://www.nuget.org/packages/Breakdance.Blazor) | Render and test Razor components with bUnit on Breakdance's host. |
| [Breakdance.Blazor.Headless](src/CloudNimble.Breakdance.Blazor.Headless/readme.md) | [![Breakdance.Blazor.Headless version](https://img.shields.io/nuget/vpre/Breakdance.Blazor.Headless?label=)](https://www.nuget.org/packages/Breakdance.Blazor.Headless) | [![Breakdance.Blazor.Headless downloads](https://img.shields.io/nuget/dt/Breakdance.Blazor.Headless?label=)](https://www.nuget.org/packages/Breakdance.Blazor.Headless) | Drive a live Blazor Interactive Server, WebAssembly, or Auto app. |
| [Breakdance.Azurite](src/CloudNimble.Breakdance.Azurite/README.md) | [![Breakdance.Azurite version](https://img.shields.io/nuget/vpre/Breakdance.Azurite?label=)](https://www.nuget.org/packages/Breakdance.Azurite) | [![Breakdance.Azurite downloads](https://img.shields.io/nuget/dt/Breakdance.Azurite?label=)](https://www.nuget.org/packages/Breakdance.Azurite) | Run tests against Azure Blob, Queue, and Table storage in a managed Azurite instance. |
| [Breakdance.DotHttp](src/CloudNimble.Breakdance.DotHttp/readme.md) | [![Breakdance.DotHttp version](https://img.shields.io/nuget/vpre/Breakdance.DotHttp?label=)](https://www.nuget.org/packages/Breakdance.DotHttp) | [![Breakdance.DotHttp downloads](https://img.shields.io/nuget/dt/Breakdance.DotHttp?label=)](https://www.nuget.org/packages/Breakdance.DotHttp) | Turn `.http` files into tests, with variables, environments, and request chaining. |
| [Breakdance.Roslyn](src/CloudNimble.Breakdance.Roslyn/readme.md) | [![Breakdance.Roslyn version](https://img.shields.io/nuget/vpre/Breakdance.Roslyn?label=)](https://www.nuget.org/packages/Breakdance.Roslyn) | [![Breakdance.Roslyn downloads](https://img.shields.io/nuget/dt/Breakdance.Roslyn?label=)](https://www.nuget.org/packages/Breakdance.Roslyn) | Test analyzers, code fixes, and source generators with Microsoft.CodeAnalysis.Testing. |
| [Breakdance.WebApi](src/CloudNimble.Breakdance.WebApi/readme.md) | [![Breakdance.WebApi version](https://img.shields.io/nuget/vpre/Breakdance.WebApi?label=)](https://www.nuget.org/packages/Breakdance.WebApi) | [![Breakdance.WebApi downloads](https://img.shields.io/nuget/dt/Breakdance.WebApi?label=)](https://www.nuget.org/packages/Breakdance.WebApi) | Test ASP.NET Web API 2 controllers on .NET Framework 4.8 in memory. |
| Breakdance.Claude | | | Coming soon. |
| [Breakdance.Extensions.MSTest2](src/CloudNimble.Breakdance.Extensions.MSTest2/readme.md) | [![Breakdance.Extensions.MSTest2 version](https://img.shields.io/nuget/vpre/Breakdance.Extensions.MSTest2?label=)](https://www.nuget.org/packages/Breakdance.Extensions.MSTest2) | [![Breakdance.Extensions.MSTest2 downloads](https://img.shields.io/nuget/dt/Breakdance.Extensions.MSTest2?label=)](https://www.nuget.org/packages/Breakdance.Extensions.MSTest2) | **Retired.** Use the generated `CurrentTestContext` in Breakdance.Assemblies instead. |

## Install

Add Breakdance.Assemblies to your test project, plus any package from the table above:

```bash
dotnet add package Breakdance.Assemblies
```

Install the tool once to generate baselines:

```bash
dotnet tool install --global Breakdance
```

Breakdance 10.0 requires the .NET 10 SDK or later and C# 14, the default for .NET 10 projects.

## Quickstart

Derive a test class from `BreakdanceTestBase`, register the real services your code uses, and build the host in setup:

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

`CurrentTestContext` is generated in your test project, so there is no `TestContext` property to declare.

### Guard a public API

Mark the library's project reference in your test project:

```xml
<ProjectReference Include="..\MyLibrary\MyLibrary.csproj" BreakdancePublicApi="Assembly" />
```

Then generate the baseline from the folder that holds your solution, and run your tests:

```bash
dotnet breakdance generate
dotnet test
```

The tool writes `Baselines/<tfm>/MyLibrary.txt`, and the generated test fails whenever the library's public API no longer matches it. Commit the files under `Baselines`: developers generate them, and CI only runs the tests that read them.

To write a baseline of your own, put `[BreakdanceBaseline]` on a method. Breakdance passes the test project's folder to a `string` parameter, and the target framework to a parameter named `tfm`:

```csharp
[BreakdanceBaseline]
public void WriteWidgetReport(string projectPath)
{
    var report = new WidgetService().GetReport();
    Directory.CreateDirectory(Path.Combine(projectPath, "Baselines"));
    File.WriteAllText(Path.Combine(projectPath, "Baselines", "WidgetReport.txt"), report);
}

[TestMethod]
public void WidgetReport_MatchesBaseline()
{
    var baseline = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Baselines", "WidgetReport.txt"));

    Assert.AreEqual(baseline, new WidgetService().GetReport());
}
```

Breakdance copies everything under `Baselines` to the test output folder, so the test reads the file on any machine.

## Upgrading to 10.0

Run `dotnet breakdance upgrade` in the folder that holds your solution. It removes the obsolete `[BreakdanceTestAssembly]` items, moves classes off `BreakdanceMSTestBase`, and replaces Breakdance.Extensions.MSTest2 with Breakdance.Assemblies at the same version. Run `dotnet breakdance generate` once afterwards, because Public API baselines written by the old reflection report no longer match. The [changelog](CHANGELOG.md) lists every breaking change, including the renumbered diagnostic IDs.

## Resources

- [Documentation](https://easyaf.nimbleapps.cloud/breakdance): guides and API reference.
- [Quickstart](https://easyaf.nimbleapps.cloud/breakdance/quickstart): get up and running.
- [Guides](https://easyaf.nimbleapps.cloud/breakdance/guides): web and API testing, snapshots, and Azure Storage.
- [Changelog](CHANGELOG.md): breaking changes, features, and fixes for each release.
- [Specs](specs): design notes for baseline generation, diagnostics, test context, and Roslyn testing.
- [Issues](https://github.com/CloudNimble/Breakdance/issues): bug reports and feature requests.

## Contributing

Read the [contribution guidelines](.github/CONTRIBUTING.md) before you open a pull request, and follow the [Code of Conduct](CODE_OF_CONDUCT.md) in every CloudNimble space. Report conduct problems to <opensource@nimbleapps.cloud>. Thank you to everyone in the [contributors graph](https://github.com/CloudNimble/Breakdance/graphs/contributors).

## License

Breakdance is released under the [MIT License](LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

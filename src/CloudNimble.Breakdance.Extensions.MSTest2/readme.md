# Breakdance.Extensions.MSTest2 (retired)

**This package is retired. Use the generated `CurrentTestContext` in [Breakdance.Assemblies](https://www.nuget.org/packages/Breakdance.Assemblies) instead.**

[![Breakdance.Extensions.MSTest2 on NuGet](https://img.shields.io/nuget/vpre/Breakdance.Extensions.MSTest2?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.Extensions.MSTest2) [![Breakdance.Extensions.MSTest2 downloads](https://img.shields.io/nuget/dt/Breakdance.Extensions.MSTest2?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.Extensions.MSTest2)

## Why it's retired

Breakdance 10.0 generates in every test project what this package used to provide:

| Breakdance.Extensions.MSTest2 | Replacement in Breakdance.Assemblies |
| --- | --- |
| `BreakdanceMSTestBase` and its `TestContext` property | `BreakdanceTestBase` plus the generated `CurrentTestContext` property, typed to MSTest's `TestContext` |
| `TestContext.LogAndReturnMessageContentAsync(response)` | The generated `LogAndReturnMessageContentAsync` extension, with the same signature |

The generated code works in any class, after an `await`, and in tests that run in parallel, with no base class or property to declare. It also works for NUnit, xUnit v3, and TUnit.

In 10.0, a class that derives from `BreakdanceMSTestBase` gets warning `BREAK7001`, and a call to this package's `LogAndReturnMessageContentAsync` gets `CS0618`.

## Migrate in one command

Install the Breakdance tool, then run the upgrade in the folder that holds your solution:

```bash
dotnet tool install --global Breakdance
dotnet breakdance upgrade
```

The upgrade moves every class off `BreakdanceMSTestBase` and replaces `TestContext` with `CurrentTestContext`, then replaces the Breakdance.Extensions.MSTest2 package reference with Breakdance.Assemblies at the same version, in every project file under the solution's folder. Calls to `LogAndReturnMessageContentAsync` compile unchanged.

Check these by hand afterwards:

- A package reference in an imported file, such as `Directory.Build.props`, isn't changed. Replace it there.
- This package brought in MSTest.TestFramework and Breakdance.DotHttp. If your project used either only through this package, add it directly.
- `CurrentTestContext` needs MSTest 3.10 or later. Breakdance.Extensions.MSTest2 9.0.0 and later already required MSTest 4.

## Migrate by hand

1. Replace the package:

   ```bash
   dotnet remove package Breakdance.Extensions.MSTest2
   dotnet add package Breakdance.Assemblies
   ```

2. Derive from `BreakdanceTestBase` instead of `BreakdanceMSTestBase`, and use `CurrentTestContext` wherever you used `TestContext`.

Before:

```csharp
using CloudNimble.Breakdance.Extensions.MSTest2;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net.Http;
using System.Threading.Tasks;

[TestClass]
public class OrdersTests : BreakdanceMSTestBase
{
    [TestMethod]
    public async Task GetOrder_LogsTheResponse()
    {
        using var response = new HttpResponseMessage { Content = new StringContent("{\"id\":1}") };

        var content = await TestContext.LogAndReturnMessageContentAsync(response);

        Assert.AreEqual("{\"id\":1}", content);
        TestContext.WriteLine($"Ran {TestContext.TestName}.");
    }
}
```

After:

```csharp
using CloudNimble.Breakdance.Assemblies;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net.Http;
using System.Threading.Tasks;

[TestClass]
public class OrdersTests : BreakdanceTestBase
{
    [TestMethod]
    public async Task GetOrder_LogsTheResponse()
    {
        using var response = new HttpResponseMessage { Content = new StringContent("{\"id\":1}") };

        var content = await CurrentTestContext.LogAndReturnMessageContentAsync(response);

        Assert.AreEqual("{\"id\":1}", content);
        CurrentTestContext.WriteLine($"Ran {CurrentTestContext.TestName}.");
    }
}
```

## Target frameworks

.NET 11, .NET 10, and .NET Standard 2.0.

## Related packages

- [Breakdance.Assemblies](https://www.nuget.org/packages/Breakdance.Assemblies): the replacement.
- [Breakdance](https://www.nuget.org/packages/Breakdance): the `dotnet breakdance` tool that runs the upgrade.

## Links

- [Guide: test context](https://easyaf.nimbleapps.cloud/breakdance/guides/test-context)
- [API reference: Extensions.MSTest2](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/Extensions/MSTest2)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

# Breakdance.Roslyn

Test Roslyn analyzers, code fixes, and source generators with Microsoft.CodeAnalysis.Testing, configured once in a base class.

[![Breakdance.Roslyn on NuGet](https://img.shields.io/nuget/vpre/Breakdance.Roslyn?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.Roslyn) [![Breakdance.Roslyn downloads](https://img.shields.io/nuget/dt/Breakdance.Roslyn?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.Roslyn)

## What it does

- `BreakdanceRoslynTestBase` returns Microsoft's own test types from `CreateAnalyzerTest<TAnalyzer>`, `CreateCodeFixTest<TAnalyzer, TCodeFix>`, and `CreateGeneratorTest<TGenerator>`, already configured.
- References come from the runtime the tests run on (`RuntimeReferences`), so nothing is downloaded. Override `GetReferences()` and `LanguageVersion` once per class.
- `RunGenerator` returns a generator's sources, diagnostics, and tracked steps, and rethrows a generator's exception as the inner exception.
- `VerifyGeneratorCaching` fails when an edit that doesn't change a generator's inputs recomputes a named step or an output.
- `GeneratorBaselineHelpers` keeps generator output as baselines, and checks such as `VerifyExportAttributes` and `VerifyGeneratorStopsWhenCancelled` catch problems the compiler would hit later.

It references no test framework and throws on failure, so it works the same in MSTest, NUnit, xUnit v3, and TUnit. It supports C# only.

## Install

```bash
dotnet add package Breakdance.Roslyn
```

## Example

```csharp
using CloudNimble.Breakdance.Roslyn;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

[TestClass]
public class ClassNamesGeneratorTests : BreakdanceRoslynTestBase
{
    [TestMethod]
    public void Generator_ListsEveryClass()
    {
        var result = RunGenerator(new ClassNamesGenerator(), "class B { } class A { }");

        var source = result.Results.Single().GeneratedSources.Single().SourceText.ToString();
        StringAssert.Contains(source, "\"A,B\"");
    }

    [TestMethod]
    public void Generator_Caches() =>
        VerifyGeneratorCaching(new ClassNamesGenerator(),
            "class A { void M() { } }",
            "class A { void M() { int x = 1; } }",
            ["Names"]);
}
```

`ClassNamesGenerator` stands for your own incremental generator. Its pipeline names a step `Names` with `WithTrackingName`.

## Target frameworks

.NET 11 and .NET 10. Depends on the Microsoft.CodeAnalysis.CSharp analyzer, code fix, and source generator testing packages and Microsoft.CodeAnalysis.CSharp.Workspaces 5.x.

## Related packages

- [Breakdance.Assemblies](https://www.nuget.org/packages/Breakdance.Assemblies): `[BreakdanceBaseline]`, used to write generator baselines with `dotnet breakdance generate`.

## Links

- [Guide: testing Roslyn analyzers and generators](https://easyaf.nimbleapps.cloud/breakdance/guides/roslyn)
- [API reference: Roslyn](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/Roslyn)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

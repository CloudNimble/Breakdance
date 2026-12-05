# Spec: Breakdance.Roslyn

Status: Built (section 4); Proposed (section 6)

Every capability is marked **Verified** (prototyped and run, or covered by an automated test that is named) or **Proposed**.

## 1. Problem

Breakdance.Blazor makes bUnit pleasant by wrapping it in a Breakdance base class. Breakdance.Roslyn does the same for Microsoft.CodeAnalysis.Testing (`Microsoft.CodeAnalysis.CSharp.Analyzer.Testing`, `.CodeFix.Testing`, `.SourceGenerators.Testing`), which is capable but hard to use.

The complaints below were read on 2026-12-04 from the 80 most-upvoted open issues in `dotnet/roslyn-sdk`, where 1.1.4 was developed, and from a search of `dotnet/roslyn`, which now holds the library under `src/RoslynSdk` (roslyn-sdk #1265 proposes the merge). Each issue's body was read, not only its title.

| Issue | Complaint |
|---|---|
| [roslyn-sdk #1080](https://github.com/dotnet/roslyn-sdk/issues/1080) Improve usability of testing framework | Every setting needs a derived test class; adding an assembly, an analyzer or a language version, or reading generator output, takes an expert |
| [roslyn-sdk #597](https://github.com/dotnet/roslyn-sdk/issues/597) (19 comments), [#1111](https://github.com/dotnet/roslyn-sdk/issues/1111) | No obvious way to add a reference, or an assembly the solution builds |
| [roslyn-sdk #1209](https://github.com/dotnet/roslyn-sdk/issues/1209) | `ReferenceAssemblies` resolves packages with the user's NuGet config and ignores directory-scoped configs |
| [roslyn-sdk #1211](https://github.com/dotnet/roslyn-sdk/issues/1211), [roslyn #86477](https://github.com/dotnet/roslyn/issues/86477) | The built-in reference sets lag .NET: the .NET 9 set was a preview, and there is no .NET 11 set although .NET 11 is out |
| [roslyn-sdk #1188](https://github.com/dotnet/roslyn-sdk/issues/1188), [#1239](https://github.com/dotnet/roslyn-sdk/issues/1239) | No documented way to give a generator MSBuild properties or a language version |
| [roslyn-sdk #1061](https://github.com/dotnet/roslyn-sdk/issues/1061) | A generator that throws produces "Expected source file list to match" instead of its exception |
| [roslyn-sdk #1074](https://github.com/dotnet/roslyn-sdk/issues/1074) | Generated output must be written into the test in advance, in full; there is no way to read it and verify it another way |
| [roslyn-sdk #1087](https://github.com/dotnet/roslyn-sdk/issues/1087) | With two generators in a test, there is no way to check only one generator's output |
| [roslyn-sdk #1121](https://github.com/dotnet/roslyn-sdk/issues/1121) | A generator test with no source files fails an assertion |
| [roslyn-sdk #1087](https://github.com/dotnet/roslyn-sdk/issues/1087), [#1074](https://github.com/dotnet/roslyn-sdk/issues/1074) (maintainer, both: a future "API to test incrementality") | No way to test that a generator caches |
| [roslyn-sdk #1259](https://github.com/dotnet/roslyn-sdk/issues/1259), [#1046](https://github.com/dotnet/roslyn-sdk/issues/1046) | The testing packages' NuGet dependencies cause NuGet warnings and errors in consumers: #1259 is an NU1109 downgrade of `System.Security.Cryptography.ProtectedData` through NuGet.Packaging 7.0.3; #1046 is warnings on install |
| [roslyn-sdk #1228](https://github.com/dotnet/roslyn-sdk/issues/1228) | Test code strings get no C# highlighting without `[StringSyntax("C#-test")]` |

[roslyn-sdk #1165](https://github.com/dotnet/roslyn-sdk/issues/1165) asks for BenchmarkDotNet helpers for analyzers; Breakdance's benchmarks project (spec 04) already covers its own generators, and this package does not address it.

## 2. Inheritance

`BreakdanceRoslynTestBase` derives from `BreakdanceTestBase` and composes Microsoft's test types, as `BlazorBreakdanceTestBase` composes bUnit. It does not derive from `AnalyzerTest<TVerifier>`:

- Microsoft's test types are one object per run: they hold the code, the expected diagnostics and the generated sources, and each is bound to one analyzer, code fix or generator type through its generic arguments. A test class deriving from one could test one analyzer, and its tests would share that state.
- NUnit runs a fixture's tests on one instance unless told otherwise, so per-test state on the test class races when tests run in parallel. The base class keeps no state: its factories return a new test object per call, and its settings are virtual members, not settable properties.
- Deriving from `BreakdanceTestBase` costs one `Host.CreateDefaultBuilder()` per test class instance; the host is only built if the test calls `TestSetup`. It gives Roslyn tests the same lifecycle and services as every other Breakdance test, and `CurrentTestContext` works in it like anywhere else.

Earlier, while the question was whether a Roslyn base class needed dependency injection, the answer given was that it did not need `BreakdanceTestBase`. That was about DI alone. What decided it is that Microsoft's types cannot be a test class's base safely, and Breakdance's can.

## 3. Dependencies

| Package | Range | Why |
|---|---|---|
| `Microsoft.CodeAnalysis.CSharp.Analyzer.Testing`, `.CodeFix.Testing`, `.SourceGenerators.Testing` | `[1.1.4, 2.0.0)` | 1.1.4 is the latest release |
| `Microsoft.CodeAnalysis.CSharp.Workspaces` | `[5.0.0, 6.0.0)` | 5.0 is the first Roslyn that parses C# 14, which Breakdance requires (BREAK0400). Verified: a prototype on 5.0.0 with the 1.1.4 packages compiled a C# 14 extension block |
| `System.Security.Cryptography.Pkcs` | `[10.0.15, 12.0.0)` | Replaces the 9.0.6 that NuGet.Packaging 7.0.x brings, which has known vulnerabilities and fails a build that treats warnings as errors (NU1902, NU1903; seen in the prototype). Verified: the package and test project build with no NuGet warnings. The ProtectedData downgrade in #1259 only affects projects that pin it below 9.0.6 centrally, and is not addressed |

Target frameworks: net11.0 and net10.0, like Breakdance.Blazor. The package was scaffolded as `src/Breakdance.Roslyn` with namespace `Breakdance.Roslyn`; it was moved to `src/CloudNimble.Breakdance.Roslyn`, namespace `CloudNimble.Breakdance.Roslyn`, to match every other package.

## 4. Design

```csharp
[TestClass]
public class NamingAnalyzerTests : BreakdanceRoslynTestBase
{
    // Once per class: what the code under test needs (#597, #1111).
    public override IEnumerable<MetadataReference> GetReferences() =>
        base.GetReferences().Append(MetadataReference.CreateFromFile(typeof(MyLibraryType).Assembly.Location));

    [TestMethod]
    public async Task Analyze_ReportsTheBadName()
    {
        var expected = new DiagnosticResult(NamingAnalyzer.Rule).WithLocation(0).WithArguments("Bad");
        var test = CreateAnalyzerTest<NamingAnalyzer>("class {|#0:Bad|} { }", expected);
        test.SetLanguageVersion(LanguageVersion.CSharp12);
        await test.RunAsync(CurrentTestContext.CancellationToken);
    }

    [TestMethod]
    public void Generator_ReadsTheRootNamespace()
    {
        var result = RunGenerator(new MyGenerator(), "partial class A { }", new Dictionary<string, string> { ["RootNamespace"] = "MyApp" });
        // result.Results[0].GeneratedSources: assert with anything, or snapshot it.
    }

    [TestMethod]
    public void Generator_Caches() =>
        VerifyGeneratorCaching(new MyGenerator(), "class A { void M() { } }", "class A { void M() { int x = 1; } }", ["Names"]);
}
```

| Member | Does | Fixes | Verified by (`BreakdanceRoslynTestBaseTests`) |
|---|---|---|---|
| `RuntimeReferences` | The running shared framework's assemblies, read once per process | #597, #1209, #1211, roslyn #86477 | `RuntimeReferences_HoldTheSharedFrameworkOnly`. No download: with no package set, `ReferenceAssemblies.ResolveCoreAsync` loads the NuGet settings and creates `%TEMP%\test-packages` but resolves nothing (read from source, `src/RoslynSdk/.../ReferenceAssemblies.cs`) |
| `GetReferences()` (virtual) | The references every test in the class gets; override to add assemblies | #597, #1111 | Every test in `BreakdanceRoslynTestBaseTests`, which adds MSTest, Breakdance.Assemblies and Breakdance.Extensions.MSTest2 and fails to compile its sources without them |
| `LanguageVersion` (virtual) | The C# version for the class; defaults to `Latest` | #1080, #1239 | `LanguageVersionOverrideTests` (C# 12 reaches both a factory test and `RunGenerator`) |
| `ConfigureTest(test)` (virtual) | Applies the above to a Microsoft test; every factory calls it | #1080 | All factory tests |
| `CreateAnalyzerTest<TAnalyzer>`, `CreateCodeFixTest<TAnalyzer, TCodeFix>`, `CreateGeneratorTest<TGenerator>` | Return Microsoft's own test types, configured, so all of their features still work | #1080 | `CreateAnalyzerTest_WithAnOlderLanguageVersion_ReportsBreak0400`, `CreateAnalyzerTest_WhenTheDiagnosticIsMissing_Fails`, `CreateCodeFixTest_MovesClassesOffBreakdanceMSTestBase_AcrossFiles` |
| `[StringSyntax("C#-test")]` on every source parameter | Editors highlight the strings as C# | #1228 | Not testable; as requested in the issue |
| `SolutionState.AddBuildProperty(name, value)` | Writes a global analyzer config per property, as `CompilerVisibleProperty` does | #1188 | `CreateGeneratorTest_AddBuildProperty_GivesTheGeneratorEveryProperty` (two properties) |
| `AnalyzerTest<TVerifier>.SetLanguageVersion(version)` | Per-test language version, as a solution transform; works with any verifier | #1080, #1239 | `CreateAnalyzerTest_WithAnOlderLanguageVersion_ReportsBreak0400` |
| `RunGenerator(generator, source, buildProperties)` | Runs one generator and returns its sources, diagnostics and steps; throws with the generator's exception as the inner exception; accepts no source | #1061, #1074, #1121, #1188 | `RunGenerator_ReturnsWhatBreakdancesGeneratorProduced`, `RunGenerator_GivesTheGeneratorTheBuildProperties_AndRunsWithNoSource`, `RunGenerator_WhenTheGeneratorThrows_ReportsTheException` |
| `VerifyGeneratorCaching(generator, source, editedSource, trackingNames, buildProperties)` | Runs twice across an edit; every named step and every output must be `Cached` or `Unchanged`; a missing name, no outputs, or a recomputed output fails | #1074, #1087 | `VerifyGeneratorCaching_PassesForGeneratorsThatKeepOnlyValues` (including `BreakdanceTestContextGenerator`), `..._FailsForAGeneratorThatCarriesTheCompilation`, `..._WithNoTrackingNames_StillChecksEveryOutput`, `..._FailsWhenTheEditChangesTheInput`, `..._FailsForAStepThatDoesNotExist` |

Failures are thrown as exceptions (Microsoft's `DefaultVerifier`, or `InvalidOperationException`), and the package references no test framework, so it is not tied to one. It has been run in MSTest only.

The extension classes follow the rule in `CLAUDE.md`: `Roslyn_SolutionStateExtensions` and `Roslyn_AnalyzerTestExtensions`, in `Microsoft.CodeAnalysis.Testing`, the namespace of the types they extend.

## 5. Tests

`CloudNimble.Breakdance.Tests.Roslyn`, MSTest on Microsoft.Testing.Platform, net11.0 and net10.0. The subjects are Breakdance's own analyzers, code fix and generators, and four generators written to pass or fail a check: `BuildPropertyGenerator`, `ClassNamesGenerator`, `CompilationCarryingGenerator`, `ThrowingGenerator`. They have no `[Generator]` attribute, which would raise RS1036, RS1038 and RS1041 in a test assembly; tests construct them directly. The project also checks the package's Public API baseline.

The existing tests in `Tests.Analyzers` stay there: that project compiles against Roslyn 4.8.0, the version the analyzers ship against, and Breakdance.Roslyn needs 5.0.

## 6. Proposed

| Capability | Fixes | State |
|---|---|---|
| Generator output baselines: write each generated file under `Baselines/` with `dotnet breakdance generate` and compare on later runs, per generator | #1074, #1087 | Proposed |
| An isolated load check that fails an analyzer or generator that touches `Microsoft.CodeAnalysis.Workspaces`, which the command-line compiler does not load (RS1038). Workspaces assemblies must throw in the load context, not return null, or the default context supplies them | RS1038 | Prototyped: a clean analyzer passed, an analyzer reading `FormattingOptions.UseTabs` failed in isolation and passed in the default context. Only code paths that run are checked |
| References to a project the solution builds, with its resolved dependencies, generated at build time from an MSBuild item | #1111 | Proposed |
| Checks that each analyzer, code fix and generator carries its export attribute | #1182, #1183, #1184 | Proposed |
| Checks that generated files are marked auto-generated, and that a generator stops promptly when cancelled | #1095, #1098 | Proposed |
| `VerifyGeneratorCaching` for generators that read additional files | | Proposed |

## 7. Limits

- C# only; Visual Basic is not supported.
- `RuntimeReferences` is the framework the tests run on, so a test running on net11.0 compiles against net11.0. A test that must compile against another framework sets `ReferenceAssemblies` itself.
- `VerifyGeneratorCaching` compiles one source file and replaces it with the edit.
- `AddBuildProperty` writes the value into an analyzer config file, so the compiler's config parser reads it; `RunGenerator` and `VerifyGeneratorCaching` pass it unparsed. A value with `;` or `#`, which start comments in config files, can reach the generator differently on the two paths.
- The Public API baseline is written by Breakdance's report writer, which currently prints optional parameters as `params` and omits generic method type parameters.

---

[Index](02-baseline-generation.md) · [Previous: CurrentTestContext](05-current-test-context.md) · [Next: Roslyn-versioned analyzers](07-roslyn-versioned-analyzers.md)

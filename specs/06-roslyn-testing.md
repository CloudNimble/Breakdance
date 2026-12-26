# Spec: Breakdance.Roslyn

Status: Built (sections 4 and 6), except #1111, which is not planned

Every capability is marked **Verified** (prototyped and run, or covered by an automated test that is named) or **Proposed**.

## 1. Problem

Breakdance.Blazor makes bUnit pleasant by wrapping it in a Breakdance base class. Breakdance.Roslyn does the same for Microsoft.CodeAnalysis.Testing (`Microsoft.CodeAnalysis.CSharp.Analyzer.Testing`, `.CodeFix.Testing`, `.SourceGenerators.Testing`), which is capable but hard to use.

The complaints below were read on 2026-12-04 from the 80 most-upvoted open issues in `dotnet/roslyn-sdk`, where 1.1.4 was developed, and from a search of `dotnet/roslyn`, which now holds the library under `src/RoslynSdk` (roslyn-sdk #1265 proposes the merge). Each issue's body was read, not only its title.

| Status | Issue | Complaint |
|---|---|---|
| Fixed: the factories, `ConfigureTest`, `LanguageVersion` | [roslyn-sdk #1080](https://github.com/dotnet/roslyn-sdk/issues/1080) Improve usability of testing framework | Every setting needs a derived test class; adding an assembly, an analyzer or a language version, or reading generator output, takes an expert |
| Fixed for #597 with `GetReferences()`; #1111's build-time references are not planned | [roslyn-sdk #597](https://github.com/dotnet/roslyn-sdk/issues/597) (19 comments), [#1111](https://github.com/dotnet/roslyn-sdk/issues/1111) | No obvious way to add a reference, or an assembly the solution builds |
| Fixed: `RuntimeReferences`, nothing is downloaded | [roslyn-sdk #1209](https://github.com/dotnet/roslyn-sdk/issues/1209) | `ReferenceAssemblies` resolves packages with the user's NuGet config and ignores directory-scoped configs |
| Fixed: `RuntimeReferences` follows the runtime the tests run on | [roslyn-sdk #1211](https://github.com/dotnet/roslyn-sdk/issues/1211), [roslyn #86477](https://github.com/dotnet/roslyn/issues/86477) | The built-in reference sets lag .NET: the .NET 9 set was a preview, and there is no .NET 11 set although .NET 11 is out |
| Fixed: `AddBuildProperty`, `SetLanguageVersion`, the `buildProperties` parameters | [roslyn-sdk #1188](https://github.com/dotnet/roslyn-sdk/issues/1188), [#1239](https://github.com/dotnet/roslyn-sdk/issues/1239) | No documented way to give a generator MSBuild properties or a language version |
| Fixed: `RunGenerator` throws with the generator's exception | [roslyn-sdk #1061](https://github.com/dotnet/roslyn-sdk/issues/1061) | A generator that throws produces "Expected source file list to match" instead of its exception |
| Fixed: `RunGenerator` returns the output; `GeneratorBaselineHelpers` keeps it as baselines | [roslyn-sdk #1074](https://github.com/dotnet/roslyn-sdk/issues/1074) | Generated output must be written into the test in advance, in full; there is no way to read it and verify it another way |
| Fixed: `GeneratorBaselineHelpers` keeps one folder per generator and can compare one generator alone | [roslyn-sdk #1087](https://github.com/dotnet/roslyn-sdk/issues/1087) | With two generators in a test, there is no way to check only one generator's output |
| Fixed: `RunGenerator` accepts no source | [roslyn-sdk #1121](https://github.com/dotnet/roslyn-sdk/issues/1121) | A generator test with no source files fails an assertion |
| Fixed: `VerifyGeneratorCaching` | [roslyn-sdk #1087](https://github.com/dotnet/roslyn-sdk/issues/1087), [#1074](https://github.com/dotnet/roslyn-sdk/issues/1074) (maintainer, both: a future "API to test incrementality") | No way to test that a generator caches |
| Partly: the Pkcs pin removes NU1902/NU1903; the ProtectedData downgrade is not addressed (section 3) | [roslyn-sdk #1259](https://github.com/dotnet/roslyn-sdk/issues/1259), [#1046](https://github.com/dotnet/roslyn-sdk/issues/1046) | The testing packages' NuGet dependencies cause NuGet warnings and errors in consumers: #1259 is an NU1109 downgrade of `System.Security.Cryptography.ProtectedData` through NuGet.Packaging 7.0.3; #1046 is warnings on install |
| Fixed: `[StringSyntax("C#-test")]` | [roslyn-sdk #1228](https://github.com/dotnet/roslyn-sdk/issues/1228) | Test code strings get no C# highlighting without `[StringSyntax("C#-test")]` |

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

| Member | Does | Fixes | Status: built, and verified by (`BreakdanceRoslynTestBaseTests` unless named) |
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
| `VerifyGeneratorCaching(generator, source, editedSource, trackingNames, buildProperties, additionalFiles, editedAdditionalFiles)` | Runs twice across an edit; every named step and every output must be `Cached` or `Unchanged`; a missing name, no outputs, or a recomputed output fails. Additional files keep their instance across the edit unless their text changes, as in the IDE; `editedAdditionalFiles` is the full set after the edit, so files can be changed, added or removed | #1074, #1087 | `VerifyGeneratorCaching_PassesForGeneratorsThatKeepOnlyValues` (including `BreakdanceTestContextGenerator`), `..._FailsForAGeneratorThatCarriesTheCompilation`, `..._WithNoTrackingNames_StillChecksEveryOutput`, `..._FailsWhenTheEditChangesTheInput`, `..._FailsForAStepThatDoesNotExist`, `..._WithAdditionalFiles_PassesWhenTheGeneratorDoesNotUseTheEditedText`, `..._FailsWhenTheGeneratorReadsTheEditedText`, `..._KeepsFilesCachedAcrossACodeEdit`, `..._FailsWhenAFileIsAdded` |
| `RunGenerator(..., additionalFiles)` | Gives the generator the project's `AdditionalFiles`, by path and text | | `RunGenerator_GivesTheGeneratorTheAdditionalFiles` |
| `GeneratorBaselineHelpers.WriteBaseline(projectPath, name, result, generator)`, `VerifyBaseline(name, result, generator, rootPath)` | Writes each generated file to `Baselines/Generators/<name>/<generator type>/<hint name>.txt` from a `[BreakdanceBaseline]` method, so `dotnet breakdance generate` writes it; compares later runs and reports missing, new and changed files, with the first changed line. One folder per generator, and an optional filter to one generator. Writing replaces the generator's folder, so files it no longer writes go. `.txt` keeps the build from compiling the baselines | #1074, #1087 | `GeneratorBaselineTests` (8 tests), including `VerifyBaseline_MatchesTheBaselineThisProjectKeeps` against `Baselines/Generators/TwoClasses`, written by `dotnet breakdance generate` |
| `VerifyAnalyzerRunsWithoutWorkspacesAsync<TAnalyzer>(source, buildProperties)`, `VerifyGeneratorRunsWithoutWorkspaces<TGenerator>(source, buildProperties)` | Loads the analyzer's or generator's assembly again in `CommandLineCompilerLoadContext`, which throws for every `Microsoft.CodeAnalysis.*` assembly `csc` does not ship (SDK 11.0.100 ships only `Microsoft.CodeAnalysis`, `.CSharp` and `.VisualBasic`) and shares the framework and those three with the test; runs it on the source and fails when it asked for a refused assembly or threw | RS1038 | `CommandLineCompilerTests`: Breakdance's own analyzers (on code that makes every baseline rule report) and all three generators pass, although `Breakdance.Analyzers` references Workspaces for its code fixes; `WorkspacesAnalyzer` and `WorkspacesGenerator` fail, and pass in the test's own context |
| `VerifyExportAttributes(assembly, language)` | Every concrete analyzer, suppressor, code fix, refactoring and generator must carry `[DiagnosticAnalyzer]`, `[ExportCodeFixProvider]`, `[ExportCodeRefactoringProvider]` or `[Generator]` listing the language; `DocumentKinds` must not be empty (invalid names already throw in Roslyn's setter, reported as unreadable) and every `DocumentExtensions` entry must start with a period | #1182, #1183, #1184 | `ExportAttributeTests`: `Breakdance.Analyzers` passes; this assembly reports the unexported generators and analyzer, the Visual Basic-only analyzer, and a code fix whose extension lacks its period; Visual Basic is checked when asked |
| `VerifyGeneratedCodeIsMarked(result)` | Every generated file must be marked by Roslyn's own rules (`GeneratedCodeUtilities`): a `.g.cs`, `.g.i.cs`, `.generated.cs` or `.designer.cs` hint name, a `TemporaryGeneratedFile_` prefix, or a leading comment with `<auto-generated` or `<autogenerated` | #1095 | `GeneratedCodeTests`: Breakdance's baseline generator and a name-marked file pass; a generator with one file marked each way and one unmarked reports only the unmarked one |
| `VerifyGeneratorStopsWhenCancelled(generator, source, allowed, buildProperties)` | Runs once to warm up and once to measure; a run no longer than `allowed` (default 100 ms) passes; otherwise a third run is cancelled halfway and must stop with `OperationCanceledException` within `allowed` | #1098 | `GeneratedCodeTests`: a fast generator passes; a slow one that checks its token passes; a slow one that ignores it fails. The class does not run in parallel, because the check measures time |

Failures are thrown as exceptions (Microsoft's `DefaultVerifier`, `InvalidOperationException`, or `DirectoryNotFoundException` for a missing generator baseline), and the package references no test framework, so it is not tied to one. It runs in MSTest (`Tests.Roslyn`), NUnit, xUnit v3 and TUnit (section 5).

The extension classes follow the rule in `CLAUDE.md`: `Roslyn_SolutionStateExtensions` and `Roslyn_AnalyzerTestExtensions`, in `Microsoft.CodeAnalysis.Testing`, the namespace of the types they extend.

## 5. Tests

`CloudNimble.Breakdance.Tests.Roslyn`, MSTest on Microsoft.Testing.Platform, net11.0 and net10.0. The subjects are Breakdance's own analyzers, code fix and generators, and types written to pass or fail a check:
- generators: `AdditionalFileContentsGenerator`, `AdditionalFileNamesGenerator`, `BuildPropertyGenerator`, `ClassNamesGenerator`, `CompilationCarryingGenerator`, `GeneratedFileMarkingGenerator`, `SpinningGenerator`, `ThrowingGenerator`, `WorkspacesGenerator`;
- analyzers: `WorkspacesAnalyzer`, `VisualBasicOnlyAnalyzer`;
- a code fix: `MisdeclaredExtensionCodeFix`.

The generators and `WorkspacesAnalyzer` have no export attribute, which would raise RS1036, RS1038 and RS1041 in a test assembly; tests construct them directly. `VisualBasicOnlyAnalyzer` and `MisdeclaredExtensionCodeFix` carry theirs, because the export check reads them, and suppress those rules in their own file. The project also checks the package's Public API baseline.

`Tests.NUnit`, `Tests.XUnit` and `Tests.TUnit` each have a `BreakdanceRoslynTestBaseTests` for what depends on the framework, in their net10.0 and net11.0 builds (`Compile Remove` keeps the file out of net48, which Breakdance.Roslyn does not target):

| Check | Status |
|---|---|
| An analyzer test runs with the framework's cancellation token (NUnit `TestContext.CurrentContext`, xUnit `TestContext.Current`, TUnit's injected `CancellationToken`), and a missing diagnostic fails the test | Verified in all three |
| `CurrentTestContext` inside a class that derives from `BreakdanceRoslynTestBase` is the running test | Verified in all three |
| `RunGenerator` on Breakdance's test context generator, given the framework's assembly, generates that framework's accessor | Verified in all three |
| One instance runs eight generator runs at once and they all agree; NUnit keeps its default of one fixture instance for every test, under `ParallelScope.All` | Verified in all three |
| `VerifyGeneratorCaching` passes, and fails for a missing step | Verified in all three |
| A generator baseline written by `dotnet breakdance generate` through the framework's own test application, then compared (`Baselines/Generators/CurrentTestContext`, which holds each framework's accessor) | Verified in all three |

xUnit1013 and TUnit0014 reject a public method on a test class that is not a test, so the baseline methods there are `internal`; BREAK1100 allows that, because the generated call is in the same assembly.

Code-fix tests run in `Tests.Roslyn` on Roslyn 5, the host Visual Studio uses. `Tests.Analyzers` stays on Roslyn 4.8.0, the version the analyzers ship against, for generators, MSBuild evaluation, and the upgrade fixture. The Fix All matrix still in `Tests.Analyzers` is moving onto `CreateCodeFixTest`.

## 6. Proposed

| Capability | Fixes | Status |
|---|---|---|
| Generator output baselines: write each generated file under `Baselines/` with `dotnet breakdance generate` and compare on later runs, per generator | #1074, #1087 | Done: `GeneratorBaselineHelpers` (section 4) |
| An isolated load check that fails an analyzer or generator that touches `Microsoft.CodeAnalysis.Workspaces`, which the command-line compiler does not load (RS1038). Workspaces assemblies must throw in the load context, not return null, or the default context supplies them | RS1038 | Done: `VerifyAnalyzerRunsWithoutWorkspacesAsync`, `VerifyGeneratorRunsWithoutWorkspaces` (section 4). Only code paths that run are checked |
| References to a project the solution builds, with its resolved dependencies, generated at build time from an MSBuild item | #1111 | Not planned (user decision, 2026-12-05). `GetReferences()` already takes any assembly the test project references |
| Checks that each analyzer, code fix and generator carries its export attribute | #1182, #1183, #1184 | Done: `VerifyExportAttributes` (section 4) |
| Checks that generated files are marked auto-generated, and that a generator stops promptly when cancelled | #1095, #1098 | Done: `VerifyGeneratedCodeIsMarked`, `VerifyGeneratorStopsWhenCancelled` (section 4) |
| `VerifyGeneratorCaching` for generators that read additional files | | Done: the `additionalFiles` and `editedAdditionalFiles` parameters (section 4) |
| An "IDE mode" for `CreateCodeFixTest` that gives Fix All only analyzer diagnostics, as Visual Studio does. Microsoft's Fix All check includes compiler diagnostics, so it passes a Fix All for an `[Obsolete(DiagnosticId = …)]` id that does nothing in the IDE | | Built. `BreakdanceCodeFixTest.Hosts` defaults to `CodeFixHost.Compiler` and `CodeFixHost.Ide`. `CodeFixHostTests` in `Tests.Roslyn`: a `BatchFixer` on a compiler id fails the IDE pass, `BREAK7000` passes both, and a custom action that does not return its solution throws `NotSupportedException` |

## 7. Limits

| Limit | Status |
|---|---|
| C# only; Visual Basic is not supported | Accepted |
| `RuntimeReferences` is the framework the tests run on, so a test running on net11.0 compiles against net11.0. A test that must compile against another framework sets `ReferenceAssemblies` itself | Accepted |
| `VerifyGeneratorCaching` compiles one source file and replaces it with the edit | Accepted |
| `AddBuildProperty` writes the value into an analyzer config file, so the compiler's config parser reads it; `RunGenerator` and `VerifyGeneratorCaching` pass it unparsed. A value with `;` or `#`, which start comments in config files, reached the generator differently on the two paths | Fixed (2026-12-05): `BuildPropertyOptions` reads values as the compiler does, the first line up to its first `;` or `#`, trimmed (`BuildProperties_WithCommentCharacters_ReachTheGeneratorTheSameWayOnBothPaths`) |
| `VerifyAnalyzerRunsWithoutWorkspacesAsync` and `VerifyGeneratorRunsWithoutWorkspaces` check only the code paths the source reaches. They resolve the analyzer's other dependencies from the test output folder, which holds everything the test references, not only what the analyzer's package ships. The analyzer type must have a public parameterless constructor | Accepted |
| `VerifyGeneratorStopsWhenCancelled` measures time, so a busy machine can make it fail; run such tests without parallelism and give `allowed` room | Accepted |
| Generator baselines are not per target framework; put the TFM in the name when a generator's output depends on it | Accepted |
| Breakdance.Roslyn targets net10.0 and later, so the framework test projects run its tests in their net10.0 and net11.0 builds, not net48 | Accepted |

---

[Index](02-baseline-generation.md) · [Previous: CurrentTestContext](05-current-test-context.md) · [Next: Roslyn-versioned analyzers](07-roslyn-versioned-analyzers.md)

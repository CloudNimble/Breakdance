# Spec: Roslyn-versioned analyzer assemblies

Status: Proposed. Not needed yet; this records how to do it when it is.

## 1. When this is needed

Breakdance.Analyzers is one `netstandard2.0` assembly built against Roslyn 4.8.0, so it loads in every compiler Breakdance supports and can report BREAK0400 to projects whose C# version is too old. Code built against 4.8 can only use the 4.8 API.

Newer language features are still visible to it as metadata. The Public API report (spec 08) reads them that way:

| Feature | Read on 4.8 from | Verified |
|---|---|---|
| C# 14 extension blocks | The nested `<G>$` grouping type, its members' `[ExtensionMarker]` attribute, and the `<M>$` marker type's `<Extension>$` method, which holds the receiver | Prototype on a C# 15 library, 2026-12-04 |
| C# 15 unions | `[System.Runtime.CompilerServices.Union]` on the type; the case types are its public one-parameter constructors' parameters | Same prototype |
| C# 15 closed classes | `[System.Runtime.CompilerServices.IsClosedType]` on the type | Same prototype |

Do this only when a feature cannot be read from metadata on 4.8, or when reading it that way becomes fragile enough that Roslyn's own API (`ITypeSymbol.IsUnion`, `UnionCaseTypes`, `IsClosed`, `INamedTypeSymbol.IsExtension`, `IMethodSymbol.AssociatedExtensionImplementation`, all in Roslyn 5.12) is worth a second build.

## 2. How the SDK picks an analyzer

Read from dotnet/sdk (`src/Tasks/Microsoft.NET.Build.Tasks/targets/Microsoft.PackageDependencyResolution.targets`, `ResolvePackageAssets.cs`), 2026-12-04:

- `_ResolveCompilerVersion` reads the compiler's `Microsoft.CodeAnalysis` version into `CompilerApiVersion`, for example `roslyn5.12`.
- A package may ship `analyzers/dotnet/roslyn{major.minor}/{language}/`. The SDK loads only the folder with the highest version not above the compiler's, and none if every folder is newer.
- The SDK sets `SupportsRoslynComponentVersioning=true` to say it does this. Older SDKs need fallback targets in the package; Breakdance requires SDK 10, so it needs none.

## 3. How Microsoft does it

System.Text.Json's generator, in dotnet/runtime `src/libraries/System.Text.Json/gen`:

- One small project per Roslyn version: `System.Text.Json.SourceGeneration.Roslyn3.11.csproj`, `.Roslyn4.0.csproj`, `.Roslyn4.4.csproj`. Each sets `AnalyzerRoslynVersion` and `RoslynApiVersion` and imports a shared `System.Text.Json.SourceGeneration.targets`, which holds the sources and the `Microsoft.CodeAnalysis.CSharp.Workspaces` reference at `$(RoslynApiVersion)`, `PrivateAssets="all"`.
- Constants select code per version: `ROSLYN4_0_OR_GREATER;ROSLYN4_4_OR_GREATER`. Version-specific files are included only where they apply (`JsonSourceGenerator.Roslyn3.11.cs`, `JsonSourceGenerator.Roslyn4.0.cs`).
- The 4.4 project targets `$(NetCoreAppToolCurrent);netstandard2.0`, but only to get nullable checking from the modern framework at build time. The shipped analyzer is the `netstandard2.0` build: an analyzer must load in Visual Studio's .NET Framework host (RS1041).
- The package carries `analyzers/dotnet/roslyn3.11/cs`, `roslyn4.0/cs` and `roslyn4.4/cs` (seen in System.Text.Json 9.0.9).

## 4. Design for Breakdance

```
src/CloudNimble.Breakdance.Analyzers/
    Breakdance.Analyzers.targets                 shared: sources, resources, AnalyzerReleases, Polyfills
    Breakdance.Analyzers.Roslyn4.8.csproj        AnalyzerRoslynVersion=4.8,  RoslynApiVersion=4.8.0
    Breakdance.Analyzers.Roslyn5.12.csproj       AnalyzerRoslynVersion=5.12, RoslynApiVersion=5.12.0, ROSLYN5_12_OR_GREATER
```

| Step | Status |
|---|---|
| Both build `netstandard2.0` with the same assembly name, `CloudNimble.Breakdance.Analyzers`, so diagnostics, generated code and `InternalsVisibleTo` do not depend on which one loads | Proposed |
| `Breakdance.Assemblies` packs each into `analyzers/dotnet/roslyn{AnalyzerRoslynVersion}/cs`. The existing `_AddBreakdanceAnalyzersToPackage` target calls `GetTargetPath` on both projects instead of one | Proposed |
| The 5.12 build replaces a metadata reader with Roslyn's API behind `#if ROSLYN5_12_OR_GREATER`, one feature at a time. The two must produce the same report for the same assembly, so a baseline does not change when a developer moves from SDK 10 to SDK 11 | Proposed |
| `Tests.Analyzers` runs its generator tests against both builds: one test project per Roslyn version, sharing sources the way the analyzer projects do, because a test process loads one `Microsoft.CodeAnalysis` | Proposed |
| `UseBreakdanceBuildTransitive` adds a reference to the build that matches the repository's own SDK | Proposed |

None of it is needed while every feature in spec 08 can be read from metadata on Roslyn 4.8 (section 1).

## 5. Costs

- Two analyzer builds, packed together, and two test runs.
- Every feature read both ways has two code paths that must agree; a test compares their reports on the same C# 15 library.
- A compiler between the two folders (Roslyn 5.0 to 5.11) loads the 4.8 build, which is what every compiler loads today.

---

[Index](02-baseline-generation.md) · [Previous: Breakdance.Roslyn](06-roslyn-testing.md) · [Next: Public API report](08-public-api-report.md)

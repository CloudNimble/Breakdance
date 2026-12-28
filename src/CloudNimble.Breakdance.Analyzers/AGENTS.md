# CloudNimble.Breakdance.Analyzers

Breakdance's source generators, analyzers and code fixes, in one `netstandard2.0` assembly built against Roslyn 4.8.0. It ships inside the `Breakdance.Assemblies` package at `analyzers/dotnet/cs`, not as its own package.

## Code fixes and Microsoft.CodeAnalysis.Workspaces

- Code fixes live in `CodeFixes/`, namespace `CloudNimble.Breakdance.Analyzers.CodeFixes`, one provider per file.
- The project references `Microsoft.CodeAnalysis.CSharp.Workspaces` for the code fixes and suppresses `RS1038` on purpose.
- The command-line compiler (`csc`, so `dotnet build` and CI) does not load Workspaces. A command-line build still loads the generators because the compiler only loads the types it runs; this was checked with a prototype consumer.
- **Rule:** generator and analyzer code must never use a Workspaces type (`Document`, `Workspace`, `Simplifier`, `CodeAction` and the like), directly or through a shared helper. Only code under `CodeFixes/`, which only the IDE runs, may.
- Test a code fix with `CreateCodeFixTest` in `CloudNimble.Breakdance.Tests.Roslyn`, which derives from `BreakdanceRoslynTestBase`. The returned test runs on the compiler host and the IDE host. `Hosts = CodeFixHost.Compiler` runs the compiler host alone. Cover each way the code can be written (alias, qualified name, `Attribute` suffix) and the uses the fix must leave alone.
- A code fix that `dotnet breakdance upgrade` (or any command-line migration) must apply needs an analyzer diagnostic: `dotnet format analyzers` does not apply fixes for compiler-reported ids such as `[Obsolete(DiagnosticId = ...)]`.
- A code fix for a compiler-reported id must not use `WellKnownFixAllProviders.BatchFixer`: going by Roslyn's source (`DiagnosticAnalyzerService`), an IDE's Fix All only asks analyzers that declare the id, so it gets no diagnostics and changes nothing. Write a `FixAllProvider` that finds the code itself, as `BreakdanceManifestGeneratorFixAllProvider` does. `CreateCodeFixTest` runs that Fix All on both hosts, and the IDE host drops compiler ids.
- Write code fixes that work in every host: add `using` directives and remove dead ones yourself. `dotnet format` does not honor `Simplifier.AddImportsAnnotation`.

## CurrentTestContext

- `BreakdanceTestContextGenerator` emits `CurrentTestContext` (imported with `global using static`) and `LogAndReturnMessageContentAsync` for the project's single test framework: MSTest 3.10+, NUnit, xUnit v3, TUnit. It emits nothing for none, several, or xUnit v2.
- MSTest has no current-test API, so the generator also emits a `[GlobalTestInitialize]` hook. It must stay a public static method of a public static `[TestClass]` in the test assembly: MSTest ignores it in a referenced library, without `[TestClass]`, or when `internal`.
- Do not rename `CurrentTestContext` to `Context`, `TestContext`, `Test` or `TestRun`: each collides with a type a supported framework imports.
- Test framework-specific behavior in `CloudNimble.Breakdance.Tests.MSTest`, `.NUnit`, `.XUnit` and `.TUnit`, which use `UseBreakdanceBuildTransitive`. Build a temporary consumer project in `Tests.Analyzers` only for what those cannot run: VSTest, builds that must fail or warn, more than one framework, xUnit v2, and real packages. The non-MSTest projects must keep removing the `MSTest` package and `[Parallelize]` attribute that `Directory.Build.props` adds.
- The logging extension is `Assemblies_TestContextExtensions` in the framework context type's namespace, following the extension rule in the root `CLAUDE.md`. It is left out while `Breakdance.Extensions.MSTest2` is referenced, because the two would make every call ambiguous.

## Language version

- Consumers compile with at least C# `BreakdanceLanguageVersionAnalyzer.MinimumLanguageVersion` (14). Older projects get BREAK0400 and a code fix that sets `LangVersion`.
- Generated code and helpers may use any feature up to that version. Do not write fallbacks for older versions, and do not raise C# 7.3 or .NET Framework language defaults as a concern.
- To raise the minimum, change that one constant; the analyzer, code fix, message and tests follow it. Update the version named in `guides/analyzers.mdx` too.

## Public API report

- `PublicApiReportWriter` writes the report at compile time from the marked reference's metadata; spec 08 describes it. The generated tests and baseline writers read it from the generated `BreakdancePublicApiReports` class.
- C# features newer than Roslyn 4.8 are read from the attributes and types the compiler writes into metadata (`[ParamCollection]`, `<G>$` extension groupings and `[ExtensionMarker]`, `op_*Assignment` methods, `[Union]`, `[IsClosedType]`). Support a new feature the same way, and add it to the C# 15 library in `PublicApiReportWriterTests` and to `ExpectedReports/`.
- Do not raise the analyzers' Roslyn version to read a feature. If one cannot be read from metadata, follow spec 07 (a second, Roslyn-versioned analyzer build).
- The reflection writer in `Breakdance.Assemblies` (`ReadableTypeOutputFactory`) stays for code that calls `PublicApiHelpers` directly; fix its bugs there, but add new language features only here.

## Generated code

- Every type a generator emits goes in `CloudNimble.Breakdance.Assemblies` (`BreakdanceNames.AssembliesNamespace`), so anything that imports that namespace sees it alongside the package's own types. Public API verification tests and the Public API baseline writer are the exception: `BreakdanceBaselines_PublicApi` in the project's `RootNamespace` (global when that property is empty). The verification method is `PublicApi_Current_MatchesBaseline`; the writer is `Baselines_PublicApi`, wrapped as `__BreakdanceGenerate_Baselines_PublicApi`. TUnit's `[Test]` is post-initialization output, which cannot read `RootNamespace`, so that class is in the global namespace. The test file hint name is `BreakdancePublicApi.{framework}.g.cs` (`MSTest`, `NUnit`, `XUnit`, `TUnit`); the writer is `BreakdancePublicApi.Generate.g.cs`.
- A generated extension class is the exception: it goes in the namespace of the type it extends, named by the extension rule in the root `CLAUDE.md` (`Assemblies_[ClassExtending]Extensions`).
- `Breakdance.Assemblies.targets` names two generated types, `BreakdanceEntryPoint` (as `StartupObject`) and `BreakdanceForMtp` (as a `TestingPlatformBuilderHook`); keep them in step with the generators. `BreakdanceForMtp.AddExtensions` is public API too: a hand-written MTP `Main` calls it (BREAK2100). Its name is fixed by Microsoft.Testing.Platform, which calls every hook's `AddExtensions`.
- When a project references exactly one test framework, `BreakdanceBaselineGenerator` also emits `__BreakdanceGenerate_*` wrapper tests (skip/condition + category `Breakdance.Generate`) so `[BreakdanceBaseline]` methods run as tests and initialize hooks fire. Place them on the same type when it is `partial` and not static; otherwise a peer type. Never a subclass: inherited tests would be discovered twice. BREAK1102 (Info) suggests adding `partial`. The `.targets` exclude those methods from ordinary runs and select them (plus `BREAKDANCE_GENERATE` / `--breakdance-generate`) on generate. Do not bake `MSBuildProjectDirectory` into generated source; wrappers and the registry pass `BreakdanceGenerate.ProjectPath`.
- The same generator emits `[BreakdanceBaselineTest]`, a generated attribute that marks a matching test and injects the compilation TFM into a `string tfm` parameter. It reads `BreakdanceBaselines.TargetFramework`, not `BreakdanceGenerate.TargetFramework`. MSTest inherits `TestMethodAttribute` plus `ITestDataSource` and sets `UnfoldingStrategy.Fold` so Test Explorer shows the bare method name instead of a sibling `(tfm)` row; xUnit v3 inherits `TheoryAttribute` plus `IDataAttribute`; NUnit inherits `NUnitAttribute` plus `ITestBuilder` (`TestAttribute.BuildFrom` is sealed). TUnit's `[Test]` is sealed and its generator only discovers that exact type, so the TUnit copy is `Attribute` plus `IDataSourceAttribute` (post-initialization, `BREAKDANCE_TUNIT`) and still needs `[Test]` on the method.
- A generator must leave out every method an analyzer reports as uncallable (`BaselineMethodParameters`, `BaselineMethodTarget`), or the user gets the diagnostic and a compile error in generated code.
- An analyzer that has to see entry points written by MSBuild tasks or other packages (`BreakdanceTestingPlatformEntryPointAnalyzer`) uses `GeneratedCodeAnalysisFlags.Analyze`; those files are marked auto-generated.

## Names

- No magic strings for names. A name that is matched on (a type, member, MSBuild property, analyzer config key, assembly or TFM prefix) or used more than once is a `const`.
- Names used by more than one class go in `BreakdanceNames`; the rest are private constants of the one class that uses them.
- Compose related names from each other (`BaselineAttributeName` from `BreakdanceNames.AssembliesNamespace`) so the same string is never written twice.
- MSBuild properties are read only through `BuildProperties`, which owns their `build_property.*` keys. To read a new one, add a key constant and a named accessor there, and a `CompilerVisibleProperty` item in `Breakdance.Assemblies/buildTransitive/Breakdance.Assemblies.props`.
- The analyzer assembly cannot reference `Breakdance.Assemblies`, so names of its types are written out; `nameof` cannot be used.
- Leave one-off lines of generated code and diagnostic message fragments as literals.
- Generated code must not change by accident. Before and after a refactor, dump the generators' output and compare the two.

## Diagnostic ids

- The id bands and their categories are in `specs/03-diagnostic-ids.md`. Every id is `BREAK` plus four digits, in the band that matches its category.
- Descriptors go in `BreakdanceDiagnostics`, in alphabetical order; the DotHttp generator's are in `DotHttpFileParser`.
- Every new id needs an entry in `AnalyzerReleases.Unshipped.md` (without it, `RS2008` fails the build) and a section in `src/CloudNimble.Breakdance.Docs/guides/analyzers.mdx`.
- A deprecated public member is reported through `[Obsolete(DiagnosticId = "BREAK7xxx")]` on the member, with no descriptor and no release entry. A code fix can target that id.
- Exception: when the compiler reports the use in a file the developer cannot edit (an `<AssemblyAttribute>` item lands in MSBuild's generated assembly info), an analyzer also reports the same id on `GeneratedCode.FindAnchor`'s file, with a descriptor and a release entry (BREAK7002). That copy shows only in the IDE: the command-line compiler runs no analyzers on a compilation that has errors.

## Diagnostic messages

`BreakdanceDiagnosticsTests` enforces these rules, so a descriptor that breaks one fails the tests:

- Two sentences: the problem, then one fix.
- End with a period.
- No " or " and no "consider": give one fix, not a list of choices.
- Longer than the title.

Example (BREAK2001): "The project's StartupObject '{0}' {1}. Set StartupObject to a type with a static Main."

## Generators

- Pipeline outputs must be equatable values: `readonly record struct` models (the `Polyfills/IsExternalInit.cs` polyfill makes them compile) and strings. Never pass a `Compilation`, `ISymbol` or syntax node past a transform, or the pipeline stops caching.
- Read anything that depends only on references from `MetadataReferencesProvider`, not from the compilation, so it doesn't rerun on every keystroke.
- Measure a generator change in `CloudNimble.Breakdance.Benchmarks` and record it in `specs/04-benchmarks.md`.

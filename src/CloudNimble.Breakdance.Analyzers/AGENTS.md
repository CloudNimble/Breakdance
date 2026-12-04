# CloudNimble.Breakdance.Analyzers

Breakdance's source generators, analyzers and code fixes, in one `netstandard2.0` assembly built against Roslyn 4.8.0. It ships inside the `Breakdance.Assemblies` package at `analyzers/dotnet/cs`, not as its own package.

## Code fixes and Microsoft.CodeAnalysis.Workspaces

- Code fixes live in `CodeFixes/`, namespace `CloudNimble.Breakdance.Analyzers.CodeFixes`, one provider per file.
- The project references `Microsoft.CodeAnalysis.CSharp.Workspaces` for the code fixes and suppresses `RS1038` on purpose.
- The command-line compiler (`csc`, so `dotnet build` and CI) does not load Workspaces. A command-line build still loads the generators because the compiler only loads the types it runs; this was checked with a prototype consumer.
- **Rule:** generator and analyzer code must never use a Workspaces type (`Document`, `Workspace`, `Simplifier`, `CodeAction` and the like), directly or through a shared helper. Only code under `CodeFixes/`, which only the IDE runs, may.
- Test a code fix in `CloudNimble.Breakdance.Tests.Analyzers` with an `AdhocWorkspace`, as `BreakdanceManifestGeneratorCodeFixProviderTests` does. Cover each way the code can be written (alias, qualified name, `Attribute` suffix) and the uses the fix must leave alone.

## Language version

- Consumers compile with at least C# `BreakdanceLanguageVersionAnalyzer.MinimumLanguageVersion` (14). Older projects get BREAK0400 and a code fix that sets `LangVersion`.
- Generated code and helpers may use any feature up to that version. Do not write fallbacks for older versions, and do not raise C# 7.3 or .NET Framework language defaults as a concern.
- To raise the minimum, change that one constant; the analyzer, code fix, message and tests follow it. Update the version named in `breakdance-diagnostics.mdx` too.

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
- Every new id needs an entry in `AnalyzerReleases.Unshipped.md` (without it, `RS2008` fails the build) and a section in `src/CloudNimble.Breakdance.Docs/breakdance-diagnostics.mdx`.
- A deprecated public member is reported through `[Obsolete(DiagnosticId = "BREAK7xxx")]` on the member, with no descriptor and no release entry. A code fix can target that id.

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

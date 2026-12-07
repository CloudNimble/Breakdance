# Benchmarks

Project: `CloudNimble.Breakdance.Benchmarks`. It uses BenchmarkDotNet with `net10.0` and `net11.0` builds, an in-process `ShortRun` job, and `MemoryDiagnoser`, the same setup as XmlEssentials. `Directory.Build.props` treats any project whose name ends in `.Benchmarks` as a benchmark project, so it is neither packed nor documented.

```bash
dotnet run -c Release -f net11.0 --project src/CloudNimble.Breakdance.Benchmarks -- --filter "*"
dotnet run -c Release -f net11.0 --project src/CloudNimble.Breakdance.Benchmarks -- --filter "*DotHttp*"
```

## What is measured, and why

Breakdance's code runs in three places, and each benchmark matches one of them.

| Where it runs | How often | Benchmark |
|---|---|---|
| The compiler and the IDE: the source generators | Every build, and every keystroke in the IDE | `BaselineGeneratorBenchmarks`, `PublicApiGeneratorBenchmarks`, `DotHttpGeneratorBenchmarks` |
| The compiler and the IDE: the analyzers | Every build, and full-solution analysis | `AnalyzerBenchmarks` |
| The generators' inputs | Every `.http` file on every build | `DotHttpParserBenchmarks` |
| Test runs | Every call to the reflection report (`PublicApiHelpers`, `PublicApiBaselineHelpers.GetReport`). The generated tests and writers no longer use it: their report is written by the Public API generator, measured in `BaselineGeneratorBenchmarks` | `PublicApiReportBenchmarks` |

The CLI tool runs once per `dotnet breakdance generate`, and its time is the `dotnet test` it starts. It is not benchmarked.

## Fairness rules

- **A keystroke is a new compilation.** The edit benchmarks replace one syntax tree and run a warm driver on the result, as the IDE does. `Build` runs a new driver on a new compilation, so the two are comparable.
- **The edited code changes nothing Breakdance generates.** `Edit` changes a method body in `Class0`, which never has a generator. `EditGenerator` changes `Class1`, which always has one. An earlier version edited a class that lost its generator, which made every edit look like a real change.
- **Show the floor.** `EditWithoutGenerators` is the edit plus the first type lookup on the new compilation, a cost the compiler pays once no matter who asks first. `AnalyzerBenchmarks.Empty` is an analyzer with the same callbacks that does nothing. Running analyzers binds the compilation again, so Roslyn's cost is most of every analyzer number. Breakdance's own cost is the difference from the floor.
- **Inputs must not grow between iterations.** `DotHttpGeneratorBenchmarks.Edit` alternates between two fixed versions of one file. An earlier version appended to the file on every iteration and measured a file that kept growing.
- **Use real inputs where they exist.** The `.http` files are the DotHttp test suite's. The Public API report reads `CloudNimble.Breakdance.Assemblies.dll`.

## Results

net11.0, ShortRun, recorded 2026-12-04. Intel Core Ultra 9 285K, Windows 11, .NET SDK 11.0.100.

### Source generators (`BaselineGeneratorBenchmarks`)

The compilation has 200 classes, 20 baseline generators, and one `[BreakdancePublicApi<T>]` opt-in. The table shows MTP; VSTest is within noise of it. Times include the floor.

| Generators | Build | Edit | EditGenerator | Floor | Edit allocated |
|---|---|---|---|---|---|
| Baseline | 1,434 μs | 727 μs | 779 μs | 101 μs | 479 KB |
| Public API | 1,024 μs | 324 μs | 383 μs | 100 μs | 214 KB |
| Both (a real build) | 1,630 μs | 747 μs | 885 μs | 99 μs | 513 KB |

Recorded again on 2026-12-04 after the compile-time Public API report (spec 08) and the optimization pass below; the Public API and Both `Build` and `Edit` figures are from the pass's "after" run, the others from the run before it. The opt-in marks `BreakdanceTestBase`, so the report is of `CloudNimble.Breakdance.Assemblies`. Before the test-framework change below, Public API `Edit` was 464 μs and 279 KB, and Both `Edit` was 894 μs and 572 KB.

Most of a Baseline edit is the `ForAttributeWithMetadataName` result step (step tracking, 300 edits). Roslyn re-binds the attribute of every attributed method whenever the compilation changes, then compares the transform's output. Downstream stages are cached, but this step's cost grows with the number of `[BreakdanceBaseline]` methods and `BreakdancePublicApi` attributes. Both generators also build the Public API references provider, so its two attribute pipelines run twice.

### Analyzers (`AnalyzerBenchmarks`)

| Classes | Empty (floor) | BaselineAnalyzer | PublicApiAttributeAnalyzer | Allocated (each) |
|---|---|---|---|---|
| 200 | 13.9 ms | 9.2 ms | 8.8 ms | 10.2–10.5 MB |
| 2,000 | 173.9 ms | 178.0 ms | 166.6 ms | 106 MB |

Both analyzers are within the floor's noise: their own work does not show up beside the analyzer driver's.

### DotHttp (`DotHttpParserBenchmarks`, `DotHttpGeneratorBenchmarks`)

| Benchmark | Mean | Allocated |
|---|---|---|
| Parse `simple-requests.http` | 3.7 μs | 13.6 KB |
| Parse `chained-requests.http` | 6.0 μs | 25.1 KB |
| Parse `edge-cases.http` | 7.5 μs | 28.1 KB |
| Parse `RealWorld/keycloak-oauth-flow.http` | 6.7 μs | 22.7 KB |
| Generator, build (all 8 files) | 218 μs | 885 KB |
| Generator, one file edited | 151 μs | 695 KB |

### Public API opt-in (`PublicApiGeneratorBenchmarks`)

The Public API generator alone, building the same 200-class compilation. Recorded 2026-12-05, net11.0, ShortRun.

| Opt-in | Build | Allocated |
|---|---|---|
| None: no assembly marked | 110 μs | 124 KB |
| NoTypes: `CloudNimble.Breakdance.Assemblies` marked, with a filter that selects no type | 989 μs | 587 KB |
| Assembly: the same assembly, every public type | 1,262 μs | 587 KB |

Marking an assembly costs about 0.9 ms per build: the compilation of the references, the framework lookups, and walking the marked assembly's types. Writing the report itself adds about 0.27 ms. The benchmark shows the same allocation with and without the report, which a direct measurement contradicts: with warm symbols, `PublicApiReportWriter.Write` allocates 29 KB for a filter that selects nothing and 567 KB for every type (20,913 characters), so formatting costs about 540 KB. Why the benchmark does not show that difference is not yet understood.

### Public API report (`PublicApiReportBenchmarks`)

| Benchmark | Mean | Allocated |
|---|---|---|
| Every public type of `CloudNimble.Breakdance.Assemblies` | 216 μs | 430 KB |
| Two wildcard patterns | 37 μs | 55 KB |

## Changes these measurements drove

| Status | Change | Measured effect |
|---|---|---|
| Done | `BreakdancePublicApiGenerator` finds the test frameworks and FluentAssertions from `MetadataReferencesProvider`, using a compilation of the references alone, instead of from the compilation | The per-keystroke cost of the five type lookups goes away; they rerun only when a reference changes. Public API `Edit` 464 → 300 μs (−35%), Both 894 → 733 μs (−18%). A full build costs about 0.4 ms more per project for binding the references-only compilation once |
| Done | `DotHttpFileParser` scans for `{{` before copying text and running the response-reference regex, copies a line to a string only on the paths that use it, and checks for `@name` before running the request-name regex on comments | 237,536 → 217,240 bytes (−8.5%) per pass over the 8 test files; time within noise (98 → 96 μs). Measured with a file-based app against the netstandard2.0 build, which is the one the compiler loads |
| Done | `BreakdancePublicApiGenerator` writes each marked assembly's report at compile time (spec 08), from `MetadataReferencesProvider` and the marked references, instead of the test building it with reflection at run time | `Edit` 300 → 335 μs and 213 → 222 KB: the report is not rewritten on an edit, which would allocate hundreds of KB; the rest is the extra pipeline node and machine drift (the untouched Baseline `Edit` moved 696 → 727 μs between the recordings). Public API `Build` rose 974 → 1,396 μs and allocates 823 KB, but the untouched Baseline `Build` also rose 1,120 → 1,434 μs with a ShortRun error of ±2.5 ms, so these runs cannot say what writing the report costs per build |
| Done | `BreakdancePublicApiGenerator` uses one compilation of the references for the test framework lookups and the reports, built only when an assembly is marked; `PublicApiReportWriter` formats each member once and re-renders only parameters it rewrites | Measured before and after in one session: Public API `Build` 1,348 → 1,024 μs (−24%) and 824 → 584 KB (−29%); Both `Build` 1,957 → 1,630 μs (−17%) and 1,285 → 1,055 KB (−18%); Public API `Edit` 337 → 324 μs (within noise) and 222 → 214 KB. A project that marks no assembly no longer builds the references-only compilation or runs the five type lookups at all; the benchmark always marks one, so that case is not measured. Every report and baseline is unchanged |
| Done | `BreakdanceBaselineGenerator` checks every baseline method with `BaselineMethodTarget.CanCall` (BREAK1100, BREAK1101) before generating its call, on every edit | Measured against the previous commit in one session (2026-12-05): every time within noise (Baseline `Edit` MTP 715 → 709 μs). The first version walked the containing types through an iterator and a list, and Baseline `Edit` allocated 472.9 → 482.8 KB; walking them in a loop without collections brought it to 478.6 KB (MTP) and 481.5 KB (VSTest, from 478.9) |
| Rejected | Considered and rejected: dropping `RegexOptions.Compiled` from the netstandard2.0 regexes | The first parse got slower (8.7 → 9.4 ms cold) instead of faster, so the option stays |

## Open

| Item | Detail | Status |
|---|---|---|
| One references pipeline instead of two | The Baseline generator emits the Public API baseline writers, so it builds the same references provider as the Public API generator. Moving the writers into the Public API generator, with the Baseline generator calling them through a generated `partial` method, would run the two attribute pipelines once. This changes the generated code | Open: needs a user decision |
| Fewer attribute-pipeline steps per method | The `ForAttributeWithMetadataName` result step re-runs for every attributed method on every edit. That is Roslyn's design, so only the transform's own cost (`DescribeGenerator`, now including `BaselineMethodTarget.CanCall`) is Breakdance's to reduce | Open |
| The cost of writing the Public API report on a full build | `PublicApiGeneratorBenchmarks`: about 0.27 ms per build, and about 540 KB measured directly | Done for time; the benchmark's allocation figure is unexplained (see Public API opt-in) |
| A project that marks no assembly | `PublicApiGeneratorBenchmarks` `None`: 110 μs and 124 KB, against 989 μs and 587 KB once an assembly is marked | Done |

---

[Index](02-baseline-generation.md) · [Previous: Diagnostic IDs](03-diagnostic-ids.md) · [Next: CurrentTestContext](05-current-test-context.md)

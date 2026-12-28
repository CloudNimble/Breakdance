# Spec: Code fixes, Fix All, and the upgrade path

Status: Proposed, for review. Nothing here is built except where a row says so.

Every capability is marked **Verified** (prototyped and run, or covered by an automated test that is named) or **Proposed**.

## 1. Problem

Breakdance 10.0 shipped with code fixes that were never tested the way a developer uses them, and an upgrade command that leaves a real project broken. Each item below was found or reproduced on 2026-12-15.

### 1.1 Fix All

| # | Problem | Evidence |
|---|---|---|
| 1 | Fix All in Document, Project or Solution does nothing for `BREAK7000` (`[BreakdanceManifestGenerator]`) | Reported by the user in Visual Studio. The cause, read from Roslyn's source: the IDE's Fix All asks only the analyzers whose `SupportedDiagnostics` contain the id (`DiagnosticAnalyzerService.GetDiagnosticAnalyzersInProcess`). `BREAK7000` comes from the compiler, through `[Obsolete(DiagnosticId = "BREAK7000")]`, and the compiler's own analyzer declares only `CS` ids (`CompilerDiagnosticAnalyzer.SupportedDiagnostics`). The host returns no diagnostics, and `WellKnownFixAllProviders.BatchFixer` changes nothing |
| 2 | `BREAK0400` (language version) and `BREAK7002` (`[BreakdanceTestAssembly]`) have no Fix All: `GetFixAllProvider()` returns `null` | Read from source. Their comments say the diagnostic is reported once per project, which ignores Solution scope. DotNetDocs has three projects with the `BREAK7002` item |
| 3 | `BREAK7001` and `BREAK5100`, `5101`, `5102`, `5105` use `BatchFixer` with more than one diagnostic and have never been run that way | `BreakdanceBlazorUsageAnalyzerTests.CodeFixes_ExposeFixAllProviders` only asserts that the provider is not `null`. `CreateCodeFixTest_MovesClassesOffBreakdanceMSTestBase_AcrossFiles` runs Microsoft's Fix All check, but on one diagnostic, where Fix All and a single fix are the same edit. These fixes are where a batch merge can drop edits: each `BREAK5100` fix adds the same `using`, and each `BREAK7001` fix rewrites reads across the whole project |
| 4 | Two test helpers named `FixAllAsync` never call Fix All | `BreakdanceManifestGeneratorCodeFixProviderTests.FixAllAsync` and `BreakdanceMSTestBaseCodeFixProviderTests.FixAllAsync` apply one fix at a time in a loop, so the name says Fix All is tested when it is not |
| 5 | Microsoft's own Fix All check would not have caught #1 | `CodeFixTest<TVerifier>` runs Fix All at every scope unless `CodeFixTestBehaviors` skips it, but its `TestDiagnosticProvider` is built from `GetSortedDiagnosticsAsync`, which includes compiler diagnostics. Visual Studio does not include them (read from `src/RoslynSdk/.../CodeFixTest``1.cs` and `TestDiagnosticProvider.cs`) |

### 1.2 `dotnet breakdance upgrade`

Upgrading DotNetDocs (from commit `581a805`, Breakdance 9 to 10) left 103 build errors and 6 type conflicts.

| # | Problem | Evidence |
|---|---|---|
| 6 | `BREAK7001` is reported only on a class that derives **directly** from `BreakdanceMSTestBase`, and its fix rewrites `TestContext` reads only in the project it runs in | `DotNetDocsTestBase` (in `Tests.Shared`) derives from `BreakdanceMSTestBase`; the test classes in `Tests.Core` and `Tests.Mintlify` derive from `DotNetDocsTestBase` and read `TestContext.CancellationToken` 101 times and `TestContext.WriteLine` twice. After the upgrade a bare `TestContext` binds to MSTest's type: 103 × CS0120 |
| 7 | The fix does not handle a derived class that redeclares the property | `DotNetDocsTestBase` declares `public new required TestContext TestContext`, and the reads above bind to that property, not the inherited one |
| 8 | The upgrade applies one code fix | `PackageUpgrader` runs `dotnet format analyzers --diagnostics BREAK7001` only. `BREAK7000` cannot be applied by `dotnet format` at all, because it ignores fixes for compiler-reported ids (spec 03); `BREAK0400` changes a project, not a document |
| 9 | Obsolete APIs with no id and no code fix | `TestCacheDelegatingHandlerBase`, `TestCacheReadDelegatingHandler`, `TestCacheWriteDelegatingHandler`, `TestCacheDelegatingHandlerBase.ResponseFilesPath` (`Breakdance.Assemblies`); the four `AspNetCoreTestHelpers.GetTestableHttpServer` overloads (`Breakdance.AspNetCore`); `TestContextExtensions` (`Breakdance.Extensions.MSTest2`). Each reports only `CS0618` |
| 10 | Generated types are `public`, so two test projects that reference each other both declare them | `BreakdanceForMtp` was generated in DotNetDocs' `Tests.Shared` (a test project by its name) and again in each test project that references it: 6 × CS0436 in MTP's generated `SelfRegisteredExtensions`. DotNetDocs no longer hits it, because its `Directory.Build.props` now treats `*.Tests.Shared` as a test asset project, but any consumer that references one test project from another will |

### 1.3 Why it shipped

- No test ran Fix All with more than one diagnostic, or with the diagnostics Visual Studio actually supplies.
- No code fix was tried in Visual Studio before release.
- The upgrade was tested on `Tests.Analyzers`' own fixtures (`PackageUpgraderTests`), not on a real repository that used Breakdance 9.

## 2. Rules

These go into `src/CloudNimble.Breakdance.Analyzers/AGENTS.md` and hold for every code fix, existing and new:

1. Every code fix supports Fix All at Document, Project and Solution scope. `GetFixAllProvider()` never returns `null`.
2. A code fix for a compiler-reported id (`[Obsolete(DiagnosticId = …)]`) does not use `BatchFixer`. Its Fix All provider finds the code itself, as `BreakdanceManifestGeneratorFixAllProvider` does.
3. Every code fix has a Fix All test in the harness of §3.1, at all three scopes, with at least two diagnostics in one document, one in a second document, and one in a second project.
4. A helper is named for what it does. A loop that applies one fix at a time is `ApplyFixesOneAtATime`, never `FixAllAsync`.
5. Every obsolete public API carries `[Obsolete(DiagnosticId = "BREAK7xxx")]` and has a code fix, unless the replacement cannot be written mechanically; then its message names the replacement and the docs page says why there is no fix.
6. Every code fix that a migration needs is applied by `dotnet breakdance upgrade` (§3.5).
7. Before a release, each code fix is tried once in Visual Studio, at all three Fix All scopes, on the test fixture in §3.6.

## 3. Design

### 3.1 A Fix All harness that behaves like Visual Studio

In `Tests.Analyzers`, which compiles against Roslyn 4.8, the version the analyzers ship against.

| Type | Does | Status |
|---|---|---|
| `IdeFixAllDiagnosticProvider` | A `FixAllContext.DiagnosticProvider` that runs the given analyzers and returns their diagnostics, and never the compiler's for a non-`CS` id: the rule Visual Studio applies (§1.1 #1) | Built |
| `FixAllTestHarness.FixAll(trigger, provider, scope, analyzers)` | Finds the first fixable diagnostic in `trigger` as the lightbulb does (compiler and analyzer diagnostics), takes its code action's equivalence key, builds a real `FixAllContext` with `IdeFixAllDiagnosticProvider`, calls `GetFixAsync`, and applies the action. Fails when no action comes back | Built |
| `FixAllTestHarness.ApplyFixesOneAtATime(trigger, provider, scope, analyzers)` | Applies the same fix to each diagnostic in the scope, one at a time, with fresh diagnostics after each. Replaces both misnamed `FixAllAsync` helpers (§1.1 #4) | Built |
| `CodeFixFixAllTests` | One data row per code fix. Builds a solution of two projects: three documents in the first, with two diagnostics in one of them, and one document in the second. For each scope, checks that:<br>- Fix All returns an action;<br>- every document in scope matches the one-at-a-time result exactly;<br>- every document outside the scope is unchanged;<br>- no diagnostic of the id remains in scope;<br>- the result compiles | Built |
| `CodeFixFixAllTests.EveryExportedCodeFix_HasAFixAllRow` | Reflects over `Breakdance.Analyzers` for every `[ExportCodeFixProvider]` type and fails for one with no row, so rule 3 cannot be skipped | Built |
| A linked-file row for `BREAK7000` | The same file in two projects with one `FilePath`, as Visual Studio loads a multi-targeted project (DotNetDocs targets net10.0 and net11.0). Project and Solution scope must edit the file once, not twice | Built |

Comparing with the one-at-a-time result checks the merge without restating each fix's output; each fix's exact output stays covered by its existing tests.

The Fix All matrix now runs in `Tests.Roslyn` through `CreateCodeFixTest`, which applies each fix on the compiler host and the IDE host. The earlier harness in `Tests.Analyzers` (`IdeFixAllDiagnosticProvider`, `FixAllTestHarness`, `CodeFixFixAllTests`) is still there for the linked-file case and for the per-fix tests that have not moved. The one-at-a-time helper is `ApplyFixesOneAtATime`. Every exported code fix has a row, and each row passes at Document, Project, and Solution scope: `BREAK1102`, `BREAK7000` (including the linked file), `BREAK7001`, `BREAK5100`, `BREAK5101`, `BREAK5102`, `BREAK5105`, `BREAK0400`, `BREAK7002`, `BREAK5400`, and `BREAK5401`. The compile check ignores CS8192, because the harness runs Roslyn 4.8, which cannot compile language version 1400.

The harness runs Roslyn 4.8's `BatchFixer`. Visual Studio runs its own, newer one, so a passing harness is evidence, not confirmation; rule 7 covers the gap. `FixAll` applies only `ApplyChangesOperation`, so the harness does not run `BREAK7002`'s project-file operation. Visual Studio does run it (decision 1, confirmed 2026-12-17).

### 3.2 Fix All per code fix

| Id | Fix | Fix All today | Proposed | Status |
|---|---|---|---|---|
| `BREAK7000` | `BreakdanceManifestGeneratorCodeFixProvider` | `BreakdanceManifestGeneratorFixAllProvider` finds every `[BreakdanceManifestGenerator]` by symbol in the scope's documents (built 2026-12-15, uncommitted; 249/249 analyzer tests pass in Debug net10.0 and Release net11.0) | Keep. Add the linked-file case, which may edit a shared file twice today | Built, not confirmed in Visual Studio |
| `BREAK7001` | `BreakdanceMSTestBaseCodeFixProvider` | `BreakdanceMSTestBaseFixAllProvider` rewrites each project in scope once: every direct subclass's base, then every rewritable read. A file that loses its only using gets the Assemblies using on that file's line ending | A custom provider that rewrites each project once | Built, not confirmed in Visual Studio |
| `BREAK5100` | `HeadlessDoNotParallelizeCodeFixProvider` | `BatchFixer`. The harness row passes | Keep `BatchFixer` | Built, not confirmed in Visual Studio |
| `BREAK5101`, `BREAK5102` | `HeadlessReplaceSyncSetupCodeFixProvider`, `HeadlessAddAsyncSetupCodeFixProvider` | `BatchFixer`. The emitted return type is `global::System.Threading.Tasks.Task`, so the file needs no using | Keep `BatchFixer` | Built, not confirmed in Visual Studio |
| `BREAK5105` | `HeadlessRemoveCircuitAssertionsCodeFixProvider` | `HeadlessRemoveCircuitAssertionsFixAllProvider` removes every `CircuitAssertions` invocation in the document in one edit | A custom provider, because `BatchFixer` kept one of two removals in the same method | Built, not confirmed in Visual Studio |
| `BREAK0400` | `BreakdanceLanguageVersionCodeFixProvider` | `BreakdanceLanguageVersionFixAllProvider` sets `LangVersion` to the minimum once on each project in scope that is below it | A Fix All provider that sets `LangVersion` once per project | Built, not confirmed in Visual Studio |
| `BREAK7002` | `BreakdanceTestAssemblyCodeFixProvider` | `BreakdanceTestAssemblyFixAllProvider` removes every attribute of that type by symbol, returns that solution from `GetChangedSolutionAsync`, and returns one `RemoveTestAssemblyItemsOperation` per project file that contains an item. The harness applies the source edit only | As proposed | Built. Fix All confirmed in Visual Studio 2026-12-17 (decision 1) |

### 3.3 `TestContext` after the move to `BreakdanceTestBase`

`BREAK7001` stays as it is: it moves a class off `BreakdanceMSTestBase`. Two new rules, each with an analyzer, a code fix and a Fix All provider, clean up what that move leaves behind (§1.2 #6, #7). Neither depends on `BREAK7001` having run, so they also catch code moved by hand, as DotNetDocs was, and code in other projects than the base.

| Rule | Reports | Code fix | Fix All | Status |
|---|---|---|---|---|
| `BREAK5400`, `TestContext` property on a Breakdance test class | In a project that references MSTest, a class that derives from `BreakdanceTestBase` at any depth and declares a property of MSTest's `TestContext` type, such as DotNetDocs' `public new required TestContext TestContext`. The generated `CurrentTestContext` replaces it | `BreakdanceTestContextPropertyCodeFixProvider` removes the property and rewrites every read of it (bare, `this.`, `base.`, in any project) to `CurrentTestContext` | `BreakdanceTestContextPropertyFixAllProvider` annotates every such property in the scope before rewriting its reads, so later spans stay valid | Built, not confirmed in Visual Studio |
| `BREAK5401`, `TestContext` used as an instance | A member access `TestContext.X` where `TestContext` binds to MSTest's type and `X` is an instance member (the symbol, or the first candidate when the compiler reports CS0120). Reported under its own id, because CS0120 is a compiler id (rule 2) | `BreakdanceTestContextInstanceCodeFixProvider` rewrites the receiver to `CurrentTestContext` | `BreakdanceTestContextInstanceFixAllProvider` rewrites every such access in the scope | Built, not confirmed in Visual Studio |

| Notes | Status |
|---|---|
| Ids: Usage sub-band Test bases, `BREAK5400` and `BREAK5401`. Next id `BREAK5402` (spec 03). Both are in `AnalyzerReleases.Unshipped.md` and `guides/analyzers.mdx` | Built |
| The second rule fires only where a CS0120 already exists, and the command-line compiler runs no analyzers on a compilation with errors (spec 03, `BREAK7002`). It therefore shows in the IDE and in the upgrade of §3.5, which runs analyzers itself, but never in `dotnet build` output. The first rule fires on code that compiles, so it shows everywhere | Built |
| Test: `BreakdanceTestContextCodeFixTests.FixAll_Solution_RewritesTheIntermediateBaseAndTheReaders` is the DotNetDocs shape (an intermediate base in one project redeclaring the property, readers in two other projects) after Fix All in Solution. The `dotnet breakdance upgrade` half belongs to §3.5 | Built for Fix All; the upgrade is still §3.5 |

### 3.4 Obsolete APIs without an id

| API | Replacement | Proposed id | Status |
|---|---|---|---|
| `TestCacheDelegatingHandlerBase`, `TestCacheReadDelegatingHandler`, `TestCacheWriteDelegatingHandler`, `TestCacheDelegatingHandlerBase.ResponseFilesPath` | `ResponseSnapshotHandlerBase`, `ResponseSnapshotReplayHandler`, `ResponseSnapshotCaptureHandler`, `ResponseSnapshotsPath` | `BREAK7003` | Built. The old types subclass the new ones and forward the same string constructor. `ResponseFilesPath` returns `ResponseSnapshotsPath`. `BreakdanceResponseSnapshotCodeFixProvider` renames both |
| The four `AspNetCoreTestHelpers.GetTestableHttpServer` overloads, called from a method that is already `async` | `await GetTestableHttpServerAsync` with the same arguments | `BREAK7004` | Built. `[Obsolete(DiagnosticId = "BREAK7004")]` reports it. `BreakdanceTestableHttpServerAsyncCodeFixProvider` awaits the async overload. Not confirmed in Visual Studio |
| The same four overloads, called from a synchronous method | Make that method `async` and await `GetTestableHttpServerAsync` | `BREAK7005` | Built. `BreakdanceTestableHttpServerAnalyzer` reports it, and a suppressor hides the compiler's BREAK7004 on that caller. The code fix makes a method, local function, or lambda `async`. A constructor, accessor, or field is reported and has no fix. Not confirmed in Visual Studio |
| `Breakdance.Extensions.MSTest2` `TestContextExtensions` | The generated `Assemblies_TestContextExtensions` | None: the package is removed by the upgrade | No change |

### 3.5 `dotnet breakdance upgrade` applies every fix

Today the upgrade shells out to `dotnet format analyzers`, which cannot apply compiler-reported ids (`BREAK7000`, the source form of `BREAK7002`) or project-level changes (`BREAK0400`).

The upgrade restores the solution, loads it with `MSBuildWorkspace`, collects every Breakdance diagnostic (compiler and analyzer), runs each code fix's own Fix All provider at Solution scope, and writes the result. One code path then serves the IDE and the command line, and `[Obsolete]` keeps its `BREAK7xxx` ids. The MSBuild text edits the upgrade already did (package swap, `<AssemblyAttribute>` items) stay. The package swap is still last.

| Question settled by the prototype | Status |
|---|---|
| `MSBuildWorkspace` in the `Breakdance.Tools` global tool on .NET 10 and .NET 11. `MSBuildLocator` loads the SDK's MSBuild. A solution that has not been restored is restored first. `Breakdance10UpgradeTests` | Built |
| Order: every code fix runs before `Breakdance.Extensions.MSTest2` is replaced. The assembly-attribute items are removed first, because they fail the build and stop analyzers from running | Built |
| Each fix is written once per file. Two target frameworks that disagree about one file fail the upgrade. `Breakdance10UpgradeTests` counts the shared class once | Built |

### 3.6 A real upgrade fixture

| Change | Status |
|---|---|
| `Breakdance10UpgradeTests`: a Breakdance 10 solution (Breakdance.Assemblies, not the Breakdance 9 package) that has not been restored. An intermediate test base in a shared project redeclares `TestContext`, two projects read it, one method has `[BreakdanceManifestGenerator]`, and all three projects carry the `BreakdanceTestAssembly` item and target net10.0 and net11.0. The test runs `dotnet breakdance upgrade`, then requires a clean build and passing tests | Built |
| The same fixture is what rule 7's Visual Studio check uses | Proposed |

### 3.7 Generated types that collide (§1.2 #10)

Deferred (user decision, 2026-12-15).

## 4. Order of work

1. The harness (§3.1) and the coverage test. Done.
2. Fix All providers for `BREAK0400` and `BREAK7002`, and replacements for any `BatchFixer` the harness failed (`BREAK7001`, `BREAK5105`, and the `Task` name on `BREAK5101` and `BREAK5102`). Done. Not confirmed in Visual Studio.
3. The two `TestContext` rules (§3.3), tested on the DotNetDocs shape. Done. The Test bases section of `guides/analyzers.mdx` is written. Not confirmed in Visual Studio.
4. The `MSBuildWorkspace` upgrade (§3.5) and the Breakdance 10 fixture (§3.6). Done. Not confirmed in Visual Studio.
5. Ids and fixes for the obsolete APIs (§3.4). `BREAK7003`, `BREAK7004`, and `BREAK7005` are done. `BREAK7004` and `BREAK7005` are not confirmed in Visual Studio.
6. Visual Studio check of every fix (rule 7), and docs (`guides/analyzers.mdx`).

## 5. Open decisions

| # | Decision | Options | Status |
|---|---|---|---|
| 1 | Can a Fix All action carry custom operations (`RemoveTestAssemblyItemsOperation`) in Visual Studio? | Yes. On 2026-12-17, Fix All in `src/CloudNimble.Breakdance.Samples.FixAll7002` previewed the generated `Alpha.AssemblyInfo.cs` and `Beta.AssemblyInfo.cs` lines. Apply removed the `AssemblyAttribute` item from both project files, and the next build had no BREAK7002. The action must return its solution from `GetChangedSolutionAsync`; overriding only `ComputeOperationsAsync` throws `NotSupportedException` named `BreakdanceTestAssemblyFixAllAction`. The preview dialog shows workspace text, so the project-file edit does not appear there | Answered |
| 2 | Mechanical fix for sync-to-async replacements (`BREAK7004`) | Two diagnostics (user, 2026-12-18). `BREAK7004` rewrites the call when the enclosing method is already `async`. `BREAK7005` is a separate analyzer and code fix that makes a synchronous caller `async` and awaits `GetTestableHttpServerAsync`. Built. Not confirmed in Visual Studio | Answered |
| 3 | Add an "IDE mode" to Breakdance.Roslyn's `CreateCodeFixTest` that gives Fix All only analyzer diagnostics, so consumers catch §1.1 #1 in their own fixes | `BreakdanceCodeFixTest.Hosts` defaults to both. The IDE pass keeps diagnostics an analyzer declares. One `RunAsync` runs both hosts. `CodeFixHost.Compiler` opts out. Built in `Tests.Roslyn` (`CodeFixHostTests`) | Answered |
| — | Release that carries this | Not this spec's concern (user decision, 2026-12-15) | Removed |
| — | Generated types in two test projects that reference each other (§1.2 #10) | | Deferred (user decision, 2026-12-15) |
| — | Whether the `BREAK7001` fix removes a `new TestContext` redeclaration | | Superseded by the two rules in §3.3 (user decision, 2026-12-15) |

---

[Index](02-baseline-generation.md) · [Previous: Headless](09-headless.md)

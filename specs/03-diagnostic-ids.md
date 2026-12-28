# Diagnostic IDs

Status: Applied. Every built descriptor uses the ids, categories and message form below, and `BreakdanceDiagnosticsTests` (in `Tests.Analyzers`) holds them to the sub-band table and the message rule. DotHttp joined the scheme for the next release, expected to be 10.0 ([DotHttp](#dothttp)).

This file is the rule for numbering `BREAK` diagnostics, modeled on the XmlEssentials scheme (`XmlEssentials/spec/29-diagnostic-ids.md`): four digits, the thousands digit is a band that says what kind of mistake the diagnostic reports, every band is divided into sub-bands of a hundred, and a diagnostic is filed by its cause. References written **§n** point to [02-baseline-generation.md](02-baseline-generation.md).

## Why bands

A band lets a reader tell the kind of mistake from the number, and lets a project set severity for a whole kind with one `.editorconfig` line. The XmlEssentials research (from the id lists of dotnet/roslyn, dotnet/msbuild and NuGet.Client) found that a band scheme survives only when its table is written down and every new id is allocated from it: MSBuild and NuGet still honor theirs, while C#'s fell apart. This file is that table.

## The bands

An id is `BREAK` and four digits. The thousands digit is the band.

| Band | Ids | Category | What the diagnostic is about | What the developer changes to fix it |
|---|---|---|---|---|
| Not used | `BREAK0000`–`BREAK0099` | | Left blank, so no new id reads like one of the first, three-digit-style ids (`BREAK0001`, `BREAK0112`) | |
| Project setup | `BREAK0100`–`BREAK0999` | `Breakdance.Setup` | What the project must reference or define for Breakdance to work: the test platform version, the test framework, target frameworks, symbols | The project file: a package, a property, a symbol |
| Baseline generators | `BREAK1000`–`BREAK1999` | `Breakdance.Generators` | A `[BreakdanceBaseline]` method Breakdance cannot call, or one that would never run | The generator method or its declaring type |
| Entry points | `BREAK2000`–`BREAK2999` | `Breakdance.EntryPoint` | The test application's entry point: the VSTest takeover, `StartupObject`, a custom `Main`, `BreakdanceEntryPoint` | `StartupObject`, `Main`, or `BreakdanceEntryPoint` |
| Public API baselines | `BREAK3000`–`BREAK3999` | `Breakdance.PublicApi` | The `BreakdancePublicApi` opt-in: metadata values, filters, attribute forms | The `BreakdancePublicApi` metadata or attribute |
| HTTP files | `BREAK4000`–`BREAK4999` | `Breakdance.Http` | `.http` files read by Breakdance.DotHttp | The `.http` file |
| Usage | `BREAK5000`–`BREAK5999` | `Breakdance.Usage` | A call to a Breakdance test base or helper that is wrong or wasteful: AspNetCore, Blazor, WebApi, Azurite, DotHttp at run time | A call site |
| Unassigned | `BREAK6000`–`BREAK6999` | | Room for a band nobody has needed yet | |
| API lifecycle | `BREAK7000`–`BREAK7999` | `Breakdance.Lifecycle` | A Breakdance member that is obsolete or experimental, reported by the compiler from `[Obsolete(DiagnosticId = …)]` and `[Experimental]` | A use of the member |
| Unassigned | `BREAK8000`–`BREAK9999` | | | |

Severity is not part of the band: an error and a warning about the same kind of mistake are neighbors. Every descriptor in a band has that band's category, because `.editorconfig` can set severity by category but not by id range:

```ini
dotnet_analyzer_diagnostic.category-Breakdance.PublicApi.severity = suggestion
```

### Sub-bands

A sub-band groups the rules about one thing inside a band. It starts at a multiple of 100 and holds a hundred ids. A new id is the next unused number in its sub-band. A hundred no row covers is unassigned, and is where a new sub-band of that band goes. A sub-band has no category of its own.

| Band | Sub-band | Ids | Holds |
|---|---|---|---|
| Project setup | Test platform | `BREAK0100`–`BREAK0199` | Microsoft.Testing.Platform versions and packages |
| | Test frameworks | `BREAK0200`–`BREAK0299` | Which test frameworks are referenced; symbols a framework needs |
| | Target frameworks | `BREAK0300`–`BREAK0399` | `TargetFrameworks`, `BreakdanceDefaultTargetFramework` |
| | Language version | `BREAK0400`–`BREAK0499` | `LangVersion` and the C# version Breakdance requires |
| | Build integration | `BREAK0900`–`BREAK0999` | The `buildTransitive` files and the properties they read |
| Baseline generators | Signatures | `BREAK1000`–`BREAK1099` | Parameters and return types |
| | Declaring types and accessibility | `BREAK1100`–`BREAK1199` | Accessibility, instance methods and their constructors, generic or abstract types |
| | Scheduling | `BREAK1200`–`BREAK1299` | `PerTfm`, and generators that would never run |
| Entry points | VSTest takeover | `BREAK2000`–`BREAK2099` | `StartupObject`, forwarding to the original `Main`, `BreakdanceEntryPoint` |
| | Microsoft.Testing.Platform entry points | `BREAK2100`–`BREAK2199` | A custom `Main` and extension registration |
| Public API baselines | Opt-in values | `BREAK3000`–`BREAK3099` | `BreakdancePublicApi` metadata and `Filter` values |
| | Attribute forms | `BREAK3100`–`BREAK3199` | Generic and non-generic `[BreakdancePublicApi]` |
| HTTP files | Requests | `BREAK4000`–`BREAK4099` | Request lines and methods |
| | Headers and bodies | `BREAK4100`–`BREAK4199` | |
| | Variables | `BREAK4200`–`BREAK4299` | |
| Usage | ASP.NET Core and Web API | `BREAK5000`–`BREAK5099` | |
| | Blazor | `BREAK5100`–`BREAK5199` | |
| | Azurite | `BREAK5200`–`BREAK5299` | |
| | DotHttp | `BREAK5300`–`BREAK5399` | Run-time calls, not `.http` file contents |
| API lifecycle | Obsolete members | `BREAK7000`–`BREAK7499` | |
| | Experimental members | `BREAK7500`–`BREAK7999` | |

## Rules

1. **A new id is the next unused number in its sub-band**, looked up in [the register](#the-register), not in the descriptors file alone.
2. **The band and sub-band are those of the cause**: what the developer changes to fix the diagnostic, which is the fix its message gives. `BREAK0115` is reported because of a Public API attribute, but its fix is a symbol in the project file, so it is project setup. A rule about `StartupObject` is an entry point rule even though `StartupObject` is a project property, because the entry points band owns that property.
3. **Related rules are neighbors because they share a sub-band.** No number is held back inside a sub-band; the sub-bands are the only reservation.
4. **An id that was in a release is never given a second meaning, and never renumbered.** A release is a version tag. A retired id stays in the register as retired, so an old `NoWarn`, `.editorconfig` severity or `#pragma` never attaches to another rule. `AnalyzerReleases.Shipped.md` records it, and `RS2008` checks it.
5. **An id that was never in a release may be renumbered or reused** until the release that first carries it.
6. **A full sub-band continues in an unassigned hundred of the same band**, and the sub-band table gains a row naming it as the continuation.
7. **A descriptor's category is its band's.**
8. **The documentation follows the bands.** `guides/analyzers.mdx` has a `##` heading per band and a `###` heading per sub-band that has a rule, each with its own table in id order; a new rule is a new last row.
9. **The register changes in the commit that adds, retires or renames a diagnostic**, together with `AnalyzerReleases.Unshipped.md`.

## Messages

Adopted from XmlEssentials: what is wrong, on what, then one concrete fix.

- Exactly two sentences: the problem, then the fix. Name the method, type, reference or property.
- One fix, by name. Never "X or Y", never "consider". When two fixes are valid, give the one that keeps what the developer most likely meant; the docs page names the other.
- No narration of consequences; that goes on the docs page.
- The title is a noun phrase that names the mistake.
- Every message ends with a period, so a message is always two sentences (Roslyn's `RS1032` rejects a one-sentence message that ends with one).
- A descriptor has a real message format with arguments, never `{0}` alone, so the rule can be checked on the format. A rule with several causes passes the cause as an argument and keeps one fix (`BREAK4100`: "The header '*X*' is not valid: *there is no name before a colon*. Write it as 'Name: Value'.").

`BreakdanceDiagnosticsTests.Descriptors_EachMessage_IsAProblemAndOneFix_AndIsLongerThanItsTitle` checks every format: it ends with a period, has exactly one ". " (two sentences), has no " or " and no "consider", and is longer than its title.

| Id | Status | Before | Now |
|---|---|---|---|
| `BREAK0122` → `BREAK2001` | Applied | The project's StartupObject '*X*' cannot be found. Breakdance replaces StartupObject and forwards to the original Main, so fix or remove the property. | The project's StartupObject '*X*' cannot be found. Set StartupObject to a type with a static Main. |
| `BREAK0113` → `BREAK3100` | Applied | The project targets *net48*, so use [BreakdancePublicApi(typeof(*T*))] instead of [BreakdancePublicApi<*T*>]. With a generic attribute on a test class, MSTest discovers no tests in the assembly on .NET Framework 4.8. | The project targets *net48*, where [BreakdancePublicApi<*T*>] on a test class keeps MSTest from discovering any test in the assembly. Use [BreakdancePublicApi(typeof(*T*))]. |
| `DOTHTTP005` → `BREAK4001` | Applied | Unknown HTTP method: '*PURGE*' | The HTTP method '*PURGE*' is not a standard method. Use one of OPTIONS, GET, HEAD, POST, PUT, PATCH, DELETE, TRACE, CONNECT. |

## The register

Every id, in order. None of the `BREAK` ids is in a release yet (`AnalyzerReleases.Shipped.md` is empty), so by rule 5 they can still be renumbered until 10.0 ships. "Was" is the id the rule had before this scheme.

| Id | Sub-band | Reports | Severity | Was | State |
|---|---|---|---|---|---|
| `BREAK0100` | Test platform | An MTP project references a `Microsoft.Testing.*` assembly older than 2.0 | Error | `BREAK0101` | Built |
| `BREAK0200` | Test frameworks | A reference is marked for Public API tests but no supported test framework is referenced | Warning | `BREAK0110` | Built |
| `BREAK0201` | Test frameworks | A reference is marked for Public API tests and more than one test framework is referenced | Warning | `BREAK0111` | Built |
| `BREAK0202` | Test frameworks | A TUnit project marks assemblies only with the attribute and `BREAKDANCE_PUBLICAPI_TUNIT` is not defined | Warning | `BREAK0115` | Built |
| `BREAK0300` | Target frameworks | The developer set `BreakdanceDefaultTargetFramework` to a target framework the project does not build, so once-only generators run on the highest one instead. The SDK's own default is not reported (§16 #2) | Warning | `BREAK0102` | Built |
| `BREAK0400` | Language version | The project compiles with a C# version older than `BreakdanceLanguageVersionAnalyzer.MinimumLanguageVersion` (14); the code fix sets `LangVersion` | Warning | (new) | Built |
| `BREAK1000` | Signatures | A generator method has parameters Breakdance cannot supply | Error | `BREAK0001` | Built |
| `BREAK1001` | Signatures | A generator method returns something other than `void`, `Task` or `ValueTask` | Warning | `BREAK0005` | Built |
| `BREAK1100` | Declaring types and accessibility | A generator method, or a type it is nested in, is `private`, `protected` or `private protected`, or a type is file-local (internal is enough) | Error | `BREAK0002` | Built |
| `BREAK1101` | Declaring types and accessibility | A generator method is generic or in a generic type, or an instance generator's type is abstract, an interface, or has no parameterless constructor | Error | `BREAK0003` | Built |
| `BREAK1102` | Declaring types and accessibility | A class that holds a `[BreakdanceBaseline]` method is not `partial`, so generated wrappers land on a peer type. The code fix adds `partial`. Info, so `TreatWarningsAsErrors` does not fail the build | Info | (new) | Built |
| `BREAK2000` | VSTest takeover | The project sets its own `StartupObject`; Breakdance forwards to it | Info | `BREAK0121` | Withdrawn: forwarding works, so nothing needs fixing. Never released, so the id may be reused (rule 5) |
| `BREAK2001` | VSTest takeover | The project's `StartupObject` names a missing type or one with no suitable `Main` | Error | `BREAK0122` | Built |
| `BREAK2002` | VSTest takeover | Baselines were requested but `BreakdanceEntryPoint` is `false`, so nothing is generated (§16 #9) | Warning | None | Built |
| `BREAK2100` | Microsoft.Testing.Platform entry points | No code in an MTP project calls, or makes a delegate from, `AddSelfRegisteredExtensions` or `BreakdanceForMtp.AddExtensions`, so `Main` never registers Breakdance | Warning | `BREAK0120` | Built |
| `BREAK3000` | Opt-in values | A `BreakdancePublicApi` value or `Filter` has an empty entry or a character no type name can have, or a `Filter` is empty. An empty metadata value marks nothing (user decision: MSBuild cannot tell it from no metadata) | Error | `BREAK0112` | Built |
| `BREAK3001` | Opt-in values | An assembly marked with `BreakdancePublicApi` is not one of the project's references, so its report cannot be written at compile time | Warning | (new) | Built |
| `BREAK3002` | Opt-in values | A valid `BreakdancePublicApi` value or `Filter` selects no public type, so the generated test could only fail | Warning | (new) | Built |
| `BREAK3100` | Attribute forms | The generic attribute in a project with a .NET Framework target | Warning | `BREAK0113` | Built |
| `BREAK3101` | Attribute forms | The non-generic attribute in a project without a .NET Framework target | Warning | `BREAK0114` | Built |
| `BREAK4000` | Requests | A request line error in a `.http` file | Error | `DOTHTTP001` | Built |
| `BREAK4001` | Requests | An unknown HTTP method in a `.http` file | Warning | `DOTHTTP005` | Built |
| `BREAK4100` | Headers and bodies | A header error in a `.http` file | Error | `DOTHTTP002` | Built |
| `BREAK4101` | Headers and bodies | A body problem in a `.http` file | Warning | `DOTHTTP004` | Built |
| `BREAK4200` | Variables | A variable error in a `.http` file | Error | `DOTHTTP003` | Built |
| `BREAK5100` | Blazor | A Headless MSTest class is missing `[DoNotParallelize]` | Warning | (new) | Built |
| `BREAK5101` | Blazor | A Headless test calls sync `TestSetup` or `TestTearDown` | Warning | (new) | Built |
| `BREAK5102` | Blazor | A Headless test class never calls `TestSetupAsync` | Error | (new) | Built |
| `BREAK5103` | Blazor | WebAssembly or Auto is armed without `UseClientAssembly` | Error | (new) | Built |
| `BREAK5104` | Blazor | `UseClientAssembly`, `UseRootComponent`, or `Mode` is set in a test method | Warning | (new) | Built |
| `BREAK5105` | Blazor | A WebAssembly Headless test asserts `CircuitProbe` activity | Warning | (new) | Built |
| `BREAK5400` | Test bases | A class derived from `BreakdanceTestBase` declares a property of MSTest's `TestContext` type. The code fix removes it and rewrites its reads to `CurrentTestContext` | Warning | (new) | Built |
| `BREAK5401` | Test bases | `TestContext.Member` binds `TestContext` to MSTest's type and `Member` is an instance member. The code fix rewrites the receiver to `CurrentTestContext` | Warning | (new) | Built |
| `BREAK7000` | Obsolete members | `[BreakdanceManifestGenerator]` is used; a code fix replaces it with `[BreakdanceBaseline]` | Warning | `CS0618` (and the proposed `BREAK0010`) | Built |
| `BREAK7001` | Obsolete members | A class derives from `BreakdanceMSTestBase`; a code fix moves it to `BreakdanceTestBase` and the generated `CurrentTestContext` | Warning | (new) | Built |
| `BREAK7002` | Obsolete members | `[BreakdanceTestAssembly]` is applied, in a C# file or through a project file `<AssemblyAttribute>` item; a code fix removes it | Error | (new) | Built |
| `BREAK7003` | Obsolete members | `TestCacheDelegatingHandlerBase`, `TestCacheReadDelegatingHandler`, `TestCacheWriteDelegatingHandler`, or `ResponseFilesPath` is used. The code fix renames them to the response snapshot types | Warning | `CS0618` | Built |
`BREAK7000` is the attribute's own `[Obsolete(DiagnosticId = "BREAK7000")]`, reported by the compiler, so it has no descriptor and no `AnalyzerReleases` entry. `DiagnosticId` exists only on .NET 5 and later, so `Breakdance.Assemblies` compiles `Polyfills/ObsoleteAttribute.cs` for net48 and netstandard2.0: the compiler recognizes an obsolete attribute by its full name and reads `DiagnosticId` from it, so consumers on .NET Framework get `BREAK7000` too (verified by a net48 consumer build). The polyfill shadows mscorlib's attribute inside that assembly, so those two builds suppress `CS0436`; the assembly's other `[Obsolete]` members still report `CS0618` because they set no id. The code fix is `CodeFixes/BreakdanceManifestGeneratorCodeFixProvider` in `CloudNimble.Breakdance.Analyzers`. Code fixes need `Microsoft.CodeAnalysis.Workspaces`, which the command-line compiler does not load, so Roslyn's `RS1038` warns against referencing it from an assembly with generators or analyzers. The project suppresses `RS1038` deliberately: a prototype showed a command-line build of a consumer still loads and runs the generators, because the compiler only loads the types it runs. The rule that keeps this safe is that no generator or analyzer code touches a Workspaces type.

`BREAK0300` is raised the same way, by the `BreakdanceCheckDefaultTargetFramework` target, because only MSBuild can tell a value the developer set from the SDK's default.

`BREAK2002` is raised by the `BreakdanceGenerateBaselines` target in `buildTransitive/Breakdance.Assemblies.targets` with MSBuild's `Warning` task, because only MSBuild knows that generation was requested. Like `BREAK7000` it has no descriptor and no `AnalyzerReleases` entry; its message follows the message rule, and `BuildTransitiveTargetsTests` checks it.

`BREAK7001` is reported by `BreakdanceMSTestBaseAnalyzer` rather than by an `[Obsolete]` id: `dotnet format analyzers` applies code fixes only to analyzer diagnostics (verified: it ignored the same fix for the compiler-reported id), and `dotnet breakdance upgrade` relies on it to move every class off `BreakdanceMSTestBase` before it removes the package. `Breakdance.Extensions.MSTest2`'s `LogAndReturnMessageContentAsync` has a plain `[Obsolete]` (`CS0618`), so that package needs no `ObsoleteAttribute` polyfill; no source change is needed for it, because the generated method has the same signature and is generated only once the package is gone.

`BREAK7002` is reported two ways under one id (user decision: obsolete as an error, with an analyzer and code fix for every form, and `dotnet breakdance upgrade` for project files):

- The attribute's own `[Obsolete(..., true, DiagnosticId = "BREAK7002")]`, at every use. The polyfill gained the `(string, bool)` constructor for net48 and netstandard2.0; a net48 consumer build reports the error with the same id. For an `<AssemblyAttribute>` item the use is in the assembly info file MSBuild generates under `obj`, so the message also names the item.
- `BreakdanceTestAssemblyAnalyzer`'s descriptor, only when the attribute was applied in a generated file, reported on `GeneratedCode.FindAnchor`'s file like `BREAK0400`, so the IDE offers the fix on a file the developer can edit. The command-line compiler runs no analyzers on a compilation that has errors (verified by a consumer build), so this copy appears only in the IDE.

`CodeFixes/BreakdanceTestAssemblyCodeFixProvider` removes the attribute from a C# file (short, suffixed, qualified, or aliased; a shared list keeps its other attributes; dead `using`s go) or, for either diagnostic of the project-file form, removes the item from `Project.FilePath` through a custom `CodeActionOperation` (`RemoveTestAssemblyItemsOperation`), because a project file is not a workspace document. `dotnet format` applies only workspace changes, so `dotnet breakdance upgrade` removes the items itself, from every `*.csproj`, `Directory.Build.props` and `Directory.Build.targets` under the solution folder, with the same `TestAssemblyAttributeItems` class, which `Breakdance.Tools` compiles through a link. Items match by `Include` or `Update` (with or without the `Attribute` suffix and `global::`), whatever their `_ParameterN` children, in SDK-style and namespaced legacy project files; the rest of the file is kept byte for byte where XML allows (declaration, byte order mark, line endings).

Spec 10 covers what is wrong with these code fixes as shipped in 10.0: Fix All, indirect subclasses for `BREAK7001`, and the upgrade. `BREAK7003` renames the obsolete response-cache handlers. `BREAK7004` is the compiler id on `GetTestableHttpServer`, and its code fix rewrites the call when the enclosing method is already `async`. `BREAK7005` is the analyzer that makes a synchronous caller `async`. A suppressor hides `BREAK7004` on that synchronous caller. The Usage sub-band for test bases is `BREAK5400` and `BREAK5401`.

The next id in each sub-band:

| Band | Sub-band | Next id |
|---|---|---|
| Project setup | Test platform | `BREAK0101` |
| | Test frameworks | `BREAK0203` |
| | Target frameworks | `BREAK0301` |
| | Build integration | `BREAK0900` |
| Baseline generators | Signatures | `BREAK1002` |
| | Declaring types and accessibility | `BREAK1103` |
| | Scheduling | `BREAK1200` |
| Entry points | VSTest takeover | `BREAK2003` (`BREAK2000` is withdrawn and free) |
| | Microsoft.Testing.Platform entry points | `BREAK2101` |
| Public API baselines | Opt-in values | `BREAK3003` |
| | Attribute forms | `BREAK3102` |
| HTTP files | Requests | `BREAK4002` |
| | Headers and bodies | `BREAK4102` |
| | Variables | `BREAK4201` |
| Usage | ASP.NET Core and Web API | `BREAK5000` |
| | Blazor | `BREAK5106` |
| | Azurite | `BREAK5200` |
| | DotHttp | `BREAK5300` |
| | Test bases | `BREAK5402` |
| API lifecycle | Obsolete members | `BREAK7006` |
| | Experimental members | `BREAK7500` |

## DotHttp

Decided: DotHttp joins the scheme in the next release, expected to be 10.0. `DOTHTTP001`–`DOTHTTP005` shipped in Breakdance 8.0.0 (`CloudNimble.Breakdance.DotHttp/AnalyzerReleases.Shipped.md`), with category `DotHttp` and the message `{0}`. By rule 4 they are not renumbered: they are retired, and their rules continue as new `BREAK4xxx` ids with category `Breakdance.Http`.

- `AnalyzerReleases.Unshipped.md` lists the five `DOTHTTP` ids under Removed Rules and the five `BREAK4xxx` ids under New Rules, so `RS2008` keeps the history.
- The `DOTHTTP` ids are never used again, and the register keeps them as retired.
- The 10.0 release notes say that `NoWarn`, `.editorconfig` and `#pragma` entries for `DOTHTTP001`–`005` stop applying, and give each replacement id.

| Retired id | Reports | Becomes | Status |
|---|---|---|---|
| `DOTHTTP001` | Request line error | `BREAK4000` | Done in code; the 10.0 release notes are not written yet |
| `DOTHTTP002` | Header error | `BREAK4100` | Done in code; the 10.0 release notes are not written yet |
| `DOTHTTP003` | Variable error | `BREAK4200` | Done in code; the 10.0 release notes are not written yet |
| `DOTHTTP004` | Body warning | `BREAK4101` | Done in code; the 10.0 release notes are not written yet |
| `DOTHTTP005` | Unknown HTTP method | `BREAK4001` | Done in code; the 10.0 release notes are not written yet |

## Open decisions

| # | Decision | Options | Status |
|---|---|---|---|
| 1 | Does DotHttp join the scheme? | Yes, in 10.0 ([DotHttp](#dothttp)) | Decided and done |
| 2 | Apply the renumbering now? | Yes | Done |
| 3 | `[Obsolete(DiagnosticId = "BREAK7000")]` on `[BreakdanceManifestGenerator]` | With a polyfill ([the register](#the-register)) | Done |
| 4 | Adopt the message rule? | With `Descriptors_EachMessage_IsAProblemAndOneFix_AndIsLongerThanItsTitle` | Done |
| 5 | A test that holds descriptors to the table | `Descriptors_EachId_IsFourDigitsInAListedSubBand_AndHasItsBandsCategory`, plus `SubBands_EachStartsAtAHundred_StaysInOneBand_AndFollowsThePreviousOne` for the table itself | Done |

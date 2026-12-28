# Changelog

All notable changes to Breakdance, one section per release, newest first. Each release lists breaking changes, then new
features, then fixed bugs. A release without an entry for one of these has nothing to report there.

## 10.0.1 (upcoming)

### Breaking changes

- **`AssemblyConstants` is internal.** It was a public bag of keyword strings used by the reflection report writer.

### New features

- **Generate runs through your test framework.** The `[BreakdanceBaseline]` method stays unmarked. Breakdance emits
  `__BreakdanceGenerate_*` wrappers on the same `partial` class (or a peer type) so initialize hooks run. Ordinary runs
  skip them. Click one wrapper in Test Explorer to generate that baseline; a run with more than one test does not.
- **`[BreakdanceBaselineTest]`.** A generated attribute on MSTest, NUnit, xUnit, and TUnit. A `string tfm` parameter
  receives this build's target framework. MSTest folds that row, so Test Explorer shows the method name once; a named
  `UnfoldingStrategy` argument overrides the fold. TUnit still needs `[Test]` on the method.
- **Public API checks live in your namespace.** The writer and the verification test share `BreakdanceBaselines_PublicApi`.
  The check is `PublicApi_Current_MatchesBaseline`. The generated file is `BreakdancePublicApi.{framework}.g.cs`.
- **`BREAK1102`.** A class with a `[BreakdanceBaseline]` method that is not `partial` gets an Info diagnostic. The code
  fix adds `partial`, including Fix All.
- **`BREAK5400` and `BREAK5401`.** A class derived from `BreakdanceTestBase` that declares MSTest's `TestContext`
  property gets `BREAK5400`. The code fix removes the property and rewrites its reads to `CurrentTestContext`.
  `TestContext.Member` that binds to MSTest's type gets `BREAK5401`. The code fix changes the receiver to
  `CurrentTestContext`.
- **`CreateCodeFixTest` runs on the compiler host and the IDE host.** The IDE host gives Fix All only diagnostics an
  analyzer declares. Set `Hosts` to `CodeFixHost.Compiler` to run the compiler host alone.
- **`BREAK7004` and `BREAK7005`.** A call to `AspNetCoreTestHelpers.GetTestableHttpServer` reports `BREAK7004`. When the
  caller is already `async`, the code fix awaits `GetTestableHttpServerAsync`. When the caller is synchronous,
  `BREAK7005` makes that method `async` and awaits the same method.
- **The project directory is `../../..` from the test output.** `BreakdanceGenerate.ProjectDirectoryRelative`. It is not
  an absolute path and not an environment variable. The search stops at that folder.

### Fixed bugs

- A VSTest generate run left `BREAKDANCE_GENERATE=true` on the MSBuild node. A later ordinary run that reused the node
  could execute the generate wrappers and overwrite baselines. A run that is not generating now sets the variable to
  `false`.
- **Response-cache handlers report `BREAK7003`.** `TestCacheDelegatingHandlerBase`, `TestCacheReadDelegatingHandler`,
  `TestCacheWriteDelegatingHandler`, and `ResponseFilesPath` were `CS0618`. They now report `BREAK7003`. The code fix
  renames them to the response snapshot types. The constructor argument and the path property are unchanged.
- **`dotnet breakdance upgrade` applies every Breakdance code fix.** It restores the solution, loads it, and runs each
  fix at solution scope. A file compiled for more than one target framework is written once. Replacing
  Breakdance.Extensions.MSTest2 still happens after the edits that move code off that package. A project below C# 14
  gets `LangVersion` 14.
- **The packed tool includes the assemblies upgrade loads.** `Microsoft.Build.Locator`, the Roslyn workspace
  assemblies, and the cryptography assemblies ship with the tool, so `dotnet breakdance upgrade` can load them.
- **Response snapshot capture writes a temporary file, then replaces the snapshot.** A reader never sees a partial
  file. Replay retries a locked snapshot read.
- **Azurite reads its output on dedicated threads.** At most four Azurite processes start at a time.
- **Code fixes apply with Fix All.** Each Breakdance code fix runs at document, project, and solution scope.
- **Code fixes keep the file's existing line endings.**
- **A generate wrapper loads the baseline registry when it runs first.** The generate summary then names the test
  assembly and target framework.
- **`EnableMSTestRunner`, `EnableNUnitRunner`, and `UseMicrosoftTestingPlatformRunner` count as Microsoft.Testing.Platform**
  when package targets have not set `IsTestingPlatformApplication` yet.
- **A VSTest generate run writes baselines, then runs the project's other tests.**

## 10.0.0

### Breaking changes

- **Diagnostic ids renumbered.** `DOTHTTP001`–`DOTHTTP005` are retired and their rules continue under new ids in the
  `Breakdance.Http` category. `NoWarn`, `.editorconfig`, and `#pragma` entries for the old ids stop applying; replace them:

  | Retired id | Reports | New id |
  |---|---|---|
  | `DOTHTTP001` | Request line error in a `.http` file | `BREAK4000` |
  | `DOTHTTP002` | Header error | `BREAK4100` |
  | `DOTHTTP003` | Variable error | `BREAK4200` |
  | `DOTHTTP004` | Body warning | `BREAK4101` |
  | `DOTHTTP005` | Unknown HTTP method | `BREAK4001` |

- **Public API baselines must be regenerated once.** The generated Public API tests now compare against a report the
  compiler writes, which shows C# as declared (`const`, `static class`, `init`, `ref`/`in`, nullable annotations,
  operators, extension blocks). Baselines written by the old reflection report no longer match. Run
  `dotnet breakdance generate` once after upgrading.
- **`dotnet breakdance generate` runs your tests' own builds.** The tool now runs `dotnet test` once on the solution
  (`--breakdance-generate` on Microsoft.Testing.Platform, `-p:BreakdanceGenerate=true` on VSTest) instead of loading
  every target framework's build into its own process. The `-project` option is removed; use `-path` with a solution
  file or folder.
- **VSTest test projects get a generated entry point.** Every VSTest test project that references a Breakdance package
  builds as an executable whose `StartupObject` is `CloudNimble.Breakdance.Assemblies.BreakdanceEntryPoint`. It forwards
  to your own `Main` when you have one. Set `<BreakdanceEntryPoint>false</BreakdanceEntryPoint>` to opt out.
- **Microsoft.Testing.Platform 1.x is rejected.** A Microsoft.Testing.Platform test project that references a
  `Microsoft.Testing.*` assembly older than 2.0 fails to build with `BREAK0100`. Update the adapter, for example to
  NUnit3TestAdapter 6.x or MSTest 4.x. VSTest projects are not affected.
- **C# 14 is the minimum language version.** Projects that compile with an older `LangVersion` get `BREAK0400`, whose
  code fix sets it.
- **`BlazorBreakdanceTestBase.BUnitTestContext` is read-only.** The setter is private and the property is `null` until
  `TestSetup` or `TestSetupAsync` runs.
- **`[BreakdanceTestAssembly]` fails the build.** Breakdance no longer reads it, so it is obsolete as an error
  (`BREAK7002`). Remove it from the project file's `<AssemblyAttribute>` items or from `AssemblyInfo.cs`; nothing replaces
  it. A code fix removes either form, and `dotnet breakdance upgrade` removes the project file items from a whole solution.
- **`PrivateObject` and `PrivateType` behave differently in two cases.** Both were inherited from MSTest.
  - Setting an indexer without parameter types, such as `SetProperty("Item", value, index)`, used the value as the index
    and the index as the value. The arguments are now used as documented, so a call that passed them swapped to make
    it work must be swapped back.
  - A constructor, getter, or setter that throws now always throws its own exception. Constructing by arguments, and
    reading or writing a property by parameter types, used to throw a `TargetInvocationException` that wrapped it.
- **The reflection Public API report writes some declarations differently.** Text from
  `PublicApiHelpers.GetPublicApiSurfaceReport` or `PublicApiBaselineHelpers.GetReport` that you compare with a stored copy
  must be stored again, and so must a baseline written by `PublicApiBaselineHelpers.WriteBaseline`. The generated Public
  API tests do not use this report.
  - A constant is `const` (was `static`, or `readonly` for a `decimal`), and a static read-only field is
    `static readonly` (was `readonly`).
  - A field with no value to show ends after its name, as in `public int Count;` (was `public int Count = ;`). That is
    an instance field, a static field that is `null`, or a static field whose value cannot be read or written as text
    (was the text and stack trace of the exception).
  - `bool` values are `true` and `false` (were `True` and `False`).
  - `protected internal` and `private protected` types and members are written with those keywords (were `protected`).
  - Protected events are listed (were left out).
  - Interface methods and enum members no longer start with a space.
  - A property or event with one hidden accessor has one space after the opening brace, as in `{ public set; }` (was
    two).
- **`BreakdanceTestBase.Dispose()` disposes `DefaultScope`.** It left the scope and its scoped services undisposed,
  unlike `DisposeAsync()`. `DefaultScope` is `null` afterwards.
- **Three exceptions changed.**
  - `GetFieldValue`, `SetFieldValue`, `GetPropertyValue`, and `SetPropertyValue` on `object` report a missing member
    with `fieldName` or `propertyName` as the `ParamName` of the `ArgumentOutOfRangeException` (was the name of the
    missing member).
  - `GetAllServiceDescriptors` and `GetContainerContentsLog` on a host builder whose host has not been built throw
    `InvalidOperationException` (was `ArgumentNullException` for a `provider` parameter the caller never passed).
  - The `ArgumentException` a response snapshot handler throws for a request URI without path segments has `request`
    as its `ParamName` and the explanation as its message (they were swapped).
- **Deprecated APIs.** These still work and report a warning that names the replacement:
  - `[BreakdanceManifestGenerator]` (`BREAK7000`): use `[BreakdanceBaseline]`. A code fix replaces the attribute.
  - `BreakdanceMSTestBase` in Breakdance.Extensions.MSTest2 (`BREAK7001`): derive from `BreakdanceTestBase` and use the
    generated `CurrentTestContext`. `dotnet breakdance upgrade` applies the code fix to the whole solution and swaps
    the package for Breakdance.Assemblies.
  - `TestContextExtensions.LogAndReturnMessageContentAsync` in Breakdance.Extensions.MSTest2 (`CS0618`): Breakdance now
    generates a method with the same signature in every test project, so calls compile unchanged once the package is
    removed.

### New features

- **Baseline generation redesign.** `[BreakdanceBaseline]` marks a method that writes baseline files. Breakdance passes
  it the target framework (`string tfm`) and the project directory, runs it once on the default target framework or on
  every one with `PerTfm = true`, and runs it in the test application on that framework's own runtime, .NET Framework
  4.8 included. Generator calls are emitted at compile time; nothing is discovered by reflection. Generate with
  `dotnet breakdance generate` or `dotnet test -p:BreakdanceGenerate=true`. Works on Microsoft.Testing.Platform and
  VSTest with MSTest, NUnit, xUnit (v2 on VSTest, v3 on Microsoft.Testing.Platform), and TUnit.
- **Public API baselines without boilerplate.** Mark a referenced assembly with `BreakdancePublicApi="Assembly"` on its
  `ProjectReference`, `[BreakdancePublicApi<T>]`, or `[BreakdancePublicApi(typeof(T))]`, optionally filtered by type
  name globs. Breakdance generates a writer for `Baselines/<tfm>/<assembly>.txt` and a test in your test framework that
  fails when the public API changes.
- **Compile-time Public API report.** The report is written by the compiler from the reference's metadata, so it shows
  C# 13 params collections, C# 14 extension blocks and compound assignment operators, and C# 15 unions and closed
  classes. Nothing loads the assembly at run time.
- **Breakdance.Analyzers.** Analyzers, source generators, and code fixes now ship inside Breakdance.Assemblies and report
  misconfiguration at build time with `BREAK` diagnostics in bands: project setup (`BREAK0100`–`BREAK0400`), baseline
  generators (`BREAK1000`–`BREAK1101`), entry points (`BREAK2001`–`BREAK2100`), Public API baselines
  (`BREAK3000`–`BREAK3101`), `.http` files (`BREAK4000`–`BREAK4200`), Headless usage (`BREAK5100`–`BREAK5105`), and API
  lifecycle (`BREAK7000`–`BREAK7002`). One `.editorconfig` line sets the severity of a whole band.
- **`CurrentTestContext`.** Every test project gets a `CurrentTestContext` property typed to its framework (MSTest 3.10
  and later, NUnit, xUnit v3, TUnit), readable by name from any class, plus a generated `LogAndReturnMessageContentAsync`
  extension.
- **`dotnet breakdance upgrade`.** Removes the obsolete `[BreakdanceTestAssembly]` items, moves every class off `BreakdanceMSTestBase`, and replaces Breakdance.Extensions.MSTest2
  with Breakdance.Assemblies at the same version.
- **`BreakdanceForMtp.AddExtensions`.** A Microsoft.Testing.Platform project with a hand-written `Main` calls it to
  register Breakdance; `BREAK2100` reports a `Main` that registers nothing.
- **Breakdance.Roslyn.** `BreakdanceRoslynTestBase` wraps Microsoft.CodeAnalysis.Testing for analyzer, code fix, and
  source generator tests: references from the running runtime with nothing downloaded, per-class references and
  language version, `RunGenerator` that returns the output and surfaces generator exceptions, `VerifyGeneratorCaching`,
  generator output baselines (`GeneratorBaselineHelpers`), and checks for Workspaces dependencies, export attributes,
  generated-code markers, and cancellation.
- **Breakdance.AspNetCore.Headless and Breakdance.Blazor.Headless.** Drive a live Kestrel host, or a live Blazor app in
  Interactive Server, WebAssembly, or Auto, from a test: type, click, hover, read the accessibility tree, and take
  screenshots. The app needs no test markup or startup code: Breakdance adds a JS initializer to the test host to learn
  when each Blazor runtime is ready, and `WaitForWebAssemblyReadyAsync` puts an Auto app on its warm visit.
- **Breakdance.Blazor modernized.** `BlazorWebAppBreakdanceTestBase` hosts Razor Components on TestServer for static
  server rendering. `BlazorBreakdanceTestBase` adds `TestSetupAsync` and `TestTearDownAsync`, `Render<TComponent>`,
  navigation helpers (`NavigateTo`, `Refresh`, `NotFound`, `NavigationHistory`), `AddAuthorization`,
  `AddPersistentComponentState`, `SetRendererInfo`, `SetTimeProvider`, and keyed services.
- **Azurite 3.38.** Breakdance.Azurite requires Azurite 3.38.0 or later, upgrades stale global installs at build, and
  supports table-only mode.

### Fixed bugs

- Baseline generation regenerated only the first target framework of a multi-targeted test project; the others failed
  with "A different copy of assembly … is already loaded".
- Baseline generators ran on the tool's runtime, so a net10.0 build could write net11.0 output into its baselines.
- A baseline generator that threw still reported success. Failures now print `[Breakdance] FAIL` and exit non-zero.
- The reflection Public API report wrote optional parameters as `params`, dropped `params` from arrays, dropped generic
  method type parameters, wrote ``List`1<T>``, and left out the colon before a base list.
- `PrivateType.SetStaticProperty(name, value, parameterTypes, args)` never found the property, and
  `GetStaticProperty` with parameter types found it only when the caller passed visibility flags.
- `PrivateType.InvokeStatic` did not find a generic method whose parameter is one of its type parameters.
- `PrivateObject` kept the generic methods of the first object's type after `Target` was set to an object of another type.
- `PrivateObject.GetArrayElement` and `SetArrayElement` did not find an array held in a property.
- `new PrivateObject(obj, memberToAccess)` threw `NullReferenceException` for a null path; it now throws
  `ArgumentNullException`.
- `GetAllServiceDescriptors` and `GetContainerContentsLog` threw `ArgumentOutOfRangeException` for a service scope on
  .NET 10 and .NET 11.
- The reflection Public API report threw `ArgumentException` for a class with an enum-typed constant or static field.
- A response snapshot path that was too long by exactly the length of its file name threw
  `ArgumentOutOfRangeException` instead of the `InvalidOperationException` that explains it.
- Response snapshot paths were one file name with backslashes on Linux and macOS.
- Stopping Azurite leaked the process and its ports; reading its output could starve the
  thread pool before .NET 11; `azurite-table` reported the wrong port.

## 9.0.0

### Breaking changes

- Packages target .NET 11 and .NET 10 (plus .NET Standard 2.0 and .NET Framework 4.8 where they already did). .NET 8
  and .NET 9 are no longer targeted.
- `TestCacheDelegatingHandlerBase`, `TestCacheReadDelegatingHandler`, and `TestCacheWriteDelegatingHandler` are
  deprecated. Use `ResponseSnapshotHandlerBase`, `ResponseSnapshotReplayHandler`, and `ResponseSnapshotCaptureHandler`.

### New features

- **Breakdance.DotHttp.** Write API tests in Visual Studio's `.http` file format, with variables, environments, and
  request chaining. A source generator turns `.http` files into tests and reports `.http` file errors at build time.
- **Response snapshots.** `ResponseSnapshotCaptureHandler` records real HTTP responses to files and
  `ResponseSnapshotReplayHandler` serves them back, replacing the test cache handlers.
- Dependency updates: EasyAF 5 and the current Azure SDKs.

## 8.0.2

### Fixed bugs

- `TestCacheWriteDelegatingHandler` retries when a cache file is locked by another test, instead of failing.
- Fixed asynchronous setup issues in `AspNetCoreBreakdanceTestBase`.

## 8.0.1

### Fixed bugs

- Fixed Breakdance.Extensions.MSTest2 against the MSTest framework packages.

## 8.0.0

### Breaking changes

- Packages target .NET 10, .NET 9, and .NET 8 (plus .NET Standard 2.0 and .NET Framework 4.8 where they already did).
  .NET 6 is no longer targeted.
- Breakdance.Blazor moved to bUnit 2.0: `BUnitTestContext` is a `BunitContext`.
- Breakdance.AspNetCore builds its test host with `IHostBuilder` instead of the obsolete `WebHostBuilder`.
- The synchronous `AspNetCoreTestHelpers.GetTestableHttpServer` overloads are deprecated. Use
  `GetTestableHttpServerAsync`.
- `ClaimsPrincipalTestHelpers` is removed. `DependencyInjectionTestHelpers` is replaced by extension methods on
  `ServiceDescriptor`.
- Breakdance.AspNetCore.SignalR is removed.

### New features

- **Breakdance.Azurite.** Run tests against real Azure Blob, Queue, and Table storage through a managed Azurite
  instance, with storage reset methods.
- Microsoft.Testing.Platform support and MSTest 4.

## 7.0.0

### Breaking changes

- .NET 7 and .NET Framework 4.7.2 are no longer targeted, and Breakdance.Assemblies' .NET Standard 2.1 build is
  replaced by .NET Standard 2.0. Packages target .NET 9, .NET 8, and .NET 6 (plus .NET Standard 2.0 and .NET Framework
  4.8 where they already did).

### New features

- `GetKeyedService` and `GetKeyedServices` helpers on the test base classes.
- `BreakdanceMSTestBase`, which provides the MSTest `TestContext`.

## 6.0.0

### Breaking changes

- .NET Core 3.1 is no longer targeted.

### New features

- .NET 8 support.

## 5.0.1

No code changes. The readme gained build and release badges.

## 5.0.0

### Breaking changes

- `TestableNavigationManager` is removed. Use bUnit's `FakeNavigationManager`.
- `ConfigureServices` is removed from `BlazorBreakdanceTestBase`. The test host's services are bUnit's fallback service
  provider.
- Breakdance.Restier is removed from this repository.

### New features

- .NET 7 and .NET Framework 4.8 support.
- `GetScopedServices` on `BreakdanceTestBase`, and `ClassSetup`.
- A `TestSetup` overload for `BlazorBreakdanceTestBase`.
- **Breakdance.AspNetCore.SignalR**, with a testable hub connection.

### Fixed bugs

- Multiple handlers registered for the same SignalR method name are all invoked.

## 4.0.0

### Breaking changes

- .NET 5 is no longer targeted.

### New features

- `GetHttpClient` combines URL path segments with Flurl.

### Fixed bugs

- `TestableNavigationManager` handles query strings.
- Breakdance.WebApi's `GetTestableHttpRequestMessage` defaults `resource` to an empty string instead of `null`, so URLs
  combine correctly.

## 3.0.1

### Fixed bugs

- Fixed requests that ignored `HttpClient.BaseAddress`.

## 3.0.0

### Breaking changes

- `BlazorTestBase` is renamed `BlazorBreakdanceTestBase` and derives from the new `BreakdanceTestBase`.
- Breakdance.Assemblies' .NET Standard 2.0 build is replaced by .NET Standard 2.1.

### New features

- .NET 6, .NET Core 3.1, and .NET Standard 2.1 support.
- `BreakdanceTestBase`, the common base class with an `IHost` and virtual `GetService` and `GetServices`.
- **Breakdance.AspNetCore**, for ASP.NET Core tests on an in-memory `TestServer`, with `HttpClientHelpers`.
- **Breakdance.Blazor**, for Razor component tests with bUnit.
- **Breakdance.Extensions.MSTest2**, MSTest helpers that also run on .NET Framework.
- `TestCacheDelegatingHandler`, with file extensions chosen by MIME type.
- `PrivateObject` and `PrivateType`.

### Fixed bugs

- Fixed a `NullReferenceException` in `AspNetCoreBreakdanceTestBase` and `AspNetCoreTestHelpers`.
- Improved file handling in the test cache writer.

## 2.0.0

### New features

- Dependency injection test helpers that log the contents and order of a container.
- `dotnet breakdance`, a tool that generates baselines and dependency injection container reports.
- `ClaimsPrincipalTestHelpers`.
- `HttpResponseMessageExtensions` overloads that take serializer settings.
- Support for asynchronous baseline generator methods.
- .NET 5 support.

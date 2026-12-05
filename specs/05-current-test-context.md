# Spec: CurrentTestContext

Status: Built

Every capability is marked **Verified** (prototyped and run, or covered by an automated test that is named) or **Proposed**.

## 1. Problem

Breakdance supports MSTest, NUnit, xUnit and TUnit, and its base classes (`BreakdanceTestBase`, `AspNetCoreBreakdanceTestBase` and the rest) are shared by all of them. Test code needs the current test's context, for example to log an HTTP response, but:

- MSTest only populates a `TestContext` property or constructor parameter the test class declares, which is easy to forget. `BreakdanceMSTestBase` declared it, but a class can only have one base class, so a class deriving from `AspNetCoreBreakdanceTestBase` could not also derive from it.
- A constructor parameter is a per-framework convention and does not fit base classes shared across frameworks.
- `BreakdanceTestBase` lives in `Breakdance.Assemblies`, which references no test framework, so it cannot declare a member typed to one.

## 2. What the frameworks offer

Read from each framework's source on its default branch (2026-12-04).

| Framework | Static current test | Storage |
|---|---|---|
| MSTest 4 | None | |
| NUnit | `TestContext.CurrentContext` | `AsyncLocal<TestExecutionContext>` |
| xUnit v3 | `TestContext.Current` (`ITestContext`) | `AsyncLocal<TestContext>` |
| xUnit v2 | None; `ITestOutputHelper` through the constructor | |
| TUnit | `TestContext.Current` | `AsyncLocal`, with `Activity.Current` baggage as a fallback |

MSTest added `[GlobalTestInitialize]` and `[GlobalTestCleanup]` in 3.10: methods that run around every test in the assembly and receive its `TestContext`.

## 3. Design

`BreakdanceTestContextGenerator` (in `Breakdance.Analyzers`) generates, into each test project:

- `CloudNimble.Breakdance.Assemblies.BreakdanceTestContext`, an internal static class with a `CurrentTestContext` property typed to the project's framework, imported into every file with `global using static`.
- For MSTest only, `BreakdanceTestContextHook`: a public static `[TestClass]` whose `[GlobalTestInitialize]` stores each test's context in an `AsyncLocal` that `CurrentTestContext` reads, and whose `[GlobalTestCleanup]` clears it.
- `LogAndReturnMessageContentAsync`, an extension on the framework's context type, in its own file: `Assemblies_TestContextExtensions` in the context type's namespace (`Microsoft.VisualStudio.TestTools.UnitTesting`, `NUnit.Framework`, `Xunit`, `TUnit.Core`), per the extension rule in `CLAUDE.md`. Test files already import that namespace.

| Framework | `CurrentTestContext` returns | Read from | Log writes to |
|---|---|---|---|
| MSTest 3.10+ | `TestContext` | the generated hook's `AsyncLocal`; throws outside a test | `TestContext.WriteLine` |
| NUnit | `TestContext` | `TestContext.CurrentContext` | `TestContext.Out` (the instance has no write method) |
| xUnit v3 | `ITestContext` | `TestContext.Current` | `TestOutputHelper` |
| TUnit | `TestContext` | `TestContext.Current`; throws when null | `Output.WriteLine` |

The test project's code reads it by its bare name, from any class, whatever it derives from:

```csharp
[TestClass]
public class OrdersTests : AspNetCoreBreakdanceTestBase
{
    [TestMethod]
    public async Task GetOrder_ReturnsOk()
    {
        var response = await TestServer.CreateClient().GetAsync("/orders/1");
        await CurrentTestContext.LogAndReturnMessageContentAsync(response);
    }
}
```

### 3.1 What is generated when

| References | Generated | Status |
|---|---|---|
| Exactly one of MSTest 3.10+, NUnit, xUnit v3, TUnit | Accessor (and the MSTest hook) | Built and Verified |
| No supported framework, more than one, or xUnit v2 | Nothing | Built and Verified |
| `System.Net.Http` referenced and `Breakdance.Extensions.MSTest2` not | The logging extension as well | Built and Verified |

The extension is left out while `Breakdance.Extensions.MSTest2` is referenced because its `LogAndReturnMessageContentAsync` has the same signature: both would make every call ambiguous (CS0121).

Each framework is detected by the type the generated code uses, on a compilation of the references alone, so the output is regenerated only when a reference changes.

### 3.2 Why this shape

Each was tried and measured before it was chosen.

| Alternative | Result | Verified by |
|---|---|---|
| A generated `partial` class with a `TestContext` property | CS0260 unless the developer marks every test class `partial` | Prototype |
| A `TestContext` property of a wrapper type on `BreakdanceTestBase` | MSTest refuses to discover any test in the class ("MSTestAdapter failed to discover tests") | Prototype, MSTest 4 |
| A C# 14 extension property, or an extension method | A bare name does not bind to either (CS0103); `this.` is required | Prototype |
| The MSTest hook in a referenced library | Never called; MSTest only discovers it in the test assembly | Prototype |
| The hook without `[TestClass]` | `MSTEST0050`, and never called | Prototype |
| The hook `internal` | `MSTEST0002` and `MSTEST0050`; with them suppressed, no test is discovered | Prototype |

### 3.3 The name

The property's name must not collide with a type a framework's own `using`s bring into scope, or a bare read is ambiguous. Each candidate was compiled against each framework with its global and implicit usings:

| Name | MSTest | NUnit | xUnit v3 | TUnit |
|---|---|---|---|---|
| `Context` | ok | ok | ok | CS0229 (`TUnit.Core.Context`) |
| `TestContext` | CS0229 | CS0229 | CS0229 | CS0229 |
| `TestRun` | CS0229 | ok | ok | ok |
| `Test` | ok | ok | ok | CS0229 |
| `CurrentTest`, `CurrentContext`, `Current`, `ThisTest` | ok | ok | ok | ok |

`CurrentTestContext` was chosen because it says what it returns and matches `TestContext.Current` and NUnit's `TestContext.CurrentContext`.

## 4. Behavior

Framework-specific behavior is tested in `CloudNimble.Breakdance.Tests.MSTest`, `.NUnit`, `.XUnit` and `.TUnit`: one test project per framework, on Microsoft.Testing.Platform, for net11.0, net10.0 and net48. Each sets `UseBreakdanceBuildTransitive`, which imports `Breakdance.Assemblies`' `buildTransitive` props and targets and the generators from this repository, the way the package does. The NUnit, xUnit and TUnit projects remove the MSTest package and `[Parallelize]` attribute that `Directory.Build.props` gives every test project, because with two frameworks nothing would be generated.

What those projects cannot run is tested by `CurrentTestContext_InMSTest_FollowsEveryStageOfTheTestLifecycle` in `Tests.Analyzers`, which builds and runs a consumer project: VSTest (the solution's `dotnet test` runs in Microsoft.Testing.Platform mode), and `[Retry]`, whose deliberately failing first attempt MSTest 4.5 reports as a failed result.

| Behavior | Status | MSTest | NUnit | xUnit v3 | TUnit |
|---|---|---|---|---|---|
| The test body, after `await`, after `ConfigureAwait(false)`, inside `Task.Run`, on a new `Thread` | Verified | Each test's own context | Same | Same | Same |
| A helper class that derives from nothing | Verified | Reaches it by its bare name | Same | Same | Same |
| The logging extension, with and without content | Verified | Returns the content, or an empty string | Same | Same | Same |
| Setup and teardown | Verified | Constructor, `[TestInitialize]`, `[TestCleanup]` | `[SetUp]`, `[TearDown]` | Constructor | `[Before(Test)]`, `[After(Test)]` |
| Data-driven tests | Verified | `[DataRow]` sees its row | `[TestCase]` sees its case | `[Theory]` | `[Arguments]` sees its arguments |
| Two tests held at a barrier until both run | Verified | Each sees its own | Same | Same | Same |
| `[Timeout]` | Verified | The test's own context | | | |
| The same instance as a `TestContext` property MSTest populates | Verified | Yes | | | |
| A user's own `[GlobalTestInitialize]` | Verified | Still runs | | | |
| `[ClassInitialize]` | Verified | Throws: there is no current test | | | |
| VSTest on net48; each `[Retry]` attempt | Verified | `Tests.Analyzers` | | | |
| `[AssemblyInitialize]` | Verified (`CurrentTestContext_InAssemblyInitialize_Throws`) | Throws: there is no current test | | | |
| `[STATestMethod]` | Verified (`CurrentTestContext_OnAnStaThread_IsThisTest`, Windows only; STA threads are Windows-only) | The test's own context | | | |

## 5. Migrating from Breakdance.Extensions.MSTest2

- `BREAK7001` (analyzer) reports a class deriving from `BreakdanceMSTestBase`. Its code fix derives the class from `BreakdanceTestBase`, rewrites reads of the inherited `TestContext` anywhere in the project (bare, `this.`, `base.`; not assignments, `nameof` or other instances), removes usings of the legacy namespace from the files it touches, and adds `using CloudNimble.Breakdance.Assemblies;`. Verified: `BreakdanceMSTestBaseCodeFixProviderTests`.
- The package's `LogAndReturnMessageContentAsync` has a plain `[Obsolete]` (`CS0618`). Calls compile unchanged once the package is removed, because the generated method has the same signature.
- `dotnet breakdance upgrade` runs `dotnet format analyzers --diagnostics BREAK7001` (which applies code fixes to analyzer diagnostics but not to compiler-reported `[Obsolete]` ids, so BREAK7001 is an analyzer), then, in every project file under the solution's folder that references the package, removes it and adds `Breakdance.Assemblies` at the same version unless the project already references it. A reference in an imported file such as `Directory.Build.props` is not changed. Verified end to end on packed packages: `Upgrade_MovesTheCodeOffBreakdanceMSTestBase_SwapsThePackages_AndTheTestsStillPass`.

## 6. Limits

| Limit | Status |
|---|---|
| C# 10 or later for `global using static`; Breakdance requires C# 14 (`BREAK0400`) | Accepted; BREAK0400 reports older versions |
| MSTest before 3.10 and xUnit v2 get nothing | Accepted |
| A project that declares its own type named `CurrentTestContext` gets an ambiguity error | Accepted |
| In MSTest, a library the test project references cannot use the test project's `CurrentTestContext`, because each assembly generates its own and only the test assembly's hook runs | Accepted |
| Work started inside a test that outlives it keeps that test's context, because `AsyncLocal` flows into it | Accepted |

---

[Index](02-baseline-generation.md) · [Previous: Benchmarks](04-benchmarks.md) · [Next: Breakdance.Roslyn](06-roslyn-testing.md)

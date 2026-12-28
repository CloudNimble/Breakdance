# Spec: Public API report

Status: Built

Every capability is marked **Verified** (prototyped and run, or covered by an automated test that is named) or **Proposed**.

## 1. Problem

Breakdance's Public API report came from `ReadableTypeOutputFactory`, which reads an assembly with reflection. Reflection sees what the runtime sees, not what C# declared, and the writer had fallen behind the language. Run on a C# 15 library on 2026-12-04, it wrote:

| C# | Reflection wrote | Status |
|---|---|---|
| `int count = 3` | `params int count` | Fixed in both the compile-time report and the reflection writer |
| `params int[] values` | `int[] values` | Fixed in both |
| `Pick<T, TKey>(…) where T : class` | `Pick(…)` | Fixed in both |
| `List<T>` | ``List`1<T>`` | Fixed in both |
| `class C : IComparer` | `class CIComparer` | Fixed in both |
| `const int Answer = 42` | `static int Answer = 42` | Fixed in the compile-time report |
| `static class` | `sealed class` | Fixed in the compile-time report |
| `init` | `set` | Fixed in the compile-time report |
| `ref int`, `in int`, `scoped Span<int>` | `Int32&`, `Int32&`, `Span<int>` | Fixed in the compile-time report |
| `string?` | `string` | Fixed in the compile-time report |
| `operator +`, `operator +=` | missing | Fixed in the compile-time report |
| `extension<T>(List<T> list) { T First { get; } }` | `get_First(List<T> list)` | Fixed in the compile-time report |
| `union Pet(Cat, Dog)` | `struct PetIUnion` | Fixed in the compile-time report |
| `closed class Shape` | `abstract class Shape` | Fixed in the compile-time report |

The `params`, generics and base-list colon bugs were fixed in the reflection writer, which `PublicApiHelpers` and `PublicApiBaselineHelpers.GetReport` keep using for code that calls them. The rest needs the compiler's view of the assembly.

## 2. Design

`BreakdancePublicApiGenerator` writes the report at compile time with `PublicApiReportWriter`, from the marked reference's metadata, and emits it into a generated class:

```csharp
internal static class BreakdancePublicApiReports
{
    internal const string MyLib = @"------------------------------------------------------------
MyLib.dll
…";
}
```

- The generated `PublicApi_Current_MatchesBaseline` test (MSTest, NUnit, xUnit, and TUnit through `GetReport`) compares that constant with `Baselines/<tfm>/<name>.txt`.
- The baseline writer `BreakdanceBaselineGenerator` emits on `BreakdanceBaselines_PublicApi.Baselines_PublicApi` calls `PublicApiBaselineHelpers.WriteReport(projectPath, tfm, "MyLib.dll", BreakdancePublicApiReports.MyLib)`. The wrapper is `__BreakdanceGenerate_Baselines_PublicApi`.
- Nothing loads the assembly at run time.
- The reports are computed from `MetadataReferencesProvider` with a compilation of the references alone, so they are written again only when a reference or a marking changes, not on every edit.
- An assembly that is not a reference, such as one named by `[BreakdancePublicApi<T>]` on a type of the test project itself, gets BREAK3001 and a null constant; the generated test and writer throw, naming BREAK3001. Verified: `Build_WithTheAttributeOnATypeOfTheTestProject_ReportsBreak3001_AndTheGeneratedTestSaysWhy`.

## 3. Reading new language features on Roslyn 4.8

The analyzers build against Roslyn 4.8 so that they load in every compiler Breakdance supports (spec 07). Roslyn 4.8 knows C# 12; newer features are read from what the compiler writes into metadata:

| Feature | Status | Read from | Written as |
|---|---|---|---|
| C# 13 params collections | Built and Verified (`PublicApiReportWriterTests`, `ExpectedReports/CSharp15.txt`) | `[ParamCollection]` on the parameter; Roslyn 4.8 shows the `scoped` a span collection implies | `params ReadOnlySpan<int> values` |
| C# 14 extension blocks | Built and Verified (same) | The nested `<G>$` grouping type; each member's `[ExtensionMarker("<M>$…")]`; the marker's `<Extension>$` method holds the receiver. The compiler renames the block's type parameters to `$T0`; the implementation methods on the static class keep the source names, and are left out of the report. An implementation is matched by name, arity and parameter types (type parameters by position), so an overload or a classic extension method with the same name and parameter count stays | `extension<T>(List<T> list) where T : class { … }` |
| C# 14 compound assignment operators | Built and Verified (same) | Instance methods named `op_AdditionAssignment`, `op_CheckedSubtractionAssignment`, `op_IncrementAssignment` and the like | `operator +=`, `operator checked -=`, `operator ++` |
| C# 15 unions | Built and Verified (same) | `[Union]` on a struct; the case types are its public one-parameter constructors' parameters; `IUnion` is left out of the base list | `union Pet(Cat, Dog)` |
| C# 15 closed classes | Built and Verified (same) | `[IsClosedType]` | `closed class Shape` |

Verified: `Write_CSharp13To15Features_FromTheMetadataTheCompilerWrites` builds a net11.0 library with the SDK and compares the report with `ExpectedReports/CSharp15.txt`.

## 4. Format

```
------------------------------------------------------------
MyLib.dll
------------------------------------------------------------

public static class MyLib.Tools
{

	[return: System.Diagnostics.CodeAnalysis.NotNullIfNotNullAttribute("text")]
	public static string? Echo(string? text, [System.Runtime.CompilerServices.CallerMemberNameAttribute] string caller = "")

	[System.ObsoleteAttribute("Use Pick.")]
	public static void Old()

	public static T Pick<T, TKey>(System.Collections.Generic.IEnumerable<T> items, TKey key, int count = 3, string? label = null, MyLib.Size size = MyLib.Size.Large, params int[] values) where T : class, new() where TKey : notnull

	extension<T>(System.Collections.Generic.List<T> list) where T : class
	{

		public T First { get; }

	}

}
```

- Types in ordinal order of their full names; nested types as their own entries (`MyLib.Outer<T>.Inner`). Public, protected and protected internal types and members, in types that are visible too.
- Declarations: accessibility, `static`/`closed`/`abstract`/`sealed`, `readonly`/`ref` for structs, `record`, `union`, `enum` with a non-`int` underlying type, `delegate` with its signature; the base class unless `object`, then directly implemented interfaces in ordinal order; constraints.
- Members: fields, constructors, properties, events, methods, operators; within a kind by name, then by text; enum members by value. Each as Roslyn writes it: `const` values, `static readonly`, `required`, `init`, `ref`/`in`/`out`/`ref readonly`/`scoped`, default values (enum defaults qualified), `this` for extension methods, nullable annotations.
- Attributes on types and members, with their arguments, in ordinal order, on the lines above the declaration; members of extension blocks included. A method's or delegate's return-value attributes follow, as `[return: …]` lines. A parameter's attributes are written before it, inside the parameter list, as C# declares them, and the extension block's receiver is a parameter too. Left out, by an explicit list: those the compiler writes to encode a feature the report shows (`Nullable`, `CompilerGenerated`, `Extension`, `IsReadOnly`, `RequiredMember`, `ParamCollection`, `ExtensionMarker`, `IsClosedType`, state machine attributes and the like), `ParamArray`, `DefaultMember`, debugger and `SuppressMessage` attributes, and the `[Obsolete]` the compiler adds to constructors of types with required members. Contract attributes in `System.Runtime.CompilerServices`, such as `[OverloadResolutionPriority]` and `[InlineArray]`, are kept.
- Left out: accessors, compiler-generated members (names with `<` or `$`), static constructors, the parameterless constructors Roslyn synthesizes for structs and enums, and the record `IEquatable<T>` of itself.
- `\n` line endings; the header is the assembly's file name.

Verified: `Write_CSharp12Features_AsCSharpDeclarations` (`ExpectedReports/CSharp12.txt`), `Write_WithAFilter_WritesOnlyTheTypesItSelects_ByTheirMetadataNames`, `Write_WhenTheFilterSelectsNoPublicType_ReturnsAnEmptyString`, and the end-to-end `GeneratedPublicApiTest_*` tests, which build consumers for each framework, write the baseline, and check that the test passes on it and fails when it changes.

## 5. Limits

| Limit | Status |
|---|---|
| A `record struct` is written as `struct`: nothing in metadata marks it, unlike a record class's `<Clone>$` method | Open |
| Attributes on parameters and return values (`[NotNullWhen]`, `[CallerMemberName]`, `[EnumeratorCancellation]`) were not written | Done (2026-12-05), in this report only: a parameter's attributes come before it, as C# writes them, and a return value's are a `[return: …]` line above the member or delegate. The compiler's encodings (`in`, `scoped`, `ref readonly`, nullability, params collections) stay hidden. The reflection report is unchanged |
| A record's compiler-generated public members (`EqualityContract`, `PrintMembers`, `Deconstruct`, `==`) are listed; they are part of its API | Accepted |
| A union type written by hand as a class with `[Union]` is written as a class with the attribute, since only union declarations are structs | Accepted |
| The extension block and closed-class encodings are the compiler's, not the language's. If a compiler changes them, the report shows the raw generated types, and the C# 15 test fails. Spec 07 is the plan for reading them with Roslyn 5.12's API instead | Accepted; spec 07 is the fallback |
| Baselines written by the reflection report differ from this one and must be regenerated once | Done in this repository; the 10.0 release notes are not written yet |

---

[Index](02-baseline-generation.md) · [Previous: Roslyn-versioned analyzers](07-roslyn-versioned-analyzers.md)

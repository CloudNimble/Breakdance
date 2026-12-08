using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports Headless and Blazor Headless test classes that skip setup, configure the host too late, or assert a Server circuit
    /// on a WebAssembly test (BREAK5100–BREAK5105).
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceBlazorUsageAnalyzer : DiagnosticAnalyzer
    {

        #region Fields

        /// <summary>
        /// The <c>InteractiveMode.Auto</c> field name.
        /// </summary>
        private const string AutoModeName = "Auto";

        /// <summary>
        /// The short name of <c>BreakdanceTestBase</c>, which declares sync <c>TestSetup</c> and <c>TestTearDown</c>.
        /// </summary>
        private const string BreakdanceTestBaseName = "BreakdanceTestBase";

        /// <summary>
        /// MSTest's <c>[DoNotParallelize]</c>.
        /// </summary>
        private const string DoNotParallelizeAttributeTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.DoNotParallelizeAttribute";

        /// <summary>
        /// xUnit's <c>[Fact]</c>.
        /// </summary>
        private const string FactAttributeTypeName = "Xunit.FactAttribute";

        /// <summary>
        /// The <c>Mode</c> property on the Blazor Headless test base.
        /// </summary>
        private const string ModePropertyName = "Mode";

        /// <summary>
        /// MSTest's <c>[TestClass]</c>.
        /// </summary>
        private const string TestClassAttributeTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.TestClassAttribute";

        /// <summary>
        /// NUnit's <c>[Test]</c>.
        /// </summary>
        private const string TestAttributeTypeName = "NUnit.Framework.TestAttribute";

        /// <summary>
        /// MSTest's <c>[TestMethod]</c>.
        /// </summary>
        private const string TestMethodAttributeTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute";

        /// <summary>
        /// The sync setup method on <c>BreakdanceTestBase</c>.
        /// </summary>
        private const string TestSetupMethodName = "TestSetup";

        /// <summary>
        /// The async setup method Headless tests must call.
        /// </summary>
        private const string TestSetupAsyncMethodName = "TestSetupAsync";

        /// <summary>
        /// The sync teardown method on <c>BreakdanceTestBase</c>.
        /// </summary>
        private const string TestTearDownMethodName = "TestTearDown";

        /// <summary>
        /// The async teardown method Headless tests must call.
        /// </summary>
        private const string TestTearDownAsyncMethodName = "TestTearDownAsync";

        /// <summary>
        /// xUnit's <c>[Theory]</c>.
        /// </summary>
        private const string TheoryAttributeTypeName = "Xunit.TheoryAttribute";

        /// <summary>
        /// TUnit's <c>[Test]</c>.
        /// </summary>
        private const string TUnitTestAttributeTypeName = "TUnit.Core.TestAttribute";

        /// <summary>
        /// <c>UseClientAssembly</c> on the Blazor Headless test base.
        /// </summary>
        private const string UseClientAssemblyMethodName = "UseClientAssembly";

        /// <summary>
        /// <c>UseRootComponent</c> on the Blazor Headless test base.
        /// </summary>
        private const string UseRootComponentMethodName = "UseRootComponent";

        /// <summary>
        /// The <c>InteractiveMode.WebAssembly</c> field name.
        /// </summary>
        private const string WebAssemblyModeName = "WebAssembly";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
            BreakdanceDiagnostics.HeadlessCircuitOnWebAssembly,
            BreakdanceDiagnostics.HeadlessMissingAsyncSetup,
            BreakdanceDiagnostics.HeadlessMissingDoNotParallelize,
            BreakdanceDiagnostics.HeadlessModeConfiguredInTest,
            BreakdanceDiagnostics.HeadlessSyncSetup,
            BreakdanceDiagnostics.HeadlessWasmWithoutClient);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(static start =>
            {
                var aspNetHeadless = start.Compilation.GetTypeByMetadataName(BreakdanceNames.AspNetCoreHeadlessTestBaseTypeName);
                var blazorHeadless = start.Compilation.GetTypeByMetadataName(BreakdanceNames.BlazorHeadlessTestBaseTypeName);
                var blazorHeadlessGeneric = start.Compilation.GetTypeByMetadataName(BreakdanceNames.BlazorHeadlessTestBaseGenericTypeName);
                if (aspNetHeadless is null && blazorHeadless is null && blazorHeadlessGeneric is null)
                {
                    return;
                }

                var circuitAssertions = start.Compilation.GetTypeByMetadataName(BreakdanceNames.CircuitAssertionsTypeName);
                var interactiveMode = start.Compilation.GetTypeByMetadataName(BreakdanceNames.InteractiveModeTypeName);
                var doNotParallelize = start.Compilation.GetTypeByMetadataName(DoNotParallelizeAttributeTypeName);
                var testClass = start.Compilation.GetTypeByMetadataName(TestClassAttributeTypeName);
                var testMethod = start.Compilation.GetTypeByMetadataName(TestMethodAttributeTypeName);
                var nunitTest = start.Compilation.GetTypeByMetadataName(TestAttributeTypeName);
                var fact = start.Compilation.GetTypeByMetadataName(FactAttributeTypeName);
                var theory = start.Compilation.GetTypeByMetadataName(TheoryAttributeTypeName);
                var tunitTest = start.Compilation.GetTypeByMetadataName(TUnitTestAttributeTypeName);
                var states = new ConcurrentDictionary<INamedTypeSymbol, ClassState>(SymbolEqualityComparer.Default);

                start.RegisterSymbolAction(symbolContext =>
                {
                    if (symbolContext.Symbol is INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } type
                        && IsOrDerivesFrom(type, aspNetHeadless, blazorHeadless, blazorHeadlessGeneric))
                    {
                        states.GetOrAdd(type, static t => new ClassState(t));
                    }
                }, SymbolKind.NamedType);

                start.RegisterOperationAction(operationContext =>
                {
                    if (operationContext.ContainingSymbol.ContainingType is not { } containing
                        || !IsOrDerivesFrom(containing, aspNetHeadless, blazorHeadless, blazorHeadlessGeneric))
                    {
                        return;
                    }

                    var state = states.GetOrAdd(containing, static type => new ClassState(type));
                    var inTestMethod = operationContext.ContainingSymbol is IMethodSymbol method
                        && IsTestMethod(method, testMethod, nunitTest, fact, theory, tunitTest);
                    var isBlazorHeadless = IsOrDerivesFrom(state.Type, blazorHeadless, blazorHeadlessGeneric);
                    var containingName = operationContext.ContainingSymbol.Name;

                    switch (operationContext.Operation)
                    {
                        case IInvocationOperation invocation:
                            RecordInvocation(state, invocation, inTestMethod, isBlazorHeadless, circuitAssertions, interactiveMode, containingName);
                            break;
                        case ISimpleAssignmentOperation assignment when isBlazorHeadless:
                            RecordAssignment(state, assignment, inTestMethod, blazorHeadless, blazorHeadlessGeneric, interactiveMode, containingName);
                            break;
                    }
                }, OperationKind.Invocation, OperationKind.SimpleAssignment);

                start.RegisterCompilationEndAction(end =>
                {
                    foreach (var state in states.Values)
                    {
                        Report(end, state, states, doNotParallelize, testClass, testMethod, nunitTest, fact, theory, tunitTest, blazorHeadless, blazorHeadlessGeneric);
                    }
                });
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Determines whether <paramref name="symbol"/> has an attribute of <paramref name="attributeType"/>.
        /// </summary>
        private static bool HasAttribute(ISymbol symbol, INamedTypeSymbol? attributeType) =>
            attributeType is not null
            && symbol.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType));

        /// <summary>
        /// Determines whether <paramref name="type"/> or a source base, or the assembly, has <c>[DoNotParallelize]</c>.
        /// </summary>
        private static bool HasDoNotParallelize(INamedTypeSymbol type, INamedTypeSymbol doNotParallelize)
        {
            if (HasAttribute(type.ContainingAssembly, doNotParallelize))
            {
                return true;
            }

            for (var current = type; current is not null && current.Locations.Any(location => location.IsInSource); current = current.BaseType)
            {
                if (HasAttribute(current, doNotParallelize))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Determines whether <paramref name="type"/> is or derives from any of <paramref name="bases"/>.
        /// </summary>
        private static bool IsOrDerivesFrom(INamedTypeSymbol type, params INamedTypeSymbol?[] bases)
        {
            for (var current = type; current is not null; current = current.BaseType)
            {
                foreach (var candidate in bases)
                {
                    if (candidate is not null
                        && SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, candidate.OriginalDefinition))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Determines whether <paramref name="method"/> is a test method of a supported framework.
        /// </summary>
        private static bool IsTestMethod(
            IMethodSymbol method,
            INamedTypeSymbol? testMethod,
            INamedTypeSymbol? nunitTest,
            INamedTypeSymbol? fact,
            INamedTypeSymbol? theory,
            INamedTypeSymbol? tunitTest) =>
            HasAttribute(method, testMethod)
            || HasAttribute(method, nunitTest)
            || HasAttribute(method, fact)
            || HasAttribute(method, theory)
            || HasAttribute(method, tunitTest);

        /// <summary>
        /// Records a Mode assignment.
        /// </summary>
        private static void RecordAssignment(
            ClassState state,
            ISimpleAssignmentOperation assignment,
            bool inTestMethod,
            INamedTypeSymbol? blazorHeadless,
            INamedTypeSymbol? blazorHeadlessGeneric,
            INamedTypeSymbol? interactiveMode,
            string containingName)
        {
            if (assignment.Target is not IPropertyReferenceOperation { Property.Name: ModePropertyName } property
                || !IsOrDerivesFrom(property.Property.ContainingType, blazorHeadless, blazorHeadlessGeneric))
            {
                return;
            }

            ReadMode(assignment.Value, interactiveMode, state);
            if (inTestMethod)
            {
                state.ConfigInTests.Add((assignment.Syntax.GetLocation(), containingName, ModePropertyName));
            }
        }

        /// <summary>
        /// Records a Headless-relevant invocation.
        /// </summary>
        private static void RecordInvocation(
            ClassState state,
            IInvocationOperation invocation,
            bool inTestMethod,
            bool isBlazorHeadless,
            INamedTypeSymbol? circuitAssertions,
            INamedTypeSymbol? interactiveMode,
            string containingName)
        {
            var original = invocation.TargetMethod.OriginalDefinition;
            if (original.Name == TestSetupAsyncMethodName)
            {
                state.CallsTestSetupAsync = true;
            }
            else if (original.Name is TestSetupMethodName or TestTearDownMethodName
                && original.ContainingType.Name == BreakdanceTestBaseName)
            {
                var asyncName = original.Name == TestSetupMethodName ? TestSetupAsyncMethodName : TestTearDownAsyncMethodName;
                state.SyncCalls.Add((invocation.Syntax.GetLocation(), original.Name, asyncName));
            }
            else if (isBlazorHeadless && original.Name == UseClientAssemblyMethodName)
            {
                state.CallsUseClientAssembly = true;
                if (invocation.Arguments.Length > 0)
                {
                    ReadMode(invocation.Arguments[0].Value, interactiveMode, state);
                }

                if (inTestMethod)
                {
                    state.ConfigInTests.Add((invocation.Syntax.GetLocation(), containingName, UseClientAssemblyMethodName));
                }
            }
            else if (isBlazorHeadless && original.Name == UseRootComponentMethodName && inTestMethod)
            {
                state.ConfigInTests.Add((invocation.Syntax.GetLocation(), containingName, UseRootComponentMethodName));
            }
            else if (isBlazorHeadless
                && circuitAssertions is not null
                && SymbolEqualityComparer.Default.Equals(original.ContainingType, circuitAssertions))
            {
                state.CircuitCalls.Add(invocation.Syntax.GetLocation());
            }
        }

        /// <summary>
        /// Reads an <c>InteractiveMode</c> value into <paramref name="state"/>.
        /// </summary>
        private static void ReadMode(IOperation operation, INamedTypeSymbol? interactiveMode, ClassState state)
        {
            if (interactiveMode is null)
            {
                return;
            }

            if (operation is IFieldReferenceOperation { Field: { } field }
                && SymbolEqualityComparer.Default.Equals(field.ContainingType, interactiveMode))
            {
                if (field.Name == WebAssemblyModeName)
                {
                    state.ArmsWebAssembly = true;
                }
                else if (field.Name == AutoModeName)
                {
                    state.ArmsAuto = true;
                }

                return;
            }

            if (operation.ConstantValue is { HasValue: true, Value: int value })
            {
                if (value == 1)
                {
                    state.ArmsWebAssembly = true;
                }
                else if (value == 2)
                {
                    state.ArmsAuto = true;
                }
            }
        }

        /// <summary>
        /// Reports the diagnostics for one Headless class.
        /// </summary>
        private static void Report(
            CompilationAnalysisContext context,
            ClassState state,
            ConcurrentDictionary<INamedTypeSymbol, ClassState> states,
            INamedTypeSymbol? doNotParallelize,
            INamedTypeSymbol? testClass,
            INamedTypeSymbol? testMethod,
            INamedTypeSymbol? nunitTest,
            INamedTypeSymbol? fact,
            INamedTypeSymbol? theory,
            INamedTypeSymbol? tunitTest,
            INamedTypeSymbol? blazorHeadless,
            INamedTypeSymbol? blazorHeadlessGeneric)
        {
            var type = state.Type;
            var isMsTest = HasAttribute(type, testClass) || type.GetMembers().OfType<IMethodSymbol>().Any(member => HasAttribute(member, testMethod));
            var isTestClass = isMsTest
                || type.GetMembers().OfType<IMethodSymbol>().Any(member => IsTestMethod(member, testMethod, nunitTest, fact, theory, tunitTest));
            if (!isTestClass)
            {
                return;
            }

            var startsHost = false;
            var hasSyncSetup = false;
            var callsClient = false;
            var armsWebAssembly = false;
            var armsAuto = false;
            for (var current = type; current is not null && current.Locations.Any(location => location.IsInSource); current = current.BaseType)
            {
                if (!states.TryGetValue(current, out var inherited))
                {
                    continue;
                }

                startsHost |= inherited.CallsTestSetupAsync;
                hasSyncSetup |= inherited.SyncCalls.Count > 0;
                callsClient |= inherited.CallsUseClientAssembly;
                armsWebAssembly |= inherited.ArmsWebAssembly;
                armsAuto |= inherited.ArmsAuto;
            }

            var location = type.Locations.FirstOrDefault(candidate => candidate.IsInSource) ?? Location.None;
            if (startsHost && isMsTest && doNotParallelize is not null && !HasDoNotParallelize(type, doNotParallelize))
            {
                context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.HeadlessMissingDoNotParallelize, location, type.Name));
            }

            foreach (var (syncLocation, syncName, asyncName) in state.SyncCalls)
            {
                context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.HeadlessSyncSetup, syncLocation, type.Name, syncName, asyncName));
            }

            if (!startsHost && !hasSyncSetup)
            {
                context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.HeadlessMissingAsyncSetup, location, type.Name));
            }

            var isBlazorHeadless = IsOrDerivesFrom(type, blazorHeadless, blazorHeadlessGeneric);
            if (!isBlazorHeadless)
            {
                return;
            }

            foreach (var (configLocation, methodName, memberName) in state.ConfigInTests)
            {
                context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.HeadlessModeConfiguredInTest, configLocation, methodName, memberName));
            }

            if ((armsWebAssembly || armsAuto) && !callsClient)
            {
                var modeName = armsWebAssembly ? WebAssemblyModeName : AutoModeName;
                context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.HeadlessWasmWithoutClient, location, type.Name, modeName));
            }

            if (armsWebAssembly)
            {
                foreach (var circuitLocation in state.CircuitCalls)
                {
                    context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.HeadlessCircuitOnWebAssembly, circuitLocation, type.Name));
                }
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Mutable facts collected for one Headless class during the compilation.
        /// </summary>
        private sealed class ClassState
        {

            /// <summary>
            /// Creates a state for <paramref name="type"/>.
            /// </summary>
            public ClassState(INamedTypeSymbol type)
            {
                Type = type;
            }

            /// <summary>
            /// Whether the class assigns <c>InteractiveMode.Auto</c>.
            /// </summary>
            public bool ArmsAuto { get; set; }

            /// <summary>
            /// Whether the class assigns <c>InteractiveMode.WebAssembly</c>.
            /// </summary>
            public bool ArmsWebAssembly { get; set; }

            /// <summary>
            /// Locations of <c>Circuit</c> assertion invocations.
            /// </summary>
            public ConcurrentBag<Location> CircuitCalls { get; } = [];

            /// <summary>
            /// Whether the class calls <c>TestSetupAsync</c>.
            /// </summary>
            public bool CallsTestSetupAsync { get; set; }

            /// <summary>
            /// Whether the class calls <c>UseClientAssembly</c>.
            /// </summary>
            public bool CallsUseClientAssembly { get; set; }

            /// <summary>
            /// Host configuration that ran inside a test method.
            /// </summary>
            public ConcurrentBag<(Location Location, string MethodName, string MemberName)> ConfigInTests { get; } = [];

            /// <summary>
            /// Sync <c>TestSetup</c> / <c>TestTearDown</c> calls.
            /// </summary>
            public ConcurrentBag<(Location Location, string SyncName, string AsyncName)> SyncCalls { get; } = [];

            /// <summary>
            /// The class being analyzed.
            /// </summary>
            public INamedTypeSymbol Type { get; }

        }

        #endregion

    }

}

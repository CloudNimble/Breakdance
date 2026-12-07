using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports a Microsoft.Testing.Platform test project whose Main never registers Breakdance (BREAK2100).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Breakdance registers itself through the <c>TestingPlatformBuilderHook</c> item, which only runs when Main calls
    /// Microsoft.Testing.Platform's generated <c>SelfRegisteredExtensions.AddSelfRegisteredExtensions</c>. The entry point
    /// Microsoft.Testing.Platform writes does, and so does the one xUnit v3 writes, which passes the method as a delegate. A
    /// hand-written Main may not, and then <c>--breakdance-generate</c> is rejected as an unknown option.
    /// </para>
    /// <para>
    /// The analyzer looks for a call to, or a delegate made from, <c>AddSelfRegisteredExtensions</c> or
    /// <c>BreakdanceForMtp.AddExtensions</c> anywhere in the compilation, generated code included, because both entry points
    /// above are generated. The call to <c>BreakdanceForMtp.AddExtensions</c> inside <c>SelfRegisteredExtensions</c> itself
    /// does not count: it only runs when something calls <c>AddSelfRegisteredExtensions</c>.
    /// <c>GenerateTestingPlatformEntryPoint</c> is not a usable signal, because xUnit v3 sets it to <c>false</c> in every project.
    /// </para>
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceTestingPlatformEntryPointAnalyzer : DiagnosticAnalyzer
    {

        #region Fields

        /// <summary>
        /// The method Microsoft.Testing.Platform generates to run every <c>TestingPlatformBuilderHook</c>.
        /// </summary>
        private const string AddSelfRegisteredExtensionsMethodName = "AddSelfRegisteredExtensions";

        /// <summary>
        /// The class Microsoft.Testing.Platform generates <see cref="AddSelfRegisteredExtensionsMethodName"/> in.
        /// </summary>
        private const string SelfRegisteredExtensionsClassName = "SelfRegisteredExtensions";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(BreakdanceDiagnostics.MtpMainDoesNotRegisterBreakdance);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            // Both entry points that register Breakdance are generated, so generated code is analyzed; nothing is reported in it.
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze);
            context.EnableConcurrentExecution();

            context.RegisterCompilationStartAction(static start =>
            {
                var hook = start.Compilation.GetTypeByMetadataName(BreakdanceNames.MtpHookTypeName);
                if (hook is null || !BuildProperties.Read(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions).IsTestingPlatform)
                {
                    return;
                }

                var registered = 0;
                start.RegisterOperationAction(operationContext =>
                {
                    if (Volatile.Read(ref registered) == 0 && Registers(operationContext.Operation, operationContext.ContainingSymbol, hook))
                    {
                        Interlocked.Exchange(ref registered, 1);
                    }
                }, OperationKind.Invocation, OperationKind.MethodReference);

                start.RegisterCompilationEndAction(end =>
                {
                    if (Volatile.Read(ref registered) == 1)
                    {
                        return;
                    }

                    // Without an entry point the compiler already fails the build (CS5001), and there is no Main to point at.
                    var main = end.Compilation.GetEntryPoint(end.CancellationToken);
                    if (main is null)
                    {
                        return;
                    }

                    end.ReportDiagnostic(Diagnostic.Create(
                        BreakdanceDiagnostics.MtpMainDoesNotRegisterBreakdance,
                        main.Locations.FirstOrDefault(location => location.IsInSource),
                        main.ContainingType.ToDisplayString()));
                });
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Determines whether an operation calls, or makes a delegate from, a method that registers Breakdance.
        /// </summary>
        /// <param name="operation">An invocation or a method reference.</param>
        /// <param name="containingSymbol">The member the operation is in.</param>
        /// <param name="hook">The generated <c>BreakdanceForMtp</c> class.</param>
        /// <returns>
        /// <see langword="true"/> for <c>AddSelfRegisteredExtensions</c>, and for <c>BreakdanceForMtp.AddExtensions</c> outside
        /// <c>SelfRegisteredExtensions</c>; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool Registers(IOperation operation, ISymbol containingSymbol, INamedTypeSymbol hook)
        {
            var method = operation switch
            {
                IInvocationOperation invocation => invocation.TargetMethod,
                IMethodReferenceOperation reference => reference.Method,
                _ => null,
            };

            if (method is null)
            {
                return false;
            }

            if (method.Name == AddSelfRegisteredExtensionsMethodName && method.ContainingType?.Name == SelfRegisteredExtensionsClassName)
            {
                return true;
            }

            return method.Name == BreakdanceNames.MtpHookMethodName
                && SymbolEqualityComparer.Default.Equals(method.ContainingType, hook)
                && containingSymbol.ContainingType?.Name != SelfRegisteredExtensionsClassName;
        }

        #endregion

    }

}

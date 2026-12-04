using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// An analyzer that registers the same kinds of symbol actions as Breakdance's analyzers and does nothing in them.
    /// </summary>
    /// <remarks>
    /// Running it costs what the analyzer driver costs on its own: binding the compilation and calling back for every
    /// method and type. A Breakdance analyzer's own work is its time minus this one's.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class EmptyAnalyzer : DiagnosticAnalyzer
    {

        #region Fields

        private static readonly DiagnosticDescriptor Descriptor = new("BENCH0001", "Never reported", "Never reported", "Benchmarks", DiagnosticSeverity.Hidden, isEnabledByDefault: true);

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptor];

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(static _ => { }, SymbolKind.Method, SymbolKind.NamedType);
        }

        #endregion

    }

}

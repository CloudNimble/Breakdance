using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Runs a code fix the way Visual Studio's Fix All does, and one fix at a time for the same scope.
    /// </summary>
    public static class FixAllTestHarness
    {

        #region Public Methods

        /// <summary>
        /// Applies <paramref name="provider"/> to each of its diagnostics in <paramref name="scope"/>, one at a time.
        /// </summary>
        /// <param name="trigger">The document the lightbulb was opened on.</param>
        /// <param name="provider">The code fix.</param>
        /// <param name="scope">The documents whose diagnostics are fixed.</param>
        /// <param name="analyzers">The analyzers that report <paramref name="provider"/>'s ids.</param>
        /// <returns>The solution after every fixable diagnostic in the scope has been fixed.</returns>
        public static async Task<Solution> ApplyFixesOneAtATime(
            Document trigger,
            CodeFixProvider provider,
            FixAllScope scope,
            params DiagnosticAnalyzer[] analyzers)
        {
            var solution = trigger.Project.Solution;
            var skipped = new HashSet<string>();
            for (var attempt = 0; attempt < 100; attempt++)
            {
                var pending = await PendingAsync(solution, trigger.Id, scope, provider, analyzers, skipped).ConfigureAwait(false);
                if (pending is null)
                {
                    return solution;
                }

                var (document, diagnostic) = pending.Value;
                var actions = await ActionsAsync(document, diagnostic, provider).ConfigureAwait(false);
                if (actions.Count == 0)
                {
                    skipped.Add(Key(document, diagnostic));
                    continue;
                }

                solution = await ApplyAsync(actions[0], solution).ConfigureAwait(false);
            }

            throw new InvalidOperationException(provider.GetType().Name + " left a diagnostic in place after fixing it.");
        }

        /// <summary>
        /// Runs <paramref name="provider"/>'s Fix All on <paramref name="scope"/>, starting from the first fixable diagnostic
        /// in <paramref name="trigger"/>.
        /// </summary>
        /// <param name="trigger">The document the lightbulb was opened on.</param>
        /// <param name="provider">The code fix.</param>
        /// <param name="scope">The Fix All scope.</param>
        /// <param name="analyzers">The analyzers that report <paramref name="provider"/>'s ids. Compiler diagnostics are also read, so a compiler-reported id needs none.</param>
        /// <returns>The solution after Fix All.</returns>
        /// <exception cref="InvalidOperationException">The provider has no Fix All, or Fix All returns no action.</exception>
        public static async Task<Solution> FixAll(
            Document trigger,
            CodeFixProvider provider,
            FixAllScope scope,
            params DiagnosticAnalyzer[] analyzers)
        {
            var fixAll = provider.GetFixAllProvider();
            if (fixAll is null)
            {
                throw new InvalidOperationException(provider.GetType().Name + " does not support Fix All.");
            }

            var skipped = new HashSet<string>();
            (Document Document, Diagnostic Diagnostic, CodeAction Action) chosen;
            while (true)
            {
                var pending = await PendingAsync(trigger.Project.Solution, trigger.Id, FixAllScope.Document, provider, analyzers, skipped).ConfigureAwait(false);
                if (pending is null)
                {
                    throw new InvalidOperationException(provider.GetType().Name + " has no fixable diagnostic in the trigger document.");
                }

                var (document, diagnostic) = pending.Value;
                var action = (await ActionsAsync(document, diagnostic, provider).ConfigureAwait(false)).FirstOrDefault();
                if (action is null)
                {
                    skipped.Add(Key(document, diagnostic));
                    continue;
                }

                chosen = (document, diagnostic, action);
                break;
            }

            var (chosenDocument, _, chosenAction) = chosen;

            var context = new FixAllContext(
                chosenDocument,
                provider,
                scope,
                chosenAction.EquivalenceKey,
                provider.FixableDiagnosticIds,
                new IdeFixAllDiagnosticProvider(analyzers),
                CancellationToken.None);
            var fixAllAction = await fixAll.GetFixAsync(context).ConfigureAwait(false);
            if (fixAllAction is null)
            {
                throw new InvalidOperationException(provider.GetType().Name + " Fix All returned no action for " + scope + ".");
            }

            return await ApplyAsync(fixAllAction, chosenDocument.Project.Solution).ConfigureAwait(false);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Asks <paramref name="provider"/> for its actions on <paramref name="diagnostic"/>.
        /// </summary>
        /// <param name="document">The document that contains the diagnostic.</param>
        /// <param name="diagnostic">The diagnostic.</param>
        /// <param name="provider">The code fix.</param>
        /// <returns>The registered actions.</returns>
        private static async Task<List<CodeAction>> ActionsAsync(Document document, Diagnostic diagnostic, CodeFixProvider provider)
        {
            var actions = new List<CodeAction>();
            var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
            await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);
            return actions;
        }

        /// <summary>
        /// Applies <paramref name="action"/> to <paramref name="solution"/>.
        /// </summary>
        /// <param name="action">The code action.</param>
        /// <param name="solution">The solution the action starts from.</param>
        /// <returns>The changed solution, or <paramref name="solution"/> when the action has no solution edit.</returns>
        private static async Task<Solution> ApplyAsync(CodeAction action, Solution solution)
        {
            await ChangedSolutionAsync(action).ConfigureAwait(false);
            var operations = await action.GetOperationsAsync(CancellationToken.None).ConfigureAwait(false);
            return operations.OfType<ApplyChangesOperation>().SingleOrDefault()?.ChangedSolution ?? solution;
        }

        /// <summary>
        /// Calls <c>GetChangedSolutionAsync</c> when <paramref name="action"/> declares that method.
        /// </summary>
        /// <param name="action">The code action.</param>
        /// <remarks>
        /// Visual Studio's Fix All calls this method. The base implementation throws <see cref="NotSupportedException"/>
        /// naming the action when the action did not override it.
        /// </remarks>
        private static async Task ChangedSolutionAsync(CodeAction action)
        {
            var method = action.GetType().GetMethod(
                "GetChangedSolutionAsync",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null,
                [typeof(CancellationToken)],
                null);
            if (method is null)
            {
                return;
            }

            var task = (Task)method.Invoke(action, [CancellationToken.None])!;
            await task.ConfigureAwait(false);
            if (task.GetType().GetProperty(nameof(Task<Solution>.Result))!.GetValue(task) is not Solution)
            {
                throw new InvalidOperationException(action.GetType().FullName + " GetChangedSolutionAsync returned no solution.");
            }
        }

        /// <summary>
        /// A stable identity for a diagnostic that survived a pass with no code action.
        /// </summary>
        /// <param name="document">The document that contains the diagnostic.</param>
        /// <param name="diagnostic">The diagnostic.</param>
        /// <returns>The identity.</returns>
        private static string Key(Document document, Diagnostic diagnostic) =>
            document.Id + ":" + diagnostic.Id + ":" + diagnostic.Location.SourceSpan.Start;

        /// <summary>
        /// The next diagnostic in <paramref name="scope"/> that <paramref name="provider"/> can fix.
        /// </summary>
        /// <param name="solution">The solution to read.</param>
        /// <param name="triggerId">The document Fix All was started from.</param>
        /// <param name="scope">The documents to search.</param>
        /// <param name="provider">The code fix.</param>
        /// <param name="analyzers">The analyzers that report the provider's ids.</param>
        /// <param name="skipped">Diagnostics that offer no code action.</param>
        /// <returns>The document and diagnostic, or <see langword="null"/> when none remain.</returns>
        private static async Task<(Document Document, Diagnostic Diagnostic)?> PendingAsync(
            Solution solution,
            DocumentId triggerId,
            FixAllScope scope,
            CodeFixProvider provider,
            DiagnosticAnalyzer[] analyzers,
            HashSet<string> skipped)
        {
            var trigger = solution.GetDocument(triggerId);
            if (trigger is null)
            {
                return null;
            }

            var projects = scope == FixAllScope.Solution ? solution.Projects : [trigger.Project];
            foreach (var project in projects)
            {
                var compilation = await project.GetCompilationAsync().ConfigureAwait(false);
                if (compilation is null)
                {
                    continue;
                }

                IEnumerable<Diagnostic> analyzerDiagnostics = [];
                if (analyzers is { Length: > 0 })
                {
                    analyzerDiagnostics = await compilation.WithAnalyzers(analyzers.ToImmutableArray(), project.AnalyzerOptions)
                        .GetAnalyzerDiagnosticsAsync()
                        .ConfigureAwait(false);
                }

                var diagnostics = compilation.GetDiagnostics()
                    .Concat(analyzerDiagnostics)
                    .Where(diagnostic => provider.FixableDiagnosticIds.Contains(diagnostic.Id))
                    .OrderBy(diagnostic => diagnostic.Location.SourceTree?.FilePath)
                    .ThenBy(diagnostic => diagnostic.Location.SourceSpan.Start);
                foreach (var diagnostic in diagnostics)
                {
                    var document = diagnostic.Location.SourceTree is { } tree ? project.GetDocument(tree) : null;
                    if (document is null)
                    {
                        continue;
                    }

                    if (scope == FixAllScope.Document && document.Id != triggerId)
                    {
                        continue;
                    }

                    if (scope == FixAllScope.Project && document.Project.Id != trigger.Project.Id)
                    {
                        continue;
                    }

                    if (skipped.Contains(Key(document, diagnostic)))
                    {
                        continue;
                    }

                    return (document, diagnostic);
                }
            }

            return null;
        }

        #endregion

    }

}

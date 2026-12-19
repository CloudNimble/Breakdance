using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.CodeAnalysis.Simplification;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Applies every Breakdance code fix to a solution, at solution scope, and writes each file once. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// The solution is restored first, including one that has never been restored, and then loaded with
    /// <see cref="MSBuildWorkspace"/>. A multi-targeted project is one workspace project per target framework and one file on
    /// disk; each file is written once, and two edits of the same file that disagree fail the upgrade. The language-version
    /// fix changes parse options, which the workspace does not write, so this host writes <c>LangVersion</c>.
    /// </remarks>
    internal static class CodeFixUpgrader
    {

        #region Public Methods

        /// <summary>
        /// Asynchronously restores <paramref name="solutionPath"/>, applies every Breakdance code fix at solution scope, and
        /// writes the result.
        /// </summary>
        /// <param name="solutionPath">The path of the solution file.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces <see langword="true"/> when a file changed; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The solution could not be restored or loaded, or a code fix produced two different edits of one file. This exception
        /// is stored into the returned task.
        /// </exception>
        public static async Task<bool> ApplyAsync(string solutionPath, CancellationToken cancellationToken = default)
        {
            // The workspace loads projects in this process. A reused MSBuild node would keep the solution folder open.
            Environment.SetEnvironmentVariable("MSBUILDDISABLENODEREUSE", "1");
            Environment.SetEnvironmentVariable("DOTNET_CLI_USE_MSBUILD_SERVER", "false");

            var folder = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
            await DotNetCommand.RunAsync(folder, cancellationToken, "restore", solutionPath).ConfigureAwait(false);

            var analyzers = CreateAnalyzers();
            var providers = CreateProviders();
            var changed = false;
            var workspace = await OpenAsync(solutionPath, cancellationToken).ConfigureAwait(false);
            try
            {
                var diagnostics = new BreakdanceFixAllDiagnosticProvider(analyzers);
                foreach (var provider in providers)
                {
                    if (!await ApplyProviderAsync(workspace, provider, diagnostics, cancellationToken).ConfigureAwait(false))
                    {
                        continue;
                    }

                    changed = true;
                    workspace.Dispose();
                    workspace = await OpenAsync(solutionPath, cancellationToken).ConfigureAwait(false);
                    diagnostics = new BreakdanceFixAllDiagnosticProvider(analyzers);
                }
            }
            finally
            {
                workspace.Dispose();
            }

            return changed;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Applies <paramref name="provider"/> once, at solution scope, and writes what it changed.
        /// </summary>
        /// <param name="workspace">The loaded solution.</param>
        /// <param name="provider">The code fix.</param>
        /// <param name="diagnostics">Diagnostics for that solution.</param>
        /// <param name="cancellationToken">A token that cancels the fix.</param>
        /// <returns><see langword="true"/> when a file changed.</returns>
        private static async Task<bool> ApplyProviderAsync(
            MSBuildWorkspace workspace,
            CodeFixProvider provider,
            BreakdanceFixAllDiagnosticProvider diagnostics,
            CancellationToken cancellationToken)
        {
            var solution = workspace.CurrentSolution;
            Document trigger = null;
            CodeAction action = null;
            foreach (var project in solution.Projects)
            {
                foreach (var diagnostic in await diagnostics.GetAllDiagnosticsAsync(project, cancellationToken).ConfigureAwait(false))
                {
                    if (!provider.FixableDiagnosticIds.Contains(diagnostic.Id) || project.GetDocument(diagnostic.Location.SourceTree) is not { } document
                        || IsBuildOutput(document.FilePath))
                    {
                        continue;
                    }

                    var actions = new List<CodeAction>();
                    await provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (found, _) => actions.Add(found), cancellationToken)).ConfigureAwait(false);
                    if (actions.Count == 0)
                    {
                        continue;
                    }

                    trigger = document;
                    action = actions[0];
                    break;
                }

                if (trigger is not null)
                {
                    break;
                }
            }

            if (trigger is null)
            {
                return false;
            }

            var fixAll = provider.GetFixAllProvider();
            if (fixAll is null)
            {
                throw new InvalidOperationException(provider.GetType().Name + " does not support Fix All.");
            }

            var context = new FixAllContext(trigger, provider, FixAllScope.Solution, action.EquivalenceKey, provider.FixableDiagnosticIds, diagnostics, cancellationToken);
            var fix = await fixAll.GetFixAsync(context).ConfigureAwait(false);
            if (fix is null)
            {
                throw new InvalidOperationException(provider.GetType().Name + " Fix All returned no action.");
            }

            var operations = await fix.GetOperationsAsync(cancellationToken).ConfigureAwait(false);
            var changedSolution = solution;
            var changedProjectFile = false;
            foreach (var operation in operations)
            {
                if (operation is ApplyChangesOperation apply)
                {
                    changedSolution = apply.ChangedSolution;
                }
                else
                {
                    operation.Apply(workspace, cancellationToken);
                    changedProjectFile = true;
                }
            }

            var wroteDocuments = await WriteDocumentsAsync(solution, changedSolution, cancellationToken).ConfigureAwait(false);
            var wroteLanguage = WriteLanguageVersions(solution, changedSolution);
            return wroteDocuments || wroteLanguage || changedProjectFile;
        }

        /// <summary>
        /// The Breakdance analyzers, one instance each.
        /// </summary>
        /// <returns>The analyzers.</returns>
        private static ImmutableArray<DiagnosticAnalyzer> CreateAnalyzers() =>
            Types().Where(type => typeof(DiagnosticAnalyzer).IsAssignableFrom(type))
                .Select(type => (DiagnosticAnalyzer)Activator.CreateInstance(type))
                .ToImmutableArray();

        /// <summary>
        /// The Breakdance code fixes. A fix that moves code off a package runs first, then the two <c>TestContext</c> fixes,
        /// then the rest by type name.
        /// </summary>
        /// <returns>The code fixes.</returns>
        private static IReadOnlyList<CodeFixProvider> CreateProviders() =>
            Types().Where(type => typeof(CodeFixProvider).IsAssignableFrom(type))
                .Select(type => (CodeFixProvider)Activator.CreateInstance(type))
                .OrderBy(Rank)
                .ThenBy(provider => provider.GetType().Name, StringComparer.Ordinal)
                .ToList();

        /// <summary>
        /// Whether <paramref name="path"/> is under a build output folder.
        /// </summary>
        /// <param name="path">A document path, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> for a path under <c>bin</c> or <c>obj</c>.</returns>
        private static bool IsBuildOutput(string path) =>
            path is not null && path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(segment => segment.Equals("bin", StringComparison.OrdinalIgnoreCase) || segment.Equals("obj", StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Loads <paramref name="solutionPath"/>.
        /// </summary>
        /// <param name="solutionPath">The path of the solution file.</param>
        /// <param name="cancellationToken">A token that cancels the load.</param>
        /// <returns>The workspace. The caller disposes it.</returns>
        private static async Task<MSBuildWorkspace> OpenAsync(string solutionPath, CancellationToken cancellationToken)
        {
            var failures = new List<string>();
            var workspace = MSBuildWorkspace.Create();
            workspace.RegisterWorkspaceFailedHandler(args =>
            {
                if (args.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
                {
                    failures.Add(args.Diagnostic.Message);
                }
            });

            await workspace.OpenSolutionAsync(solutionPath, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!workspace.CurrentSolution.Projects.Any())
            {
                workspace.Dispose();
                var detail = failures.Count == 0 ? "The solution has no projects." : string.Join(Environment.NewLine, failures);
                throw new InvalidOperationException("Breakdance could not load the solution." + Environment.NewLine + detail);
            }

            return workspace;
        }

        /// <summary>
        /// Sorts the fixes that later fixes depend on ahead of the others.
        /// </summary>
        /// <param name="provider">The code fix.</param>
        /// <returns>0 for the package move, then the property, then the instance access, then everything else.</returns>
        private static int Rank(CodeFixProvider provider)
        {
            var ids = provider.FixableDiagnosticIds;
            if (ids.Contains("BREAK7001"))
            {
                return 0;
            }

            if (ids.Contains("BREAK5400"))
            {
                return 1;
            }

            if (ids.Contains("BREAK5401"))
            {
                return 2;
            }

            return 3;
        }

        /// <summary>
        /// The concrete analyzer and code-fix types.
        /// </summary>
        /// <returns>The types.</returns>
        private static IEnumerable<Type> Types()
        {
            Type[] types;
            try
            {
                types = typeof(BreakdanceLanguageVersionAnalyzer).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                throw new InvalidOperationException("Could not load the Breakdance code fixes.", exception);
            }

            return types.Where(type => type.IsClass && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) is not null);
        }

        /// <summary>
        /// Writes each changed source file once.
        /// </summary>
        /// <param name="before">The solution before the fix.</param>
        /// <param name="after">The solution the fix returned.</param>
        /// <param name="cancellationToken">A token that cancels the write.</param>
        /// <returns><see langword="true"/> when a file was written.</returns>
        private static async Task<bool> WriteDocumentsAsync(Solution before, Solution after, CancellationToken cancellationToken)
        {
            var written = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var project in after.Projects)
            {
                foreach (var documentId in project.DocumentIds)
                {
                    var original = before.GetDocument(documentId);
                    var updated = after.GetDocument(documentId);
                    if (original is null || updated is null || IsBuildOutput(updated.FilePath) || string.IsNullOrWhiteSpace(updated.FilePath))
                    {
                        continue;
                    }

                    var reduced = await Simplifier.ReduceAsync(updated, cancellationToken: cancellationToken).ConfigureAwait(false);
                    var updatedText = await reduced.GetTextAsync(cancellationToken).ConfigureAwait(false);
                    var originalText = await original.GetTextAsync(cancellationToken).ConfigureAwait(false);
                    if (originalText.ContentEquals(updatedText))
                    {
                        continue;
                    }

                    var text = updatedText.ToString();
                    if (written.TryGetValue(updated.FilePath, out var existing))
                    {
                        if (!string.Equals(existing, text, StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException("A code fix produced two different edits for " + updated.FilePath + ".");
                        }

                        continue;
                    }

                    written.Add(updated.FilePath, text);
                    var encoding = updatedText.Encoding ?? new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
                    File.WriteAllText(updated.FilePath, text, encoding);
                }
            }

            return written.Count > 0;
        }

        /// <summary>
        /// Writes <c>LangVersion</c> for each project whose parse options the fix raised to Breakdance's minimum, once per project file.
        /// </summary>
        /// <param name="before">The solution before the fix.</param>
        /// <param name="after">The solution the fix returned.</param>
        /// <returns><see langword="true"/> when a project file was written.</returns>
        private static bool WriteLanguageVersions(Solution before, Solution after)
        {
            var changed = false;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var project in after.Projects)
            {
                if (project.FilePath is null || !seen.Add(project.FilePath)
                    || project.ParseOptions is not CSharpParseOptions options
                    || options.LanguageVersion < BreakdanceLanguageVersionAnalyzer.Minimum)
                {
                    continue;
                }

                if (before.GetProject(project.Id)?.ParseOptions is CSharpParseOptions previous
                    && previous.LanguageVersion >= BreakdanceLanguageVersionAnalyzer.Minimum)
                {
                    continue;
                }

                var text = MSBuildText.ReadFile(project.FilePath, out var hasByteOrderMark);
                if (!MSBuildText.TrySetLangVersion(text, BreakdanceLanguageVersionAnalyzer.MinimumLanguageVersion.ToString(), out var updated))
                {
                    continue;
                }

                MSBuildText.WriteFile(project.FilePath, updated, hasByteOrderMark);
                changed = true;
            }

            return changed;
        }

        #endregion

    }

}

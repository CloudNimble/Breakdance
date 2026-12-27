using CloudNimble.Breakdance.AspNetCore.Headless;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Blazor.Headless;
using CloudNimble.Breakdance.Tests.Blazor.Headless.Components;
using FluentAssertions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// Compares the files a Blazor app requests while it starts in one render mode with a baseline of those files.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The baseline holds one line per distinct request: its method, its path and its status. It leaves out everything that
    /// differs between runs and builds: durations, the loopback port, query strings, how often and in what order a file was
    /// requested, and the fingerprint the build puts in a file's name (<c>dotnet.native.x4ni8ean3v.wasm</c>). A missing
    /// runtime file, a request that starts failing, and a file that should not be requested all show up as a changed line.
    /// </para>
    /// <para>
    /// Debug-only files (hot reload and symbols) are left out as well, so one baseline serves Debug and Release builds.
    /// </para>
    /// </remarks>
    public abstract class StartupNetworkTestBase : BlazorHeadlessBreakdanceTestBase<WasmApp>
    {

        #region Fields

        /// <summary>
        /// The target framework folder the baselines are stored under. The Headless packages target only this framework.
        /// </summary>
        private const string TargetFramework = "net11.0";

        /// <summary>
        /// Matches requests only a Debug build makes.
        /// </summary>
        private static readonly Regex DebugOnly = new(@"hot-?reload|\.pdb$|/_framework/aspnetcore-browser-refresh\.js$|/_vs/", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Matches the fingerprint the build inserts before a file's extension: ten lowercase characters for static web
        /// assets, and a shorter content hash for the resource collection script.
        /// </summary>
        private static readonly Regex Fingerprint = new(
            @"\.[a-z0-9]{10}(?=\.(?:wasm|js|mjs|dat|json|css|dll|map|br|gz)$)|(?<=/resource-collection)\.[A-Za-z0-9_-]+(?=\.js$)",
            RegexOptions.Compiled);

        /// <summary>
        /// How many pumps pass between two looks at the network log.
        /// </summary>
        private const int PumpsPerRound = 10;

        /// <summary>
        /// How many looks in a row must show the same files before the page counts as done requesting.
        /// </summary>
        private const int QuietRounds = 5;

        /// <summary>
        /// The most looks to take before giving up.
        /// </summary>
        private const int MaxRounds = 150;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the baseline's file name without its extension, such as <c>StartupNetwork_WebAssembly</c>.
        /// </summary>
        protected abstract string BaselineName { get; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="StartupNetworkTestBase"/> class for one render mode.
        /// </summary>
        /// <param name="mode">The render mode the app starts in.</param>
        protected StartupNetworkTestBase(InteractiveMode mode)
        {
            UseClientAssembly<Client._Imports>(mode);
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Turns a network log into the sorted, distinct request lines the baseline holds.
        /// </summary>
        /// <param name="log">The network log.</param>
        /// <returns>One line per distinct request, as <c>METHOD /path status</c>, in ordinal order.</returns>
        public static IReadOnlyList<string> Describe(IEnumerable<BrowserNetworkEntry> log) =>
            [.. log
                .Select(entry => (entry.Method, Path: Fingerprint.Replace(new Uri(entry.Url).AbsolutePath, string.Empty), Status: ((int?)entry.StatusCode)?.ToString() ?? entry.Error ?? "no response"))
                .Where(request => !DebugOnly.IsMatch(request.Path))
                .Select(request => $"{request.Method} {request.Path} {request.Status}")
                .Distinct(StringComparer.Ordinal)
                .OrderBy(line => line, StringComparer.Ordinal)];

        #endregion

        #region Protected Methods

        /// <summary>
        /// Asynchronously pumps the page until it stops requesting new files, then describes what it requested.
        /// </summary>
        /// <returns>A task object that, when awaited, produces the request lines.</returns>
        /// <exception cref="InvalidOperationException">
        /// The page was still requesting new files after <see cref="MaxRounds"/> looks.
        /// </exception>
        protected async Task<IReadOnlyList<string>> ReadStartupNetworkAsync()
        {
            await WaitForStartupNetworkAsync();

            IReadOnlyList<string> last = [];
            var quiet = 0;
            for (var round = 0; round < MaxRounds; round++)
            {
                await PumpAsync(PumpsPerRound);
                var current = Describe(await ReadNetworkAsync());
                quiet = current.SequenceEqual(last, StringComparer.Ordinal) ? quiet + 1 : 0;
                last = current;
                if (quiet == QuietRounds)
                {
                    return current;
                }
            }

            throw new InvalidOperationException($"The page was still requesting new files after {MaxRounds * PumpsPerRound} pumps.");
        }

        /// <summary>
        /// Asynchronously checks that the page requested exactly the baseline's files, each with the baseline's status.
        /// </summary>
        /// <returns>A task that represents the asynchronous check.</returns>
        /// <remarks>
        /// The page is pumped until every baseline line has been seen, so a slow download is waited for, not reported as
        /// missing. The lines are compared as sets, and the failure message lists what is missing and what is unexpected.
        /// </remarks>
        protected async Task StartupNetworkShouldMatchBaselineAsync()
        {
            var path = Path.Combine(AppContext.BaseDirectory, PublicApiBaselineHelpers.BaselinesFolderName, TargetFramework, $"{BaselineName}.txt");
            var baseline = File.ReadAllLines(path).Where(line => !string.IsNullOrWhiteSpace(line)).ToList();

            IReadOnlyList<string> actual = [];
            for (var round = 0; round < MaxRounds; round++)
            {
                actual = Describe(await ReadNetworkAsync());
                if (!baseline.Except(actual, StringComparer.Ordinal).Any())
                {
                    break;
                }

                await PumpAsync(PumpsPerRound);
            }

            // Anything the page requests late would be unexpected, so the log is read once more after it has settled.
            actual = await ReadStartupNetworkAsync();

            var missing = baseline.Except(actual, StringComparer.Ordinal).ToList();
            var unexpected = actual.Except(baseline, StringComparer.Ordinal).ToList();
            (missing.Count + unexpected.Count).Should().Be(0,
                $"the startup requests should match {BaselineName}.txt; regenerate baselines with 'dotnet breakdance generate' if the change is intended.{Environment.NewLine}" +
                $"Missing:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", missing)}{Environment.NewLine}" +
                $"Unexpected:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", unexpected)}");
        }

        /// <summary>
        /// Asynchronously waits until this render mode has requested every startup file it is going to request.
        /// </summary>
        /// <returns>A task that completes when the startup requests can be recorded.</returns>
        /// <remarks>
        /// Server and WebAssembly are done once the page is interactive. Auto downloads WebAssembly in the background after
        /// the Server circuit opens, and a quiet network log can land in the gap before that download starts.
        /// </remarks>
        protected virtual Task WaitForStartupNetworkAsync() => Task.CompletedTask;

        /// <summary>
        /// Asynchronously starts the app, writes the files it requested to the baseline, and stops the app.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        /// <param name="tfm">The target framework being generated.</param>
        /// <returns>A task that represents the asynchronous write.</returns>
        protected async Task WriteStartupNetworkBaselineAsync(string projectPath, string tfm)
        {
            await TestSetupAsync();
            var lines = await ReadStartupNetworkAsync();
            var path = Path.Combine(projectPath, PublicApiBaselineHelpers.BaselinesFolderName, tfm, $"{BaselineName}.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, string.Join("\n", lines) + "\n");
        }

        #endregion

    }

}

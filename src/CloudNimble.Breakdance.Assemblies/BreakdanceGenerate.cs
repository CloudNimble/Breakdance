using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// The shared gate that generated wrapper tests use to run only when baseline generation is requested.
    /// </summary>
    /// <example>
    /// <code>
    /// if (BreakdanceGenerate.IsRequested)
    /// {
    ///     await WriteBaselineAsync();
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// <para>
    /// Microsoft.Testing.Platform passes <see cref="Argument"/> on the test application's command line.
    /// VSTest's testhost does not see that argument, so the build integration sets <see cref="EnvironmentVariable"/> instead.
    /// Test Explorer's Microsoft.Testing.Platform adapter passes <c>--filter-uid</c> with the selected test's fully
    /// qualified name. A single UID that contains <see cref="MethodPrefix"/> is a generate request; two or more UIDs are not.
    /// </para>
    /// <para>
    /// Wrapper tests also stamp <see cref="Category"/> so a default test filter can leave them out of ordinary runs.
    /// </para>
    /// </remarks>
    public static class BreakdanceGenerate
    {

        #region Fields

        /// <summary>
        /// The command-line argument that requests baseline generation.
        /// </summary>
        public const string Argument = "--breakdance-generate";

        /// <summary>
        /// The test category, trait, and NUnit/TUnit category stamped on generated wrapper tests.
        /// </summary>
        public const string Category = "Breakdance.Generate";

        /// <summary>
        /// The environment variable that requests baseline generation when the process command line does not carry
        /// <see cref="Argument"/>.
        /// </summary>
        public const string EnvironmentVariable = "BREAKDANCE_GENERATE";

        /// <summary>
        /// The prefix of every generated wrapper test method, used by test filters.
        /// </summary>
        public const string MethodPrefix = "__BreakdanceGenerate_";

        /// <summary>
        /// The relative path from a default SDK test output directory (<c>bin/&lt;configuration&gt;/&lt;tfm&gt;</c>) to
        /// the project folder.
        /// </summary>
        public const string ProjectDirectoryRelative = "../../..";

        /// <summary>
        /// The skip reason written when a wrapper is selected without a generate request.
        /// </summary>
        public const string SkipReason = "Breakdance generate only.";

        /// <summary>
        /// The Microsoft.Testing.Platform option that lists test node UIDs to run.
        /// </summary>
        private const string FilterUidArgument = "--filter-uid";

        /// <summary>
        /// The number of wrapper tests that threw.
        /// </summary>
        private static int _failures;

        /// <summary>
        /// Whether at least one wrapper test ran through <see cref="Run"/> or <see cref="RunAsync"/>.
        /// </summary>
        private static int _ran;

        /// <summary>
        /// Whether the generate header has been written.
        /// </summary>
        private static int _started;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the <c>Assembly (tfm)</c> name written on the summary line, set by the generated registry.
        /// </summary>
        public static string Application { get; set; }

        /// <summary>
        /// Gets a value that indicates whether this process was started to generate baselines.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the command line contains <see cref="Argument"/>,
        /// <see cref="EnvironmentVariable"/> is <c>true</c>, or the command line has a single
        /// <c>--filter-uid</c> whose value contains <see cref="MethodPrefix"/>; otherwise,
        /// <see langword="false"/>.
        /// </value>
        public static bool IsRequested =>
            IsRequestedFrom(Environment.GetCommandLineArgs())
            || string.Equals(Environment.GetEnvironmentVariable(EnvironmentVariable), bool.TrueString, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Gets the test project directory that baseline generators write into.
        /// </summary>
        /// <value>
        /// The nearest directory, from the test assembly folder up to and including <see cref="ProjectDirectoryRelative"/>
        /// above it, that contains a <c>.csproj</c>.
        /// </value>
        /// <exception cref="InvalidOperationException">No project directory was found at or below the default SDK output root.</exception>
        /// <remarks>
        /// The search never climbs above <see cref="ProjectDirectoryRelative"/> (the default SDK <c>bin/&lt;configuration&gt;/&lt;tfm&gt;</c>
        /// output root), so it cannot land on a <c>.csproj</c> in a parent repository or the user profile and write there.
        /// Wrapper tests and the generated registry pass this path to each <c>[BreakdanceBaseline]</c> method.
        /// </remarks>
        public static string ProjectPath =>
            FindProjectDirectory(AppContext.BaseDirectory, Path.Combine(AppContext.BaseDirectory, ProjectDirectoryRelative))
            ?? throw new InvalidOperationException(
                "Could not find the test project directory at or below the default SDK output root. Run the test assembly from a build output under its project.");

        /// <summary>
        /// Gets or sets the target framework moniker written on the generate header, set by the generated registry.
        /// </summary>
        public static string TargetFramework { get; set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Registers the summary line for wrapper runs, written when the process exits after a generate request.
        /// </summary>
        static BreakdanceGenerate()
        {
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                if (_ran == 0 || !IsRequested)
                {
                    return;
                }

                EnsureGenerateIdentity();
                var application = Application;
                if (string.IsNullOrWhiteSpace(application))
                {
                    application = AppDomain.CurrentDomain.FriendlyName;
                }

                Console.WriteLine(_failures == 0
                    ? $"[Breakdance] Baseline generation succeeded for {application}."
                    : $"[Breakdance] Baseline generation FAILED for {application}.");
            };
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Runs a synchronous baseline generator and writes the same OK/FAIL lines the registry writes.
        /// </summary>
        /// <param name="name">The display name written to the output, <c>Type.Method</c>.</param>
        /// <param name="action">The generator.</param>
        /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/>, empty, or white space.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
        public static void Run(string name, Action action)
        {
            Ensure.ArgumentNotNullOrWhiteSpace(name, nameof(name));
            Ensure.ArgumentNotNull(action, nameof(action));
            RunCore();
            try
            {
                action();
                Console.WriteLine("[Breakdance] OK   " + name);
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _failures);
                Console.Error.WriteLine("[Breakdance] FAIL " + name + ": " + ex);
                throw;
            }
        }

        /// <summary>
        /// Asynchronously runs a baseline generator and writes the same OK/FAIL lines the registry writes.
        /// </summary>
        /// <param name="name">The display name written to the output, <c>Type.Method</c>.</param>
        /// <param name="action">The generator.</param>
        /// <returns>A task that represents the asynchronous run.</returns>
        /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/>, empty, or white space.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
        public static async Task RunAsync(string name, Func<Task> action)
        {
            Ensure.ArgumentNotNullOrWhiteSpace(name, nameof(name));
            Ensure.ArgumentNotNull(action, nameof(action));
            RunCore();
            try
            {
                await action().ConfigureAwait(false);
                Console.WriteLine("[Breakdance] OK   " + name);
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _failures);
                Console.Error.WriteLine("[Breakdance] FAIL " + name + ": " + ex);
                throw;
            }
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Sets <see cref="Application"/> and <see cref="TargetFramework"/> from the generated registry when a wrapper runs
        /// before that registry has been loaded.
        /// </summary>
        /// <remarks>
        /// The registry's static constructor writes both values. A wrapper test can run without loading the registry, and
        /// VSTest's entry assembly is the test host, so the summary would otherwise name the host and omit the target framework.
        /// Values that are already set are left unchanged.
        /// </remarks>
        internal static void EnsureGenerateIdentity()
        {
            if (!string.IsNullOrWhiteSpace(Application) && !string.IsNullOrWhiteSpace(TargetFramework))
            {
                return;
            }

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var baselines = assembly.GetType("CloudNimble.Breakdance.Assemblies.BreakdanceBaselines");
                if (baselines is null)
                {
                    continue;
                }

                RuntimeHelpers.RunClassConstructor(baselines.TypeHandle);
                return;
            }
        }

        /// <summary>
        /// Walks from <paramref name="start"/> toward the root and returns the first directory that contains a
        /// <c>.csproj</c>, stopping once <paramref name="boundary"/> has been checked.
        /// </summary>
        /// <param name="start">The directory to start from, normally the test assembly folder.</param>
        /// <param name="boundary">The highest directory the search may reach, normally the default SDK output root.</param>
        /// <returns>
        /// The project directory, or <see langword="null"/> when no directory at or below <paramref name="boundary"/>
        /// contains a <c>.csproj</c>.
        /// </returns>
        /// <remarks>
        /// The boundary keeps the search from climbing into a parent repository or the user profile and resolving an
        /// unrelated project, which baseline generators would then write into.
        /// </remarks>
        internal static string FindProjectDirectory(string start, string boundary)
        {
            if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(boundary))
            {
                return null;
            }

            var directory = new DirectoryInfo(Path.GetFullPath(start));
            var top = Path.GetFullPath(boundary);
            while (directory is not null)
            {
                if (directory.EnumerateFiles("*.csproj").Any())
                {
                    return directory.FullName;
                }

                if (string.Equals(directory.FullName, top, StringComparison.Ordinal))
                {
                    break;
                }

                directory = directory.Parent;
            }

            return null;
        }

        /// <summary>
        /// Gets whether <paramref name="args"/> request baseline generation.
        /// </summary>
        /// <param name="args">The process command line, including the executable path.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="args"/> contain <see cref="Argument"/>, or have a single
        /// <c>--filter-uid</c> whose value contains <see cref="MethodPrefix"/>; otherwise, <see langword="false"/>.
        /// </returns>
        internal static bool IsRequestedFrom(string[] args)
        {
            if (args is null)
            {
                return false;
            }

            if (Array.IndexOf(args, Argument) >= 0)
            {
                return true;
            }

            string uid = null;
            var count = 0;
            var collecting = false;
            foreach (var arg in args)
            {
                if (string.Equals(arg, FilterUidArgument, StringComparison.OrdinalIgnoreCase))
                {
                    collecting = true;
                    continue;
                }

                if (!collecting)
                {
                    continue;
                }

                if (arg is not null && arg.StartsWith("--", StringComparison.Ordinal))
                {
                    collecting = false;
                    continue;
                }

                count++;
                uid = arg;
            }

            return count == 1
                && uid is not null
                && uid.IndexOf(MethodPrefix, StringComparison.Ordinal) >= 0;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Marks a wrapper as having run and writes the generate header once.
        /// </summary>
        private static void RunCore()
        {
            Interlocked.Exchange(ref _ran, 1);
            EnsureGenerateIdentity();
            if (Interlocked.Exchange(ref _started, 1) != 0)
            {
                return;
            }

            Console.WriteLine($"[Breakdance] Generating baselines for {TargetFramework} on {RuntimeInformation.FrameworkDescription}");
        }

        #endregion

    }

}

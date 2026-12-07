using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies what <c>BreakdanceTestContextGenerator</c> emits for which references, and how <c>CurrentTestContext</c> behaves
    /// in what the per-framework test projects cannot run: VSTest, and MSTest's <c>[Retry]</c>.
    /// </summary>
    /// <remarks>
    /// <c>CurrentTestContext</c> on each framework under Microsoft.Testing.Platform is tested by <c>CloudNimble.Breakdance.Tests.MSTest</c>,
    /// <c>.NUnit</c>, <c>.XUnit</c> and <c>.TUnit</c>, which import the build integration from this repository.
    /// </remarks>
    [TestClass]
    [DoNotParallelize]
    public class BreakdanceTestContextGeneratorTests
    {

        #region Fields

        /// <summary>
        /// MSTest tests that read <c>CurrentTestContext</c> in every stage of the test lifecycle, in data rows, under <c>[Timeout]</c>
        /// and <c>[Retry]</c>, inside a new thread, and from eight tests at once, next to a user's own <c>[GlobalTestInitialize]</c>.
        /// </summary>
        /// <remarks>
        /// The parallel tests write the most that ran at once to <c>max-concurrency.txt</c> in the output folder.
        /// </remarks>
        private const string MSTestLifecycleSource = """
            using System;
            using System.IO;
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.TestTools.UnitTesting;

            [assembly: Parallelize(Workers = 8, Scope = ExecutionScope.MethodLevel)]

            [TestClass]
            public static class UserGlobalHook
            {
                public static int Calls;

                [GlobalTestInitialize]
                public static void Initialize(TestContext context) => Interlocked.Increment(ref Calls);
            }

            [TestClass]
            public class LifecycleTests
            {
                private static string _inClassInitialize;
                private static int _attempts;
                private readonly string _inConstructor;
                private string _inTestInitialize;

                public LifecycleTests()
                {
                    _inConstructor = CurrentTestContext.TestName;
                }

                public TestContext TestContext { get; set; }

                [ClassInitialize]
                public static void ClassInitialize(TestContext context)
                {
                    try
                    {
                        _inClassInitialize = CurrentTestContext.TestName;
                    }
                    catch (InvalidOperationException)
                    {
                        _inClassInitialize = "no current test";
                    }
                }

                [TestInitialize]
                public void TestInitialize()
                {
                    _inTestInitialize = CurrentTestContext.TestName;
                }

                [TestCleanup]
                public void TestCleanup()
                {
                    Assert.AreEqual(TestContext.TestName, CurrentTestContext.TestName, "TestCleanup");
                }

                [TestMethod]
                public void Lifecycle_SeesTheTestInEveryStage()
                {
                    Assert.AreEqual(nameof(Lifecycle_SeesTheTestInEveryStage), _inConstructor, "constructor");
                    Assert.AreEqual(nameof(Lifecycle_SeesTheTestInEveryStage), _inTestInitialize, "TestInitialize");
                    Assert.AreEqual("no current test", _inClassInitialize, "ClassInitialize");
                    Assert.AreSame(TestContext, CurrentTestContext, "the property MSTest populates");
                    Assert.IsGreaterThan(0, UserGlobalHook.Calls, "the user's own GlobalTestInitialize");
                }

                [TestMethod]
                public async Task Flow_SeesTheTestOnAnotherThread()
                {
                    await Task.Delay(10).ConfigureAwait(false);
                    string onThread = null;
                    var thread = new Thread(() => onThread = CurrentTestContext.TestName);
                    thread.Start();
                    thread.Join();
                    Assert.AreEqual(nameof(Flow_SeesTheTestOnAnotherThread), onThread);
                }

                [TestMethod]
                public async Task Log_ReturnsTheContent()
                {
                    var response = new System.Net.Http.HttpResponseMessage { Content = new System.Net.Http.StringContent("logged") };
                    Assert.AreEqual("logged", await CurrentTestContext.LogAndReturnMessageContentAsync(response));
                }

                [TestMethod]
                [DataRow(1)]
                [DataRow(2)]
                public void DataRow_SeesItsRow(int row)
                {
                    Assert.AreEqual(row, (int)CurrentTestContext.TestData[0]);
                }

                [TestMethod]
                [Timeout(5000, CooperativeCancellation = true)]
                public async Task Timeout_SeesItsTest()
                {
                    await Task.Delay(10);
                    Assert.AreEqual(nameof(Timeout_SeesItsTest), CurrentTestContext.TestName);
                }

                [TestMethod]
                [Retry(3)]
                public void Retry_EachAttemptSeesItsTest()
                {
                    var attempt = Interlocked.Increment(ref _attempts);
                    Assert.AreSame(TestContext, CurrentTestContext, $"attempt {attempt}");
                    Assert.IsGreaterThanOrEqualTo(2, attempt, "the first attempt fails on purpose");
                }
            }

            [TestClass]
            public class ParallelTests
            {
                private static readonly object Gate = new object();
                private static int _running;
                private static int _max;

                [TestMethod] public Task Parallel1() => CheckAsync(nameof(Parallel1));
                [TestMethod] public Task Parallel2() => CheckAsync(nameof(Parallel2));
                [TestMethod] public Task Parallel3() => CheckAsync(nameof(Parallel3));
                [TestMethod] public Task Parallel4() => CheckAsync(nameof(Parallel4));
                [TestMethod] public Task Parallel5() => CheckAsync(nameof(Parallel5));
                [TestMethod] public Task Parallel6() => CheckAsync(nameof(Parallel6));
                [TestMethod] public Task Parallel7() => CheckAsync(nameof(Parallel7));
                [TestMethod] public Task Parallel8() => CheckAsync(nameof(Parallel8));

                private static async Task CheckAsync(string name)
                {
                    lock (Gate)
                    {
                        _running++;
                        _max = Math.Max(_max, _running);
                    }

                    await Task.Delay(300);
                    Assert.AreEqual(name, CurrentTestContext.TestName);

                    lock (Gate)
                    {
                        _running--;
                        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "max-concurrency.txt"), _max.ToString());
                    }
                }
            }
            """;

        private BreakdanceTestProject _testProject = null!;

        #endregion

        #region Public Methods

        [TestInitialize]
        public void TestInitialize() => _testProject = new BreakdanceTestProject();

        [TestCleanup]
        public void TestCleanup() => _testProject.Dispose();

        [TestMethod]
        [DataRow("MSTest", true, true, DisplayName = "MSTest")]
        [DataRow("MSTest + Breakdance.Extensions.MSTest2", true, false, DisplayName = "MSTest + Breakdance.Extensions.MSTest2")]
        [DataRow("MSTest without System.Net.Http", true, false, DisplayName = "MSTest without System.Net.Http")]
        [DataRow("none", false, false, DisplayName = "No test framework")]
        [DataRow("MSTest + NUnit", false, false, DisplayName = "MSTest and NUnit")]
        [DataRow("xUnit v2", false, false, DisplayName = "xUnit v2")]
        public void Generate_EmitsTheAccessorForOneFramework_AndTheLogExtensionOnlyWhenItCanBeUsed(string references, bool expectAccessor, bool expectLog)
        {
            var (source, errors) = Generate(references);

            source.Contains("public static global::Microsoft.VisualStudio.TestTools.UnitTesting.TestContext CurrentTestContext").Should().Be(expectAccessor);
            source.Contains("[global::Microsoft.VisualStudio.TestTools.UnitTesting.GlobalTestInitialize]").Should().Be(expectAccessor);
            source.Contains("LogAndReturnMessageContentAsync").Should().Be(expectLog);
            (expectAccessor ? errors : []).Should().BeEmpty();
        }

        [TestMethod]
        [DataRow("""<PackageReference Include="MSTest" Version="4.*" />""", "<EnableMSTestRunner>true</EnableMSTestRunner>", "net10.0", false, DisplayName = "MTP, net10.0")]
        [DataRow("""<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.*" /><PackageReference Include="MSTest.TestAdapter" Version="4.*" /><PackageReference Include="MSTest.TestFramework" Version="4.*" />""", "", "net48", true, DisplayName = "VSTest, net48")]
        public void CurrentTestContext_InMSTest_FollowsEveryStageOfTheTestLifecycle(string packagesXml, string propertyXml, string targetFramework, bool isVSTest)
        {
            // CloudNimble.Breakdance.Tests.MSTest covers this on Microsoft.Testing.Platform. This test adds what that project
            // cannot: VSTest, which the solution's dotnet test mode does not run, and [Retry], whose deliberately failing first
            // attempt MSTest reports as a failed result.
            if (DefaultTargetFrameworkResolver.IsNetFramework(targetFramework) && !OperatingSystem.IsWindows())
            {
                Assert.Inconclusive(".NET Framework tests run on Windows only.");
            }

            _testProject.WriteSdkProject($"<TargetFramework>{targetFramework}</TargetFramework>{propertyXml}", MSTestLifecycleSource, $"""
                {BreakdanceTestProject.TestingPlatformReference}
                {packagesXml}
                """);

            var (buildExitCode, buildOutput) = _testProject.Build();
            buildExitCode.Should().Be(0, buildOutput);

            var (exitCode, output) = isVSTest
                ? _testProject.RunDotNet($"test --no-build -c {BreakdanceTestProject.Configuration} --logger \"console;verbosity=normal\"")
                : _testProject.RunDotNet($"\"{BreakdanceTestProject.OutputPath(targetFramework, "Consumer.dll")}\"");

            exitCode.Should().Be(0, output);
            if (isVSTest)
            {
                output.Should().Contain("Lifecycle_SeesTheTestInEveryStage").And.Contain("Retry_EachAttemptSeesItsTest").And.Contain("Parallel8");
            }

            // The parallel tests only prove isolation if they really overlapped.
            var maxConcurrency = File.ReadAllText(Path.Combine(_testProject.Directory, BreakdanceTestProject.OutputPath(targetFramework, "max-concurrency.txt")));
            int.Parse(maxConcurrency, System.Globalization.CultureInfo.InvariantCulture).Should().BeGreaterThan(1);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Runs the generator on a compilation that reads <c>CurrentTestContext</c>, with the named references.
        /// </summary>
        /// <param name="references">Which test frameworks and libraries to reference.</param>
        /// <returns>The generated source, or an empty string, and the errors of the compilation with that source added.</returns>
        private static (string Source, IReadOnlyList<Diagnostic> Errors) Generate(string references)
        {
            // Only the shared runtime: the test host's trusted assemblies also hold this project's own dependencies, MSTest among them.
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            var excludeHttp = references.Contains("without System.Net.Http");
            var metadata = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Where(path => !excludeHttp || Path.GetFileName(path) != "System.Net.Http.dll")
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
                .ToList();

            if (references.StartsWith("MSTest", StringComparison.Ordinal))
            {
                metadata.Add(MetadataReference.CreateFromFile(typeof(TestClassAttribute).Assembly.Location));
                metadata.Add(MetadataReference.CreateFromFile(typeof(TestContext).Assembly.Location));
                metadata.Add(MetadataReference.CreateFromFile(typeof(BreakdanceTestBase).Assembly.Location));
            }

            if (references.Contains("Breakdance.Extensions.MSTest2"))
            {
                metadata.Add(MetadataReference.CreateFromFile(typeof(Breakdance_MsTest2_TestContextExtensions).Assembly.Location));
            }

            if (references.Contains("NUnit"))
            {
                metadata.Add(Stub("namespace NUnit.Framework { public class TestContext { } }", metadata));
            }

            if (references.Contains("xUnit v2"))
            {
                metadata.Add(Stub("namespace Xunit { public class FactAttribute : System.Attribute { } }", metadata));
            }

            var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
            var source = CSharpSyntaxTree.ParseText("public static class Uses { public static object Context() => CurrentTestContext; }", parseOptions);
            var compilation = CSharpCompilation.Create("Consumer", [source], metadata, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var result = CSharpGeneratorDriver.Create([new BreakdanceTestContextGenerator().AsSourceGenerator()], parseOptions: parseOptions)
                .RunGeneratorsAndUpdateCompilation(compilation, out var updated, out _)
                .GetRunResult();
            var errors = updated.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();

            return (string.Concat(result.GeneratedTrees.Select(tree => tree.ToString())), errors);
        }

        /// <summary>
        /// Compiles a stand-in for a test framework that declares only the type the framework is detected by.
        /// </summary>
        /// <param name="source">The C# source.</param>
        /// <param name="references">The references to compile it against.</param>
        /// <returns>A reference to the compiled assembly.</returns>
        private static MetadataReference Stub(string source, IEnumerable<MetadataReference> references)
        {
            using var stream = new MemoryStream();
            var tree = CSharpSyntaxTree.ParseText(source);
            var compilation = CSharpCompilation.Create("Stub", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            compilation.Emit(stream).Success.Should().BeTrue();
            return MetadataReference.CreateFromImage(stream.ToArray());
        }

        #endregion

    }

}

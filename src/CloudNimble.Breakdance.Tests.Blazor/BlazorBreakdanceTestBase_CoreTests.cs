using Bunit.TestDoubles;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Blazor;
using CloudNimble.Breakdance.Tests.Blazor.Models;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;

namespace CloudNimble.Breakdance.Tests.Blazor
{

    /// <summary>
    /// Tests the functionality of <see cref="BlazorBreakdanceTestBase"/>.
    /// </summary>
    [TestClass]
    public class BlazorBreakdanceTestBase_CoreTests : BlazorBreakdanceTestBase
    {

#if NET11_0
        private const string TargetFramework = "net11.0";
#else
        private const string TargetFramework = "net10.0";
#endif


        /// <summary>
        /// Tests whether or not a <see cref="Bunit.BunitContext"/> is created on setup.
        /// </summary>
        [TestMethod]
        public void BlazorBreakdanceTestBase_Setup_CreatesTestContext_NoServices()
        {
            //RWM: We're not *quite* setting this up properly, because we want to test the state both before and after calling TestSetup();
            TestHost.Should().BeNull();
            BUnitTestContext.Should().BeNull();
            GetService<IConfiguration>().Should().BeNull();

            TestSetup();

            TestHost.Should().NotBeNull();
            BUnitTestContext.Should().NotBeNull();
            GetService<IConfiguration>().Should().NotBeNull();
            GetService<TimeProvider>().Should().NotBeNull();
            GetService<NavigationManager>().Should().NotBeNull().And.BeOfType(typeof(BunitNavigationManager));
            BUnitTestContext.Services.GetService<IConfiguration>().Should().NotBeNull();
        }

        /// <summary>
        /// Tests that DI works properly when configuring the <see cref="Bunit.BunitContext"/>.
        /// </summary>
        [TestMethod]
        public void BlazorBreakdanceTestBase_TestSetup_CreatesTestContext_ConflictingServices()
        {
            //RWM: We're not *quite* setting this up properly, because we want to test the state both before and after calling TestSetup();
            TestHost.Should().BeNull();
            BUnitTestContext.Should().BeNull();

            TestSetup();

            TestHost.Should().NotBeNull();
            BUnitTestContext.Should().NotBeNull();
            GetService<NavigationManager>().Should().NotBeNull().And.BeOfType(typeof(BunitNavigationManager));
            GetServices<NavigationManager>().Should().HaveCount(1);
        }

        /// <summary>
        /// Tests that DI works properly when configuring the <see cref="Bunit.BunitContext"/>.
        /// </summary>
        [TestMethod]
        public void BlazorBreakdanceTestBase_TestSetup_CreatesTestContext_Services()
        {
            //RWM: We're not *quite* setting this up properly, because we want to test the state both before and after calling TestSetup();
            TestHost.Should().BeNull();
            BUnitTestContext.Should().BeNull();

            TestSetup();

            TestHost.Should().NotBeNull();
            BUnitTestContext.Should().NotBeNull();
            GetServices<NavigationManager>().Should().HaveCount(1);
        }

        /// <summary>
        /// Tests that services registered specifically on the <see cref="IHost"/> are available through the <see cref="Bunit.BunitContext"/> fallback provider.
        /// </summary>
        [TestMethod]
        public void BlazorBreakdanceTestBase_GetServices_ReturnsServiceOnlyInTestContext()
        {
            //RWM: We're not *quite* setting this up properly, because we want to test the state both before and after calling TestSetup();
            TestHost.Should().BeNull();
            BUnitTestContext.Should().BeNull();

            TestHostBuilder.ConfigureServices((context, services) => services.AddSingleton<DummyService>());
            TestSetup();

            TestHost.Should().NotBeNull();
            BUnitTestContext.Should().NotBeNull();
            BUnitTestContext.Services.GetService<DummyService>().Should().NotBeNull();
            TestHost.Services.GetService<DummyService>().Should().NotBeNull();
            GetService<DummyService>().Should().NotBeNull();
        }

        /// <summary>
        /// Tests that services registered specifically on the <see cref="IHost"/> are available through the <see cref="Bunit.BunitContext"/> fallback provider.
        /// </summary>
        [TestMethod]
        public void BlazorBreakdanceTestBase_DI_InjectsIJSRuntime_FromTestHost()
        {
            //RWM: We're not *quite* setting this up properly, because we want to test the state both before and after calling TestSetup();
            TestHost.Should().BeNull();
            BUnitTestContext.Should().BeNull();

            TestHostBuilder.ConfigureServices((context, services) => services.AddSingleton<TestJavaScriptService>());
            TestSetup();

            TestHost.Should().NotBeNull();
            BUnitTestContext.Should().NotBeNull();
            BUnitTestContext.Services.GetService<TestJavaScriptService>().Should().NotBeNull();
            TestHost.Services.GetService<TestJavaScriptService>().Should().NotBeNull();
            var service = GetService<TestJavaScriptService>();
            service.Should().NotBeNull();
            service.JSRuntime.Should().NotBeNull();
        }

        /// <summary>
        /// The host container log must match the per-TFM baseline.
        /// </summary>
        [TestMethod]
        public void BlazorBreakdanceTestBase_HostBuilder_MatchesBaseline()
        {
            TestHostBuilder.ConfigureServices((context, services) => services.AddSingleton<TestJavaScriptService>());
            TestSetup();

            var result = TestHost.Services.GetContainerContentsLog();
            var baseline = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, PublicApiBaselineHelpers.BaselinesFolderName, TargetFramework, "BlazorTestHost.txt"));
            // The logging registrations depend on the platform; the baseline is written on Windows.
            WithoutPlatformLogging(result).Should().Be(WithoutPlatformLogging(baseline), "if the change is intentional, regenerate baselines with 'dotnet breakdance generate'");
        }

        /// <summary>
        /// Writes <c>Baselines/&lt;tfm&gt;/BlazorTestHost.txt</c> when baselines are generated.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        /// <param name="tfm">The target framework being generated.</param>
        [BreakdanceBaseline(PerTfm = true)]
        public void WriteHostBuilderOutputLog(string projectPath, string tfm)
        {
            TestHostBuilder.ConfigureServices((context, services) => services.AddSingleton<TestJavaScriptService>());
            TestSetup();

            var result = TestHost.Services.GetContainerContentsLog();
            var fullPath = Path.Combine(projectPath, PublicApiBaselineHelpers.BaselinesFolderName, tfm, "BlazorTestHost.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, result);
        }

        /// <summary>
        /// Removes the lines of a container log that differ between Windows, Linux and macOS.
        /// </summary>
        /// <param name="log">The container log.</param>
        /// <returns>The log without those lines, with <c>\n</c> line endings.</returns>
        /// <remarks>
        /// Microsoft.Extensions.Hosting registers the Event Log logger only on Windows. The log shows one registration per
        /// service type, the last, so the <c>ILoggerProvider</c> line names the Event Log provider on Windows and the
        /// EventSource provider elsewhere.
        /// </remarks>
        private static string WithoutPlatformLogging(string log) =>
            string.Join("\n", log.Replace("\r\n", "\n").Split('\n').Where(line => !line.Contains("EventLog", StringComparison.Ordinal)
                && !line.Contains("ServiceType: Microsoft.Extensions.Logging.ILoggerProvider ", StringComparison.Ordinal)));

    }

    public class DummyService
    {

    }

}

using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.Fixtures;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    [TestClass]
    public class BreakdanceTestBaseTests
    {

        [TestMethod]
        public void BreakdanceTestBase_Constructor_HasHostBuilder()
        {
            var testBase = new TestBase();
            testBase.Should().NotBeNull();
            testBase.TestHostBuilder.Should().NotBeNull();
            testBase.TestHost.Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_AssemblySetup_CreatesTestHost()
        {
            var testBase = new TestBase();
            testBase.AssemblySetup();
            testBase.TestHost.Should().NotBeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_AssemblySetup_HostIsPopulated()
        {
            var testBase = new TestBase();
            testBase.AssemblySetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var configuration = testBase.TestHost.Services.GetService<IConfiguration>();
            configuration.Should().NotBeNull();
            (configuration as ConfigurationRoot).Providers.Should().HaveCount(6);
            var environment = testBase.TestHost.Services.GetService<IHostEnvironment>();
            environment.Should().NotBeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_AssemblySetup_EnvironmentFromHostBuilder()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.UseEnvironment("Development");
            testBase.AssemblySetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var environment = testBase.TestHost.Services.GetService<IHostEnvironment>();
            environment.Should().NotBeNull();
            environment.EnvironmentName.Should().Be("Development");
        }

        [TestMethod]
        public void BreakdanceTestBase_AssemblySetup_EnvironmentFromRunSettings()
        {
            var testBase = new TestBase();
            testBase.AssemblySetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var environment = testBase.TestHost.Services.GetService<IHostEnvironment>();
            environment.Should().NotBeNull();
            environment.EnvironmentName.Should().Be("Alpha");
            var configuration = testBase.TestHost.Services.GetService<IConfiguration>();
            configuration.Should().NotBeNull();
            configuration.GetValue<string>("ApplicationName").Should().Be("Alpha Tests");
        }

        [TestMethod]
        public void BreakdanceTestBase_TestSetup_CreatesTestHost()
        {
            var testBase = new TestBase();
            testBase.TestSetup();
            testBase.TestHost.Should().NotBeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_TestSetup_HostIsPopulated()
        {
            var testBase = new TestBase();
            testBase.TestSetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var configuration = testBase.TestHost.Services.GetService<IConfiguration>();
            configuration.Should().NotBeNull();
            (configuration as ConfigurationRoot).Providers.Should().HaveCount(6);
            var environment = testBase.TestHost.Services.GetService<IHostEnvironment>();
            environment.Should().NotBeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_TestSetup_EnvironmentFromHostBuilder()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.UseEnvironment("Development");
            testBase.TestSetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var environment = testBase.TestHost.Services.GetService<IHostEnvironment>();
            environment.Should().NotBeNull();
            environment.EnvironmentName.Should().Be("Development");
        }

        [TestMethod]
        public void BreakdanceTestBase_TestSetup_EnvironmentFromRunSettings()
        {
            var testBase = new TestBase();
            testBase.TestSetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var environment = testBase.TestHost.Services.GetService<IHostEnvironment>();
            environment.Should().NotBeNull();
            environment.EnvironmentName.Should().Be("Alpha");
            var configuration = testBase.TestHost.Services.GetService<IConfiguration>();
            configuration.Should().NotBeNull();
            configuration.GetValue<string>("ApplicationName").Should().Be("Alpha Tests");
        }

        [TestMethod]
        public void BreakdanceTestBase_GetScopedService_DefaultScope()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.ConfigureServices((services) => services.AddScoped(_ => new DummyScopedService()));
            testBase.TestSetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var dummyService = testBase.GetScopedService<DummyScopedService>();
            dummyService.Should().NotBeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetScopedService_ExistingScope()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.ConfigureServices((services) => services.AddScoped(_ => new DummyScopedService()));
            testBase.TestSetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var manualScope = testBase.TestHost.Services.CreateScope();
            manualScope.Should().NotBeNull();
            var dummyService = testBase.GetScopedService<DummyScopedService>(manualScope);
            dummyService.Should().NotBeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetScopedServices_ReturnsExpectedImplementations()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.ConfigureServices((services) => {
                services
                    .AddScoped<DummyBaseService, DummyScopedService>(_ => new DummyScopedService())
                    .AddScoped<DummyBaseService, BackupDummyScopedService>(_ => new BackupDummyScopedService());
            });
            testBase.TestSetup();
            testBase.TestHost.Services.Should().NotBeNull();
            var implementations = testBase.GetScopedServices<DummyBaseService>();
            implementations.Should().NotBeNull();
            implementations.Should().HaveCount(2);
        }

        [TestMethod]
        public void BreakdanceTestBase_ClassSetup_CreatesTestHost()
        {
            using var testBase = new TestBase();
            testBase.ClassSetup();
            testBase.TestHost.Should().NotBeNull();
        }

        [TestMethod]
        public async Task BreakdanceTestBase_ClassSetupAsync_KeepsExistingTestHost()
        {
            using var testBase = new TestBase();
            await testBase.ClassSetupAsync();
            var host = testBase.TestHost;
            host.Should().NotBeNull();

            await testBase.ClassSetupAsync();
            await testBase.AssemblySetupAsync();
            await testBase.TestSetupAsync();

            testBase.TestHost.Should().BeSameAs(host);
        }

        [TestMethod]
        public void BreakdanceTestBase_AssemblyTearDown_DisposesTestHost()
        {
            var testBase = CreateTrackingTestBase();
            testBase.AssemblySetup();
            var tracker = testBase.GetService<DisposalTrackingService>();
            tracker.IsDisposed.Should().BeFalse();

            testBase.AssemblyTearDown();

            tracker.IsDisposed.Should().BeTrue();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }

        [TestMethod]
        public async Task BreakdanceTestBase_AssemblyTearDownAsync_DisposesTestHost()
        {
            var testBase = CreateTrackingTestBase();
            await testBase.AssemblySetupAsync();
            var tracker = testBase.GetService<DisposalTrackingService>();

            await testBase.AssemblyTearDownAsync();

            tracker.IsDisposed.Should().BeTrue();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_ClassTearDown_DisposesTestHost()
        {
            var testBase = CreateTrackingTestBase();
            testBase.ClassSetup();
            var tracker = testBase.GetService<DisposalTrackingService>();

            testBase.ClassTearDown();

            tracker.IsDisposed.Should().BeTrue();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }

        [TestMethod]
        public async Task BreakdanceTestBase_ClassTearDownAsync_DisposesTestHost()
        {
            var testBase = CreateTrackingTestBase();
            await testBase.ClassSetupAsync();
            var tracker = testBase.GetService<DisposalTrackingService>();

            await testBase.ClassTearDownAsync();

            tracker.IsDisposed.Should().BeTrue();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_TestTearDown_KeepsTestHost()
        {
            using var testBase = CreateTrackingTestBase();
            testBase.TestSetup();
            var host = testBase.TestHost;
            var tracker = testBase.GetService<DisposalTrackingService>();

            testBase.TestTearDown();

            testBase.TestHost.Should().BeSameAs(host);
            testBase.TestHostBuilder.Should().NotBeNull();
            tracker.IsDisposed.Should().BeFalse();
        }

        [TestMethod]
        public void BreakdanceTestBase_TestTearDownAsync_CompletesAndKeepsTestHost()
        {
            using var testBase = CreateTrackingTestBase();
            testBase.TestSetup();
            var host = testBase.TestHost;
            var tracker = testBase.GetService<DisposalTrackingService>();

            var task = testBase.TestTearDownAsync();

            task.IsCompletedSuccessfully.Should().BeTrue();
            testBase.TestHost.Should().BeSameAs(host);
            tracker.IsDisposed.Should().BeFalse();
        }

        [TestMethod]
        public void BreakdanceTestBase_Dispose_DisposesTestHost()
        {
            var testBase = CreateTrackingTestBase();
            testBase.TestSetup();
            var tracker = testBase.GetService<DisposalTrackingService>();

            testBase.Dispose();

            tracker.IsDisposed.Should().BeTrue();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_Dispose_WithoutTestHost_ReleasesHostBuilder()
        {
            var testBase = new TestBase();

            testBase.Dispose();

            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_Dispose_CalledTwice_SecondCallDoesNothing()
        {
            var testBase = new TestBase();
            testBase.Dispose();
            var builder = Host.CreateDefaultBuilder();
            testBase.TestHostBuilder = builder;

            testBase.Dispose();

            testBase.TestHostBuilder.Should().BeSameAs(builder);
        }

        [TestMethod]
        public void BreakdanceTestBase_Dispose_DisposesTestHostAndDefaultScope()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.ConfigureServices(services => services.AddScoped<DisposalTrackingService>());
            testBase.TestSetup();
            var scopedTracker = testBase.GetScopedService<DisposalTrackingService>();
            testBase.DefaultScope.Should().NotBeNull();
            scopedTracker.IsDisposed.Should().BeFalse();

            testBase.Dispose();

            scopedTracker.IsDisposed.Should().BeTrue();
            testBase.DefaultScope.Should().BeNull();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }
        [TestMethod]
        public void BreakdanceTestBase_DisposeFalse_ReleasesTestHostWithoutDisposingIt()
        {
            var testBase = new UnmanagedOnlyTestBase();
            testBase.TestHostBuilder.ConfigureServices(services => services.AddSingleton<DisposalTrackingService>());
            testBase.TestSetup();
            var host = testBase.TestHost;
            var tracker = testBase.GetService<DisposalTrackingService>();

            testBase.ReleaseUnmanagedResources();

            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
            testBase.DefaultScope.Should().BeNull();
            tracker.IsDisposed.Should().BeFalse();

            host.Dispose();
            tracker.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public async Task BreakdanceTestBase_DisposeAsync_DisposesTestHostAndDefaultScope()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.ConfigureServices(services => services.AddScoped<DisposalTrackingService>());
            testBase.TestSetup();
            var scopedTracker = testBase.GetScopedService<DisposalTrackingService>();
            testBase.DefaultScope.Should().NotBeNull();
            scopedTracker.IsDisposed.Should().BeFalse();

            await testBase.DisposeAsync();

            scopedTracker.IsDisposed.Should().BeTrue();
            testBase.DefaultScope.Should().BeNull();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }

        [TestMethod]
        public async Task BreakdanceTestBase_DisposeAsync_WithoutTestHost_ReleasesHostBuilder()
        {
            var testBase = new TestBase();

            await testBase.DisposeAsync();

            testBase.DefaultScope.Should().BeNull();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().BeNull();
        }

        [TestMethod]
        public async Task BreakdanceTestBase_DisposeAsync_CalledTwice_SecondCallDoesNothing()
        {
            var testBase = new TestBase();
            await testBase.DisposeAsync();
            var builder = Host.CreateDefaultBuilder();
            testBase.TestHostBuilder = builder;

            await testBase.DisposeAsync();

            testBase.TestHostBuilder.Should().BeSameAs(builder);
        }

        [TestMethod]
        public void BreakdanceTestBase_GetKeyedService_ReturnsLastRegisteredForKey()
        {
            using var testBase = CreateKeyedTestBase();
            testBase.TestSetup();

            testBase.GetKeyedService<DummyBaseService>("primary").Should().BeOfType<BackupDummyScopedService>();
            testBase.GetKeyedService<DummyBaseService>("secondary").Should().BeOfType<DummyScopedService>();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetKeyedService_UnknownKey_ReturnsNull()
        {
            using var testBase = CreateKeyedTestBase();
            testBase.TestSetup();

            testBase.GetKeyedService<DummyBaseService>("missing").Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetKeyedService_WithoutTestHost_ReturnsNull()
        {
            using var testBase = CreateKeyedTestBase();

            testBase.GetKeyedService<DummyBaseService>("primary").Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetKeyedServices_ReturnsEveryServiceForKey()
        {
            using var testBase = CreateKeyedTestBase();
            testBase.TestSetup();

            testBase.GetKeyedServices<DummyBaseService>("primary").Select(c => c.GetType())
                .Should().Equal(typeof(DummyScopedService), typeof(BackupDummyScopedService));
            testBase.GetKeyedServices<DummyBaseService>("missing").Should().BeEmpty();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetKeyedServices_WithoutTestHost_ReturnsNull()
        {
            using var testBase = CreateKeyedTestBase();

            testBase.GetKeyedServices<DummyBaseService>("primary").Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetService_ReturnsRegisteredService()
        {
            using var testBase = CreateTrackingTestBase();
            testBase.TestSetup();

            var service = testBase.GetService<DisposalTrackingService>();

            service.Should().NotBeNull();
            service.Should().BeSameAs(testBase.TestHost.Services.GetService<DisposalTrackingService>());
            testBase.GetService<DummyBaseService>().Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetService_WithoutTestHost_ReturnsNull()
        {
            using var testBase = CreateTrackingTestBase();

            testBase.GetService<DisposalTrackingService>().Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetServices_ReturnsEveryRegisteredService()
        {
            using var testBase = new TestBase();
            testBase.TestHostBuilder.ConfigureServices(services =>
            {
                services
                    .AddSingleton<DummyBaseService, DummyScopedService>()
                    .AddSingleton<DummyBaseService, BackupDummyScopedService>();
            });
            testBase.TestSetup();

            testBase.GetServices<DummyBaseService>().Select(c => c.GetType())
                .Should().Equal(typeof(DummyScopedService), typeof(BackupDummyScopedService));
            testBase.GetServices<DisposalTrackingService>().Should().BeEmpty();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetServices_WithoutTestHost_ReturnsNull()
        {
            using var testBase = new TestBase();

            testBase.GetServices<DummyBaseService>().Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_GetScopedService_NullScope_Throws()
        {
            using var testBase = new TestBase();

            Action act = () => testBase.GetScopedService<DummyScopedService>(null);

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("scope");
        }

        [TestMethod]
        public void BreakdanceTestBase_GetScopedServices_NullScope_Throws()
        {
            using var testBase = new TestBase();

            Action act = () => testBase.GetScopedServices<DummyScopedService>(null);

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("scope");
        }

        [TestMethod]
        public void BreakdanceTestBase_ResetTestHostBuilder_DisposesTestHostAndReplacesBuilder()
        {
            using var testBase = CreateTrackingTestBase();
            var builder = testBase.TestHostBuilder;
            testBase.TestSetup();
            var tracker = testBase.GetService<DisposalTrackingService>();

            testBase.ResetTestHostBuilder();

            tracker.IsDisposed.Should().BeTrue();
            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().NotBeNull();
            testBase.TestHostBuilder.Should().NotBeSameAs(builder);

            // The new builder has none of the old builder's registrations.
            testBase.TestSetup();
            testBase.GetService<DisposalTrackingService>().Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_ResetTestHostBuilder_WithoutTestHost_ReplacesBuilder()
        {
            using var testBase = new TestBase();
            var builder = testBase.TestHostBuilder;

            testBase.ResetTestHostBuilder();

            testBase.TestHost.Should().BeNull();
            testBase.TestHostBuilder.Should().NotBeNull();
            testBase.TestHostBuilder.Should().NotBeSameAs(builder);
        }

        /// <summary>
        /// Creates a test base whose host registers two services under the key <c>primary</c> and one under <c>secondary</c>.
        /// </summary>
        /// <returns>The test base, whose host has not been built.</returns>
        private static TestBase CreateKeyedTestBase()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.ConfigureServices(services =>
            {
                services
                    .AddKeyedSingleton<DummyBaseService, DummyScopedService>("primary")
                    .AddKeyedSingleton<DummyBaseService, BackupDummyScopedService>("primary")
                    .AddKeyedSingleton<DummyBaseService, DummyScopedService>("secondary");
            });

            return testBase;
        }

        /// <summary>
        /// Creates a test base whose host registers a <see cref="DisposalTrackingService"/> singleton and a scoped
        /// <see cref="DummyScopedService"/>.
        /// </summary>
        /// <returns>The test base, whose host has not been built.</returns>
        private static TestBase CreateTrackingTestBase()
        {
            var testBase = new TestBase();
            testBase.TestHostBuilder.ConfigureServices(services =>
            {
                services
                    .AddSingleton<DisposalTrackingService>()
                    .AddScoped<DummyScopedService>();
            });

            return testBase;
        }

    }

    #region Fakes

    /// <summary>
    /// 
    /// </summary>
    internal class TestBase : BreakdanceTestBase
    {
    }

    /// <summary>
    /// A fake class for testing methods that use the <see cref="IServiceScope"/>.
    /// </summary>
    internal class DummyScopedService : DummyBaseService
    {

    }

    /// <summary>
    /// 
    /// </summary>
    internal class BackupDummyScopedService : DummyBaseService
    {

    }

    /// <summary>
    /// 
    /// </summary>
    internal class DummyBaseService
    {

    }

    #endregion

}

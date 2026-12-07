using Bunit;
using Bunit.TestDoubles;
using CloudNimble.Breakdance.Blazor;
using CloudNimble.Breakdance.Tests.Blazor.Models;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor
{

    /// <summary>
    /// Tests the async-first lifecycle, disposal, and DI forwarding of <see cref="BlazorBreakdanceTestBase"/>.
    /// </summary>
    [TestClass]
    public class BlazorBreakdanceTestBase_LifecycleTests : BlazorBreakdanceTestBase
    {

        #region Public Methods

        /// <summary>
        /// Building the host in <see cref="CloudNimble.Breakdance.Assemblies.BreakdanceTestBase.ClassSetup"/> must still
        /// leave bUnit's <see cref="IJSRuntime"/> resolvable after <see cref="BlazorBreakdanceTestBase.TestSetup()"/>.
        /// </summary>
        [TestMethod]
        public void ClassSetup_ThenTestSetup_ResolvesIJSRuntimeFromHost()
        {
            TestHostBuilder.ConfigureServices((_, services) => services.AddSingleton<TestJavaScriptService>());
            ClassSetup();
            TestSetup();

            var service = TestHost.Services.GetRequiredService<TestJavaScriptService>();
            service.JSRuntime.Should().NotBeNull();
            service.JSRuntime.Should().BeSameAs(BUnitTestContext.JSInterop.JSRuntime);
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.DisposeAsync"/> must dispose the <see cref="BunitContext"/>.
        /// </summary>
        [TestMethod]
        public async Task DisposeAsync_DisposesBunitContext()
        {
            await TestSetupAsync();
            BUnitTestContext.Should().NotBeNull();

            await DisposeAsync();

            BUnitTestContext.Should().BeNull();
        }

        /// <summary>
        /// A keyed service registered on the <see cref="BunitContext"/> must be returned by
        /// <see cref="CloudNimble.Breakdance.Assemblies.BreakdanceTestBase.GetKeyedService{T}(string)"/>.
        /// </summary>
        [TestMethod]
        public void GetKeyedService_ReturnsServiceRegisteredOnBunitContext()
        {
            TestSetup();
            BUnitTestContext.Services.AddKeyedSingleton<DummyService>("bunit");

            GetKeyedService<DummyService>("bunit").Should().NotBeNull();
        }

        /// <summary>
        /// A keyed service registered only on the test host must still be returned through the Blazor helpers.
        /// </summary>
        [TestMethod]
        public void GetKeyedService_ReturnsServiceRegisteredOnTestHost()
        {
            TestHostBuilder.ConfigureServices((_, services) => services.AddKeyedSingleton<DummyService>("host"));
            TestSetup();

            GetKeyedService<DummyService>("host").Should().NotBeNull();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.GetServices{T}"/> must include host-only registrations, not only bUnit's collection.
        /// </summary>
        [TestMethod]
        public void GetServices_ReturnsHostOnlyRegistration()
        {
            TestHostBuilder.ConfigureServices((_, services) => services.AddSingleton<DummyService>());
            TestSetup();

            GetServices<DummyService>().Should().ContainSingle();
            GetService<NavigationManager>().Should().BeOfType<BunitNavigationManager>();
            GetServices<NavigationManager>().Should().ContainSingle();
        }

        /// <summary>
        /// Calling <see cref="BlazorBreakdanceTestBase.TestSetup()"/> must invoke <see cref="BlazorBreakdanceTestBase.TestSetupAsync()"/>.
        /// </summary>
        [TestMethod]
        public void TestSetup_DelegatesToTestSetupAsync()
        {
            var tracker = new CallTrackingBlazorTestBase();

            tracker.TestSetup();

            tracker.TestSetupCallCount.Should().Be(1);
            tracker.TestSetupAsyncCallCount.Should().Be(1);
            tracker.BUnitTestContext.Should().NotBeNull();

            tracker.TestTearDown();
        }

        /// <summary>
        /// A second <see cref="BlazorBreakdanceTestBase.TestSetupAsync()"/> must dispose the previous <see cref="BunitContext"/>.
        /// </summary>
        [TestMethod]
        public async Task TestSetupAsync_DisposesPreviousBunitContext()
        {
            await TestSetupAsync();
            var first = BUnitTestContext;
            var probe = RegisterDisposeProbe();

            await TestSetupAsync();

            BUnitTestContext.Should().NotBeNull().And.NotBeSameAs(first);
            probe.Disposed.Should().BeTrue();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.TestSetupAsync()"/> must create the <see cref="BunitContext"/> and wire fallback DI.
        /// </summary>
        [TestMethod]
        public async Task TestSetupAsync_CreatesBunitContext()
        {
            TestHost.Should().BeNull();
            BUnitTestContext.Should().BeNull();

            await TestSetupAsync();

            TestHost.Should().NotBeNull();
            BUnitTestContext.Should().NotBeNull();
            GetService<NavigationManager>().Should().BeOfType<BunitNavigationManager>();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.TestTearDownAsync()"/> must dispose and clear the <see cref="BunitContext"/>.
        /// </summary>
        [TestMethod]
        public async Task TestTearDownAsync_DisposesBunitContext()
        {
            await TestSetupAsync();
            var probe = RegisterDisposeProbe();

            await TestTearDownAsync();

            BUnitTestContext.Should().BeNull();
            probe.Disposed.Should().BeTrue();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Registers a disposable probe on the current bUnit container so teardown can be observed.
        /// </summary>
        /// <returns>The probe instance owned by the container.</returns>
        private DisposeProbe RegisterDisposeProbe()
        {
            BUnitTestContext.Services.AddSingleton<DisposeProbe>();
            return BUnitTestContext.Services.GetRequiredService<DisposeProbe>();
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records whether bUnit disposed it with the <see cref="BunitContext"/>.
        /// </summary>
        private sealed class DisposeProbe : IDisposable, IAsyncDisposable
        {

            public bool Disposed { get; private set; }

            public void Dispose() => Disposed = true;

            public ValueTask DisposeAsync()
            {
                Disposed = true;
                return ValueTask.CompletedTask;
            }

        }

        /// <summary>
        /// Counts calls so the async-first chain can be asserted without recursion.
        /// </summary>
        private sealed class CallTrackingBlazorTestBase : BlazorBreakdanceTestBase
        {

            public int TestSetupAsyncCallCount { get; private set; }

            public int TestSetupCallCount { get; private set; }

            public override void TestSetup()
            {
                TestSetupCallCount++;
                base.TestSetup();
            }

            public override async Task TestSetupAsync()
            {
                TestSetupAsyncCallCount++;
                await base.TestSetupAsync().ConfigureAwait(false);
            }

        }

        #endregion

    }

}

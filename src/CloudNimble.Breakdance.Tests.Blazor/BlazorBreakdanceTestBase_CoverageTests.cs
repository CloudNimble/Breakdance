using Bunit;
using CloudNimble.Breakdance.Blazor;
using CloudNimble.Breakdance.Blazor.Components;
using CloudNimble.Breakdance.Tests.Blazor.Models;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor
{

    /// <summary>
    /// Covers remaining branches on <see cref="BlazorBreakdanceTestBase"/>.
    /// </summary>
    [TestClass]
    public class BlazorBreakdanceTestBase_CoverageTests : BlazorBreakdanceTestBase
    {

        #region Public Methods

        /// <summary>
        /// Helpers that need the bUnit context must throw before <see cref="BlazorBreakdanceTestBase.TestSetup()"/>.
        /// </summary>
        [TestMethod]
        public void Helpers_BeforeTestSetup_ThrowInvalidOperationException()
        {
            Action js = () => _ = JSInterop;
            Action nav = () => _ = Navigation;
            Action auth = () => AddAuthorization();
            Action state = () => AddPersistentComponentState();
            Action renderInfo = () => SetRendererInfo("Server", true);
            Action clock = () => SetTimeProvider(TimeProvider.System);
            Action notFound = NotFound;
            Action navigate = () => NavigateTo("/x");
            Action refresh = () => Refresh();
            Action last = () => _ = LastNavigation;
            Action history = () => _ = NavigationHistory;
            Action render = () => Render<RendererInfoPlaceholder>();

            js.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            nav.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            auth.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            state.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            renderInfo.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            clock.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            notFound.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            navigate.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            refresh.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            last.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            history.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            render.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
        }

        /// <summary>
        /// Resolving <see cref="IJSRuntime"/> from the host before setup must throw.
        /// </summary>
        [TestMethod]
        public void HostIJSRuntime_BeforeTestSetup_Throws()
        {
            ClassSetup();

            Action act = () => TestHost.Services.GetService(typeof(IJSRuntime));

            act.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.GetKeyedService{T}(string)"/> must reject a missing key.
        /// </summary>
        [TestMethod]
        public void GetKeyedService_BlankKey_Throws()
        {
            TestSetup();

            Action act = () => GetKeyedService<DummyService>(" ");

            act.Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.GetKeyedServices{T}(string)"/> must reject a missing key.
        /// </summary>
        [TestMethod]
        public void GetKeyedServices_BlankKey_Throws()
        {
            TestSetup();

            Action act = () => GetKeyedServices<DummyService>(null);

            act.Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// Keyed lookups before setup must fall through to the unbuilt host and return empty.
        /// </summary>
        [TestMethod]
        public void GetKeyedService_BeforeSetup_ReturnsNull()
        {
            GetKeyedService<DummyService>("any").Should().BeNull();
            GetKeyedServices<DummyService>("any").Should().BeEmpty();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.GetKeyedServices{T}(string)"/> must return host registrations when bUnit has none.
        /// </summary>
        [TestMethod]
        public void GetKeyedServices_FallsBackToHost()
        {
            TestHostBuilder.ConfigureServices((_, services) => services.AddKeyedSingleton<DummyService>("host"));
            TestSetup();

            GetKeyedServices<DummyService>("host").Should().ContainSingle();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.GetKeyedServices{T}(string)"/> must prefer bUnit when it has a keyed registration.
        /// </summary>
        [TestMethod]
        public void GetKeyedServices_PrefersBunitRegistration()
        {
            TestSetup();
            BUnitTestContext.Services.AddKeyedSingleton<DummyService>("bunit");

            GetKeyedServices<DummyService>("bunit").Should().ContainSingle();
        }

        /// <summary>
        /// Service lookups before setup must use the unbuilt host and return empty.
        /// </summary>
        [TestMethod]
        public void GetService_BeforeSetup_ReturnsNull()
        {
            GetService<DummyService>().Should().BeNull();
            GetServices<DummyService>().Should().BeEmpty();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.SetRendererInfo(RendererInfo)"/> must accept a <see cref="RendererInfo"/> instance.
        /// </summary>
        [TestMethod]
        public void SetRendererInfo_WithRendererInfo_AppliesTheValue()
        {
            TestSetup();
            SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

            var cut = Render<RendererInfoComponent>();

            cut.Markup.Should().Be("interactive");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.TestSetup(JSRuntimeMode)"/> must honor Strict mode.
        /// </summary>
        [TestMethod]
        public void TestSetup_WithStrictMode_SetsJSInteropMode()
        {
            TestSetup(JSRuntimeMode.Strict);

            JSInterop.Mode.Should().Be(JSRuntimeMode.Strict);
        }

        /// <summary>
        /// Synchronous teardown must clear the bUnit context.
        /// </summary>
        [TestMethod]
        public void TestTearDown_ClearsBunitContext()
        {
            TestSetup();

            TestTearDown();

            BUnitTestContext.Should().BeNull();
        }

        /// <summary>
        /// Synchronous <see cref="IDisposable.Dispose"/> must dispose a live bUnit context.
        /// </summary>
        [TestMethod]
        public void Dispose_DisposesLiveBunitContext()
        {
            TestSetup();

            Dispose();

            BUnitTestContext.Should().BeNull();
        }

        /// <summary>
        /// Teardown with no context must be a no-op.
        /// </summary>
        [TestMethod]
        public async Task TestTearDownAsync_WithoutSetup_DoesNotThrow()
        {
            Func<Task> act = () => TestTearDownAsync();

            await act.Should().NotThrowAsync();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.AddAuthorization(System.Collections.Generic.IEnumerable{Claim})"/> must reject a null claims sequence.
        /// </summary>
        [TestMethod]
        public void AddAuthorization_NullClaims_Throws()
        {
            TestSetup();

            Action act = () => AddAuthorization(null);

            act.Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.SetTimeProvider"/> must reject a null clock.
        /// </summary>
        [TestMethod]
        public void SetTimeProvider_Null_Throws()
        {
            TestSetup();

            Action act = () => SetTimeProvider(null);

            act.Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.SetRendererInfo(string, bool)"/> must reject a blank renderer name.
        /// </summary>
        [TestMethod]
        public void SetRendererInfo_BlankName_Throws()
        {
            TestSetup();

            Action act = () => SetRendererInfo(" ", true);

            act.Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// The parameter-builder <see cref="BlazorBreakdanceTestBase.Render{TComponent}(Action{ComponentParameterCollectionBuilder{TComponent}})"/>
        /// overload must render the component.
        /// </summary>
        [TestMethod]
        public void Render_WithParameterBuilder_RendersTheComponent()
        {
            TestSetup();

            var cut = Render<RendererInfoComponent>(_ => { });

            cut.Markup.Should().Be("interactive");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.AddAuthorization(System.Collections.Generic.IEnumerable{Claim})"/> with no claims
        /// still authenticates a default user.
        /// </summary>
        [TestMethod]
        public void AddAuthorization_EmptyClaims_AuthenticatesDefaultUser()
        {
            TestSetup();
            AddAuthorization([]);

            var cut = Render<AuthStatusComponent>();

            cut.Instance.IsAuthenticated.Should().BeTrue();
            cut.Instance.UserName.Should().Be("BreakdanceTests");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.GetKeyedService{T}(string)"/> must reject a null key.
        /// </summary>
        [TestMethod]
        public void GetKeyedService_NullKey_Throws()
        {
            TestSetup();

            Action act = () => GetKeyedService<DummyService>(null);

            act.Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// A keyed lookup that exists on neither container must return <see langword="null"/> after setup.
        /// </summary>
        [TestMethod]
        public void GetKeyedService_MissingKey_ReturnsNull()
        {
            TestSetup();

            GetKeyedService<DummyService>("missing").Should().BeNull();
        }

        /// <summary>
        /// When no Name claim is present, the NameIdentifier claim is used as the authorized user name.
        /// </summary>
        [TestMethod]
        public void AddAuthorization_NameIdentifier_IsTheUserName()
        {
            TestSetup();
            AddAuthorization([new Claim(ClaimTypes.NameIdentifier, "user-42")]);

            var cut = Render<AuthStatusComponent>();

            cut.Instance.IsAuthenticated.Should().BeTrue();
            cut.Instance.UserName.Should().Be("user-42");
        }

        /// <summary>
        /// The forwarding <see cref="TimeProvider"/> must delegate timestamp and timer APIs to the inner clock.
        /// </summary>
        [TestMethod]
        public void SetTimeProvider_ForwardsTimestampAndTimerApis()
        {
            TestSetup();
            var clock = TimeProvider.System;
            SetTimeProvider(clock);

            var provider = GetService<TimeProvider>();
            provider.LocalTimeZone.Should().Be(clock.LocalTimeZone);
            provider.TimestampFrequency.Should().Be(clock.TimestampFrequency);
            provider.GetTimestamp().Should().BeGreaterThan(0);
            using var timer = provider.CreateTimer(static _ => { }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            timer.Should().NotBeNull();
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Placeholder used only to name <see cref="BlazorBreakdanceTestBase.Render{TComponent}()"/> in a before-setup throw.
        /// </summary>
        private sealed class RendererInfoPlaceholder : ComponentBase
        {
        }

        #endregion

    }

}

using Bunit;
using CloudNimble.Breakdance.Blazor;
using CloudNimble.Breakdance.Blazor.Components;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor
{

    /// <summary>
    /// Tests the .NET 10/11 helpers on <see cref="BlazorBreakdanceTestBase"/>.
    /// </summary>
    [TestClass]
    public class BlazorBreakdanceTestBase_HelpersTests : BlazorBreakdanceTestBase
    {

        #region Public Methods

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.AddAuthorization()"/> must make cascading authentication available to a component.
        /// </summary>
        [TestMethod]
        public void AddAuthorization_Default_RendersAnonymous()
        {
            TestSetup();
            AddAuthorization();

            var cut = Render<AuthStatusComponent>();

            cut.Markup.Should().Contain("anonymous");
            cut.Instance.IsAuthenticated.Should().BeFalse();
        }

        /// <summary>
        /// Rendering <see cref="AuthStatusComponent"/> without authorization must stay anonymous.
        /// </summary>
        [TestMethod]
        public void AuthStatusComponent_WithoutAuthorization_RendersAnonymous()
        {
            TestSetup();

            var cut = Render<AuthStatusComponent>();

            cut.Markup.Should().Be("anonymous");
            cut.Instance.IsAuthenticated.Should().BeFalse();
            cut.Instance.UserName.Should().BeEmpty();
        }

        /// <summary>
        /// A cascading principal with no identity must render as anonymous.
        /// </summary>
        [TestMethod]
        public void AuthStatusComponent_PrincipalWithoutIdentity_RendersAnonymous()
        {
            TestSetup();
            BUnitTestContext.RenderTree.Add<CascadingValue<Task<AuthenticationState>>>(parameters =>
                parameters.Add(p => p.Value, Task.FromResult(new AuthenticationState(new ClaimsPrincipal()))));

            var cut = Render<AuthStatusComponent>();

            cut.Markup.Should().Be("anonymous");
            cut.Instance.IsAuthenticated.Should().BeFalse();
            cut.Instance.UserName.Should().BeEmpty();
        }

        /// <summary>
        /// Claims passed to <see cref="BlazorBreakdanceTestBase.AddAuthorization(System.Collections.Generic.IEnumerable{Claim})"/>
        /// must flow into Blazor's authentication state, not <see cref="System.Threading.Thread.CurrentPrincipal"/>.
        /// </summary>
        [TestMethod]
        public void AddAuthorization_WithClaims_RendersTheAuthenticatedUser()
        {
            TestSetup();
            AddAuthorization(
            [
                new Claim(ClaimTypes.Name, "ada"),
                new Claim(ClaimTypes.Role, "admin")
            ]);

            var cut = Render<AuthStatusComponent>();

            cut.Markup.Should().Contain("hello ada");
            cut.Instance.IsAuthenticated.Should().BeTrue();
            cut.Instance.UserName.Should().Be("ada");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.AddPersistentComponentState"/> must seed state that a component restores.
        /// </summary>
        [TestMethod]
        public void AddPersistentComponentState_RestoresPersistedMessage()
        {
            TestSetup();
            var state = AddPersistentComponentState();
            state.Persist(PersistentMessageComponent.PersistenceKey, "from-prerender");

            var cut = Render<PersistentMessageComponent>();

            cut.Markup.Should().Be("from-prerender");
            cut.Instance.Message.Should().Be("from-prerender");
        }

        /// <summary>
        /// With no seeded state, <see cref="PersistentMessageComponent"/> must keep its fresh message and persist it on request.
        /// </summary>
        [TestMethod]
        public void PersistentMessageComponent_WithoutSeed_PersistsTheFreshMessage()
        {
            TestSetup();
            var state = AddPersistentComponentState();

            var cut = Render<PersistentMessageComponent>();
            cut.Markup.Should().Be("fresh");

            state.TriggerOnPersisting();
            state.TryTake<string>(PersistentMessageComponent.PersistenceKey, out var saved).Should().BeTrue();
            saved.Should().Be("fresh");
        }

        /// <summary>
        /// A keyed service registered on the bUnit container must inject into a component via <c>[Inject(Key)]</c>.
        /// </summary>
        [TestMethod]
        public void KeyedService_InjectsIntoComponent()
        {
            TestSetup();
            BUnitTestContext.Services.AddKeyedSingleton<DummyService>(KeyedCatalogComponent<DummyService>.ServiceKey);

            var cut = Render<KeyedCatalogComponent<DummyService>>();

            cut.Markup.Should().Be("catalog");
            cut.Instance.Catalog.Should().NotBeNull();
        }

        /// <summary>
        /// A missing keyed registration must render as missing instead of throwing.
        /// </summary>
        [TestMethod]
        public void KeyedCatalogComponent_MissingKey_RendersMissing()
        {
            TestSetup();

            var cut = Render<KeyedCatalogComponent<DummyService>>();

            cut.Markup.Should().Be("missing");
            cut.Instance.Catalog.Should().BeNull();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.JSInterop"/> in Strict mode must reject an unplanned
        /// <see cref="IJSRuntime.InvokeConstructorAsync(string, object[])"/>.
        /// </summary>
        [TestMethod]
        public void JSInterop_StrictMode_RequiresSetupForInvokeConstructorAsync()
        {
            TestSetup(JSRuntimeMode.Strict);

            Action act = () => Render<JsConstructorComponent>();

            act.Should().Throw<JSRuntimeUnhandledInvocationException>().WithMessage($"*InvokeConstructorAsync*{JsConstructorComponent.ConstructorIdentifier}*");
        }

        /// <summary>
        /// Loose JSInterop is the default and must handle a constructor call without a planned setup.
        /// </summary>
        [TestMethod]
        public void JSInterop_LooseMode_HandlesConstructorCallWithoutSetup()
        {
            TestSetup();

            var cut = Render<JsConstructorComponent>();

            cut.Instance.Created.Should().NotBeNull();
            JSInterop.VerifyInvoke(JsConstructorComponent.ConstructorIdentifier);
            JSInterop.Mode.Should().Be(JSRuntimeMode.Loose);

            cut.Render();
            JSInterop.Invocations[JsConstructorComponent.ConstructorIdentifier].Should().ContainSingle();
        }

        /// <summary>
        /// A disconnected JS runtime must leave <see cref="JsConstructorComponent.Created"/> unset.
        /// </summary>
        [TestMethod]
        public void JsConstructorComponent_DisconnectedRuntime_LeavesCreatedUnset()
        {
            TestSetup();
            BUnitTestContext.Services.AddSingleton<IJSRuntime>(new DisconnectedJSRuntime());

            var cut = Render<JsConstructorComponent>();

            cut.Instance.Created.Should().BeNull();
            cut.Markup.Should().Be("none");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.NotFound"/> must invoke <see cref="NavigationManager.NotFound"/> without throwing.
        /// </summary>
        [TestMethod]
        public void NotFound_DoesNotThrow()
        {
            TestSetup();

            Action act = NotFound;

            act.Should().NotThrow();
        }

        /// <summary>
        /// A component that calls <see cref="NavigationManager.NotFound"/> must render under the bUnit navigation manager.
        /// </summary>
        [TestMethod]
        public void Navigation_NotFound_FromComponent_DoesNotThrow()
        {
            TestSetup();

            Action act = () => Render<NotFoundComponent>();

            act.Should().NotThrow();
            Navigation.Should().BeOfType<Bunit.TestDoubles.BunitNavigationManager>();
        }

        /// <summary>
        /// Default setup must present an interactive Server <see cref="RendererInfo"/> so components can render.
        /// </summary>
        [TestMethod]
        public void SetRendererInfo_Default_IsInteractiveServer()
        {
            TestSetup();

            var cut = Render<RendererInfoComponent>();

            cut.Markup.Should().Be("interactive");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.SetRendererInfo(string, bool)"/> must drive static SSR branches.
        /// </summary>
        [TestMethod]
        public void SetRendererInfo_Static_RendersTheStaticBranch()
        {
            TestSetup();
            SetRendererInfo("Static", isInteractive: false);

            var cut = Render<RendererInfoComponent>();

            cut.Markup.Should().Be("static");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.SetTimeProvider"/> must be the clock a component injects.
        /// </summary>
        [TestMethod]
        public void SetTimeProvider_IsInjectedIntoComponent()
        {
            TestSetup();
            var clock = new FrozenTimeProvider(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
            SetTimeProvider(clock);

            var cut = Render<TimeProviderComponent>();

            cut.Markup.Should().StartWith("2026-06-01T12:00:00");
            GetService<TimeProvider>().GetUtcNow().Should().Be(clock.GetUtcNow());
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// An <see cref="IJSRuntime"/> that throws <see cref="JSDisconnectedException"/> on every call.
        /// </summary>
        private sealed class DisconnectedJSRuntime : IJSRuntime
        {

            public ValueTask<IJSObjectReference> InvokeConstructorAsync(string identifier, object[] args) =>
                ValueTask.FromException<IJSObjectReference>(new JSDisconnectedException("disconnected"));

            public ValueTask<IJSObjectReference> InvokeConstructorAsync(string identifier, CancellationToken cancellationToken, object[] args) =>
                ValueTask.FromException<IJSObjectReference>(new JSDisconnectedException("disconnected"));

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object[] args) =>
                ValueTask.FromException<TValue>(new JSDisconnectedException("disconnected"));

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object[] args) =>
                ValueTask.FromException<TValue>(new JSDisconnectedException("disconnected"));

        }

        /// <summary>
        /// A <see cref="TimeProvider"/> that always returns a fixed UTC instant.
        /// </summary>
        private sealed class FrozenTimeProvider : TimeProvider
        {

            private readonly DateTimeOffset utcNow;

            public FrozenTimeProvider(DateTimeOffset utcNow)
            {
                this.utcNow = utcNow;
            }

            public override DateTimeOffset GetUtcNow() => utcNow;

        }

        #endregion

    }

}

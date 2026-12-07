using CloudNimble.Breakdance.Blazor.Headless;
using CloudNimble.Breakdance.Tests.Blazor.Headless.Components;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// Circuit wait, host wiring, and probe tests for <see cref="BlazorHeadlessBreakdanceTestBase"/>.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BlazorHeadlessBreakdanceTestBaseCircuitTests : BlazorHeadlessBreakdanceTestBase<App>
    {

        #region Public Methods

        /// <summary>
        /// Starts Kestrel and waits until the circuit is interactive.
        /// </summary>
        [TestInitialize]
        public Task SetupAsync() => TestSetupAsync();

        /// <summary>
        /// Stops the host and page session.
        /// </summary>
        [TestCleanup]
        public Task TearDownAsync() => TestTearDownAsync();

        /// <summary>
        /// Clicking an in-app link must reach the other page through enhanced navigation.
        /// </summary>
        [TestMethod]
        public async Task ClickAsync_InAppLink_Navigates()
        {
            await ClickAsync("#other-page");
            await ShouldBeOnAsync("/other");
            await ShouldSeeAsync("[data-page='other']");
        }

        /// <summary>
        /// <see cref="BlazorHeadlessBreakdanceTestBase.AfterPageActionAsync"/> waits when a new circuit opens.
        /// </summary>
        [TestMethod]
        public async Task AfterPageActionAsync_NewCircuit_Waits()
        {
            CircuitSettlePumps = 0;
            OnPageActionStarting();
            CircuitProbe.OpenedIds.Add("forced");
            await AfterPageActionAsync(default);
            Circuit.ShouldHaveOpened();
        }

        /// <summary>
        /// A click that does not dispatch circuit events must still complete.
        /// </summary>
        [TestMethod]
        public async Task ClickAsync_NoopLink_CompletesWithoutNewEvents()
        {
            await ClickAsync("#hover-demo");
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// <see cref="CircuitProbe.Snapshot"/> copies opened, closed, and inbound counts.
        /// </summary>
        [TestMethod]
        public void CircuitProbe_Snapshot_CopiesCounters()
        {
            var snapshot = CircuitProbe.Snapshot();
            snapshot.Opened.Should().NotBeEmpty();
            snapshot.Inbound.Should().Be(CircuitProbe.InboundActivities);
            snapshot.Closed.Should().Equal(CircuitProbe.ClosedIds);
        }

        /// <summary>
        /// <see cref="BlazorHeadlessBreakdanceTestBase.WaitUntilInteractiveAsync"/> succeeds after setup.
        /// </summary>
        [TestMethod]
        public async Task WaitUntilInteractiveAsync_AfterSetup_Completes()
        {
            CircuitSettlePumps = 0;
            await WaitUntilInteractiveAsync();
            Circuit.ShouldHaveOpened();
        }

        /// <summary>
        /// Waiting for a circuit that never opens must dump state and throw.
        /// </summary>
        [TestMethod]
        public async Task WaitForCircuitAsync_Timeout_Throws()
        {
            CircuitReadyMaxPumps = 2;
            CircuitSettlePumps = 20;
            await FluentActions.Awaiting(() => WaitForCircuitAsync(CircuitProbe.OpenedIds.Count))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*did not become ready*");
        }

        /// <summary>
        /// Inbound readiness is required after the first circuit.
        /// </summary>
        [TestMethod]
        public async Task WaitForCircuitAsync_InboundNotReady_TimesOut()
        {
            await ReloadAsync();
            CircuitProbe.OpenedIds.Count.Should().BeGreaterThan(1);
            CircuitReadyMaxPumps = 3;
            CircuitSettlePumps = 0;
            CircuitReadyMinimumInbound = int.MaxValue;
            await FluentActions.Awaiting(() => WaitForCircuitAsync(CircuitProbe.OpenedIds.Count - 1))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*did not become ready*");
        }

        /// <summary>
        /// <see cref="BlazorHeadlessBreakdanceTestBase.RootComponentType"/> is the generic argument.
        /// </summary>
        [TestMethod]
        public void RootComponentType_IsApp()
        {
            RootComponentType.Should().Be(typeof(App));
        }

        #endregion

    }

    /// <summary>
    /// Host wiring without a root component.
    /// </summary>
    [TestClass]
    public class BlazorHeadlessBreakdanceTestBaseRootTests
    {

        #region Public Methods

        /// <summary>
        /// Setup without <see cref="BlazorHeadlessBreakdanceTestBase.UseRootComponent{TRoot}"/> must fail first.
        /// </summary>
        [TestMethod]
        public async Task TestSetupAsync_WithoutRoot_Throws()
        {
            using var sut = new BlazorHeadlessBreakdanceTestBase();
            await FluentActions.Awaiting(() => sut.TestSetupAsync())
                .Should().ThrowAsync<ArgumentNullException>();
        }

        /// <summary>
        /// <see cref="BlazorHeadlessBreakdanceTestBase{TRoot}"/> registers the root in the constructor.
        /// </summary>
        [TestMethod]
        public void OfT_Constructor_SetsRoot()
        {
            using var sut = new BlazorHeadlessBreakdanceTestBase<App>();
            sut.RootComponentType.Should().Be(typeof(App));
            sut.ApplicationName.Should().Be(typeof(App).Assembly.GetName().Name);
        }

        /// <summary>
        /// <see cref="CircuitProbe.RecordInbound"/> increments the inbound counter.
        /// </summary>
        [TestMethod]
        public void CircuitProbe_RecordInbound_Increments()
        {
            var probe = new CircuitProbe();
            probe.InboundActivities.Should().Be(0);
            probe.RecordInbound();
            probe.InboundActivities.Should().Be(1);
            probe.Snapshot().Inbound.Should().Be(1);
        }

        /// <summary>
        /// <see cref="TrackingCircuitHandler"/> records open, close, and inbound activity.
        /// </summary>
        [TestMethod]
        public async Task TrackingCircuitHandler_RecordsLifetime()
        {
            var probe = new CircuitProbe();
            var handler = new TrackingCircuitHandler(probe);
            var inbound = handler.CreateInboundActivityHandler(_ => Task.CompletedTask);
            await inbound(null!);
            probe.InboundActivities.Should().Be(1);

            var circuit = CreateCircuit("circuit-1");
            await handler.OnCircuitOpenedAsync(circuit, default);
            await handler.OnCircuitClosedAsync(circuit, default);
            probe.OpenedIds.Should().Contain("circuit-1");
            probe.ClosedIds.Should().Contain("circuit-1");
        }

        /// <summary>
        /// Builds a <see cref="Circuit"/> with an identifier, without a live CircuitHost.
        /// </summary>
        /// <param name="id">Circuit id.</param>
        /// <returns>The circuit.</returns>
        private static Circuit CreateCircuit(string id)
        {
            var assembly = typeof(Circuit).Assembly;
            var circuitIdType = assembly.GetType("Microsoft.AspNetCore.Components.Server.Circuits.CircuitId")!;
            var circuitId = Activator.CreateInstance(circuitIdType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, binder: null, args: ["secret", id], culture: null)!;
            var hostType = assembly.GetType("Microsoft.AspNetCore.Components.Server.Circuits.CircuitHost")!;
            var host = RuntimeHelpers.GetUninitializedObject(hostType);
            hostType.GetField("<CircuitId>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(host, circuitId);
            var circuit = (Circuit)RuntimeHelpers.GetUninitializedObject(typeof(Circuit));
            typeof(Circuit).GetField("_circuitHost", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(circuit, host);
            return circuit;
        }

        #endregion

    }

    /// <summary>
    /// Failure paths on <see cref="CircuitAssertions"/>.
    /// </summary>
    [TestClass]
    public class CircuitAssertionsFailureTests
    {

        #region Public Methods

        /// <summary>
        /// An empty probe fails <see cref="CircuitAssertions.ShouldHaveOpened"/>.
        /// </summary>
        [TestMethod]
        public void ShouldHaveOpened_WhenEmpty_Throws()
        {
            var assertions = new CircuitAssertions(new CircuitProbe());
            Action act = () => assertions.ShouldHaveOpened();
            act.Should().Throw<InvalidOperationException>().WithMessage("*circuit*opened*");
        }

        /// <summary>
        /// A zero inbound count fails the default event check.
        /// </summary>
        [TestMethod]
        public void ShouldHaveHandledEvents_WhenNone_Throws()
        {
            var assertions = new CircuitAssertions(new CircuitProbe());
            Action act = () => assertions.ShouldHaveHandledEvents();
            act.Should().Throw<InvalidOperationException>().WithMessage("*inbound*");
        }

        /// <summary>
        /// A delta below the floor fails the previous-inbound check.
        /// </summary>
        [TestMethod]
        public void ShouldHaveHandledEvents_PreviousInbound_ThrowsWhenShort()
        {
            var probe = new CircuitProbe();
            probe.RecordInbound();
            var assertions = new CircuitAssertions(probe);
            Action act = () => assertions.ShouldHaveHandledEvents(1, 1);
            act.Should().Throw<InvalidOperationException>().WithMessage("*since 1*");
        }

        /// <summary>
        /// A delta at the floor succeeds and returns this instance.
        /// </summary>
        [TestMethod]
        public void ShouldHaveHandledEvents_PreviousInbound_Succeeds()
        {
            var probe = new CircuitProbe();
            probe.RecordInbound();
            probe.RecordInbound();
            var assertions = new CircuitAssertions(probe);
            assertions.ShouldHaveHandledEvents(1, 1).Should().BeSameAs(assertions);
            assertions.ShouldHaveHandledEvents(2).Should().BeSameAs(assertions);
        }

        /// <summary>
        /// Negative <c>atLeast</c> on the two-argument overload must be rejected.
        /// </summary>
        [TestMethod]
        public void ShouldHaveHandledEvents_NegativeAtLeastOnDelta_Throws()
        {
            var assertions = new CircuitAssertions(new CircuitProbe());
            Action act = () => assertions.ShouldHaveHandledEvents(0, -1);
            act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("atLeast");
        }

        /// <summary>
        /// Opened ids make <see cref="CircuitAssertions.ShouldHaveOpened"/> succeed.
        /// </summary>
        [TestMethod]
        public void ShouldHaveOpened_WhenOpened_Succeeds()
        {
            var probe = new CircuitProbe();
            probe.OpenedIds.Add("circuit-1");
            var assertions = new CircuitAssertions(probe);
            assertions.ShouldHaveOpened().Should().BeSameAs(assertions);
        }

        #endregion

    }

}

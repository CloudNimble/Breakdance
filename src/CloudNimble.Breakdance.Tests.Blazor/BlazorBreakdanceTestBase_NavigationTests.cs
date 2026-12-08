using Bunit.TestDoubles;
using CloudNimble.Breakdance.Blazor;
using CloudNimble.Breakdance.Blazor.Components;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace CloudNimble.Breakdance.Tests.Blazor
{

    /// <summary>
    /// Tests enhanced navigation helpers on <see cref="BlazorBreakdanceTestBase"/>.
    /// </summary>
    [TestClass]
    public class BlazorBreakdanceTestBase_NavigationTests : BlazorBreakdanceTestBase
    {

        #region Public Methods

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.LastNavigation"/> must throw when nothing has been navigated.
        /// </summary>
        [TestMethod]
        public void LastNavigation_WithoutNavigateTo_Throws()
        {
            TestSetup();

            Action act = () => _ = LastNavigation;

            act.Should().Throw<InvalidOperationException>().WithMessage("*navigat*");
        }

        /// <summary>
        /// Default <see cref="BlazorBreakdanceTestBase.NavigateTo(string)"/> must record enhanced navigation (ForceLoad is false).
        /// </summary>
        [TestMethod]
        public void NavigateTo_Default_IsEnhancedNavigation()
        {
            TestSetup();

            NavigateTo("/orders");

            LastNavigation.Uri.Should().Be("/orders");
            LastNavigation.Options.ForceLoad.Should().BeFalse();
            LastNavigation.Options.ReplaceHistoryEntry.Should().BeFalse();
            LastNavigation.State.Should().Be(NavigationState.Succeeded);
            NavigationHistory.Should().ContainSingle();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.NavigateTo(string, bool)"/> with forceLoad must record a full-page load.
        /// </summary>
        [TestMethod]
        public void NavigateTo_ForceLoad_BypassesEnhancedNavigation()
        {
            TestSetup();

            NavigateTo("/orders", forceLoad: true);

            LastNavigation.Uri.Should().Be("/orders");
            LastNavigation.Options.ForceLoad.Should().BeTrue();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.NavigateTo(string, NavigationOptions)"/> must replace history and keep entry state.
        /// </summary>
        [TestMethod]
        public void NavigateTo_ReplaceHistory_KeepsASingleEntryWithState()
        {
            TestSetup();
            NavigateTo("/first");

            NavigateTo("/second", new NavigationOptions
            {
                ReplaceHistoryEntry = true,
                HistoryEntryState = "from-login"
            });

            NavigationHistory.Should().ContainSingle();
            LastNavigation.Uri.Should().Be("/second");
            LastNavigation.Options.ReplaceHistoryEntry.Should().BeTrue();
            LastNavigation.Options.HistoryEntryState.Should().Be("from-login");
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.NavigateTo(string)"/> must reject a blank URI.
        /// </summary>
        [TestMethod]
        public void NavigateTo_BlankUri_Throws()
        {
            TestSetup();

            Action act = () => NavigateTo(" ");

            act.Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.NavigateTo(string, NavigationOptions)"/> must reject a blank URI.
        /// </summary>
        [TestMethod]
        public void NavigateTo_Options_BlankUri_Throws()
        {
            TestSetup();

            Action act = () => NavigateTo(" ", new NavigationOptions());

            act.Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// A probe that navigates with ForceLoad must show up as a full-page load in <see cref="BlazorBreakdanceTestBase.LastNavigation"/>.
        /// </summary>
        [TestMethod]
        public void NavigateToComponent_ForceLoad_IsRecorded()
        {
            TestSetup();

            Render<NavigateToComponent>(parameters => parameters
                .Add(c => c.Uri, "/external")
                .Add(c => c.ForceLoad, true));

            LastNavigation.Uri.Should().Be("/external");
            LastNavigation.Options.ForceLoad.Should().BeTrue();
        }

        /// <summary>
        /// A probe that navigates with default options must use enhanced navigation.
        /// </summary>
        [TestMethod]
        public void NavigateToComponent_Default_IsEnhancedNavigation()
        {
            TestSetup();

            Render<NavigateToComponent>();

            LastNavigation.Uri.Should().Be(NavigateToComponent.DefaultUri);
            LastNavigation.Options.ForceLoad.Should().BeFalse();
        }

        /// <summary>
        /// <see cref="BlazorBreakdanceTestBase.Refresh()"/> follows <see cref="NavigationManager.Refresh(bool)"/>:
        /// it always force-loads and replaces the current history entry.
        /// </summary>
        [TestMethod]
        public void Refresh_AlwaysForceLoadsAndReplacesHistory()
        {
            TestSetup();
            NavigateTo("/orders");

            Refresh();

            LastNavigation.Options.ForceLoad.Should().BeTrue();
            LastNavigation.Options.ReplaceHistoryEntry.Should().BeTrue();
        }

        /// <summary>
        /// Passing <c>forceLoad: true</c> to <see cref="BlazorBreakdanceTestBase.Refresh(bool)"/> still force-loads,
        /// matching the runtime.
        /// </summary>
        [TestMethod]
        public void Refresh_ForceLoadArgument_StillForceLoads()
        {
            TestSetup();
            NavigateTo("/orders");

            Refresh(forceLoad: true);

            LastNavigation.Options.ForceLoad.Should().BeTrue();
            LastNavigation.Options.ReplaceHistoryEntry.Should().BeTrue();
        }

        #endregion

    }

}

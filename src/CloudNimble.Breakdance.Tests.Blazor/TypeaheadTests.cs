using Bunit;
using CloudNimble.Breakdance.Blazor;
using CloudNimble.Breakdance.Tests.Blazor.Components;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;

namespace CloudNimble.Breakdance.Tests.Blazor
{

    /// <summary>
    /// Drives the sample <see cref="Typeahead"/> the way a vendor would: type, wait for async results, click a match.
    /// </summary>
    [TestClass]
    public class TypeaheadTests : BlazorBreakdanceTestBase
    {

        #region Fields

        private static readonly IReadOnlyList<string> Fruit = ["Apple", "Apricot", "Banana", "Blueberry", "Cherry"];

        private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(25);

        #endregion

        #region Public Methods

        /// <summary>
        /// Creates the bUnit context for each test.
        /// </summary>
        [TestInitialize]
        public void Setup() => TestSetup();

        /// <summary>
        /// Disposes the bUnit context after each test.
        /// </summary>
        [TestCleanup]
        public void TearDown() => TestTearDown();

        /// <summary>
        /// Clicking a suggestion must select it, close the list, and raise <see cref="Typeahead.SelectedChanged"/>.
        /// </summary>
        [TestMethod]
        public void ClickingASuggestion_SelectsItAndClosesTheList()
        {
            var selected = string.Empty;
            var cut = RenderTypeahead(value => selected = value);

            cut.Find("input").Input(new ChangeEventArgs { Value = "ap" });

            // Wait for the rendered option, not only the state: the click needs the element the debounced render adds.
            cut.WaitForElement("[data-option='Apple']").Click();

            cut.WaitForAssertion(() =>
            {
                cut.Instance.Selected.Should().Be("Apple");
                selected.Should().Be("Apple");
                cut.Find("[data-selected]").TextContent.Should().Be("Apple");
                cut.FindAll("[role='listbox']").Should().BeEmpty();
            });
        }

        /// <summary>
        /// The typeahead must render a combobox and stay closed until the user types.
        /// </summary>
        [TestMethod]
        public void Renders_ClosedCombobox_UntilTheUserTypes()
        {
            var cut = RenderTypeahead();

            cut.Find("input[role='combobox']").Should().NotBeNull();
            cut.FindAll("[role='listbox']").Should().BeEmpty();
            cut.FindAll("[data-selected]").Should().BeEmpty();
        }

        /// <summary>
        /// Typing a query that matches nothing must wait for the search to finish and show an empty state.
        /// </summary>
        [TestMethod]
        public void TypingWithNoMatches_WaitsThenShowsEmptyState()
        {
            var cut = RenderTypeahead();

            cut.Find("input").Input(new ChangeEventArgs { Value = "zzz" });
            cut.Find("[role='status']").TextContent.Should().Contain("Searching");

            cut.WaitForAssertion(() =>
            {
                cut.Instance.IsLoading.Should().BeFalse();
                cut.Find("[role='listbox']").TextContent.Should().Contain("No matches");
                cut.FindAll("[data-option]").Should().BeEmpty();
            });
        }

        /// <summary>
        /// Typing must debounce, show a searching status, then wait until matching options appear.
        /// </summary>
        [TestMethod]
        public void Typing_WaitsForFilteredOptions()
        {
            var cut = RenderTypeahead();

            cut.Find("input").Input(new ChangeEventArgs { Value = "ap" });
            cut.Find("[role='status']").TextContent.Should().Contain("Searching");

            cut.WaitForState(() => !cut.Instance.IsLoading && cut.Instance.Matches.Count == 2);

            cut.FindAll("[data-option]").Should().HaveCount(2);
            cut.Find("[data-option='Apple']").Should().NotBeNull();
            cut.Find("[data-option='Apricot']").Should().NotBeNull();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Renders a fruit typeahead with a short debounce so tests exercise <c>WaitFor</c>.
        /// </summary>
        /// <param name="onSelected">Optional handler for two-way selection.</param>
        /// <returns>The rendered typeahead.</returns>
        private IRenderedComponent<Typeahead> RenderTypeahead(Action<string> onSelected = null)
        {
            return Render<Typeahead>(parameters =>
            {
                parameters.Add(c => c.Options, Fruit);
                parameters.Add(c => c.Debounce, Debounce);
                if (onSelected is not null)
                {
                    parameters.Add(c => c.SelectedChanged, onSelected);
                }
            });
        }

        #endregion

    }

}

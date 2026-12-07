using Microsoft.AspNetCore.Components;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Components
{

    /// <summary>
    /// A searchable typeahead that debounces input, filters <see cref="Options"/>, and raises
    /// <see cref="SelectedChanged"/> when the user picks a match.
    /// </summary>
    public partial class Typeahead : ComponentBase, IDisposable
    {

        #region Fields

        private CancellationTokenSource searchCts;

        #endregion

        #region Properties

        /// <summary>
        /// How long to wait after the last keystroke before filtering. Tests use a short value so they must <c>WaitFor</c>.
        /// </summary>
        [Parameter]
        public TimeSpan Debounce { get; set; } = TimeSpan.FromMilliseconds(50);

        /// <summary>
        /// Whether a search is in flight.
        /// </summary>
        public bool IsLoading { get; private set; }

        /// <summary>
        /// Whether the suggestion list is open.
        /// </summary>
        public bool IsOpen { get; private set; }

        /// <summary>
        /// The options currently matching <see cref="Query"/>.
        /// </summary>
        public IReadOnlyList<string> Matches { get; private set; } = [];

        /// <summary>
        /// The catalog to search.
        /// </summary>
        [Parameter]
        public IReadOnlyList<string> Options { get; set; } = [];

        /// <summary>
        /// Placeholder text for the combobox.
        /// </summary>
        [Parameter]
        public string Placeholder { get; set; } = "Search";

        /// <summary>
        /// The current query string.
        /// </summary>
        public string Query { get; private set; } = string.Empty;

        /// <summary>
        /// The selected value.
        /// </summary>
        [Parameter]
        public string Selected { get; set; } = string.Empty;

        /// <summary>
        /// Raised when the user picks a suggestion.
        /// </summary>
        [Parameter]
        public EventCallback<string> SelectedChanged { get; set; }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Dispose()
        {
            searchCts?.Cancel();
            searchCts?.Dispose();
            searchCts = null;
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Debounces the query and filters <see cref="Options"/>.
        /// </summary>
        /// <param name="args">The input event.</param>
        private async Task OnQueryInput(ChangeEventArgs args)
        {
            Query = args.Value as string ?? string.Empty;
            searchCts?.Cancel();
            searchCts?.Dispose();
            searchCts = new CancellationTokenSource();
            var token = searchCts.Token;

            if (string.IsNullOrWhiteSpace(Query))
            {
                Matches = [];
                IsLoading = false;
                IsOpen = false;
                return;
            }

            IsLoading = true;
            IsOpen = true;
            try
            {
                // No ConfigureAwait(false): the continuation must run on the renderer's dispatcher, or Matches and IsLoading
                // change on a thread pool thread while the renderer may be rendering or handling the next event.
                await Task.Delay(Debounce, token);
                Matches = [.. Options.Where(option => option.Contains(Query, StringComparison.OrdinalIgnoreCase))];
                IsLoading = false;
            }
            catch (TaskCanceledException)
            {
            }
        }

        /// <summary>
        /// Chooses a suggestion, closes the list, and raises <see cref="SelectedChanged"/>.
        /// </summary>
        /// <param name="option">The chosen option.</param>
        private async Task Select(string option)
        {
            Selected = option;
            Query = option;
            Matches = [];
            IsLoading = false;
            IsOpen = false;
            await SelectedChanged.InvokeAsync(option);
        }

        #endregion

    }

}

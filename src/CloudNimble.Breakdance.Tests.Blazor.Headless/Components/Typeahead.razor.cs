using Microsoft.AspNetCore.Components;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless.Components
{

    /// <summary>
    /// Debounced typeahead used as an Interactive Server circuit probe.
    /// </summary>
    public partial class Typeahead : ComponentBase, IDisposable
    {

        #region Fields

        private CancellationTokenSource searchCts;

        #endregion

        #region Properties

        [Parameter]
        public TimeSpan Debounce { get; set; } = TimeSpan.FromMilliseconds(50);

        public bool IsLoading { get; private set; }

        public bool IsOpen { get; private set; }

        public IReadOnlyList<string> Matches { get; private set; } = [];

        [Parameter]
        public IReadOnlyList<string> Options { get; set; } = [];

        [Parameter]
        public string Placeholder { get; set; } = "Search";

        public string Query { get; private set; } = string.Empty;

        [Parameter]
        public string Selected { get; set; } = string.Empty;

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
                await Task.Delay(Debounce, token).ConfigureAwait(false);
                Matches = [.. Options.Where(option => option.Contains(Query, StringComparison.OrdinalIgnoreCase))];
                IsLoading = false;
            }
            catch (TaskCanceledException)
            {
            }
        }

        private async Task Select(string option)
        {
            Selected = option;
            Query = option;
            Matches = [];
            IsLoading = false;
            IsOpen = false;
            await SelectedChanged.InvokeAsync(option).ConfigureAwait(false);
        }

        #endregion

    }

}

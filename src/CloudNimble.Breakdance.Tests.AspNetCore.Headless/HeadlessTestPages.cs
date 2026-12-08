using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Static HTML mapped by <see cref="AspNetCoreHeadlessBreakdanceTestBase"/> tests.
    /// </summary>
    internal static class HeadlessTestPages
    {

        #region Properties

        /// <summary>
        /// Page that logs a console error and issues a 404 fetch.
        /// </summary>
        internal const string ErrorsHtml =
            """
            <!DOCTYPE html>
            <html>
            <head><title>Errors</title></head>
            <body>
            <h1>Errors page</h1>
            <script>
            console.error('boom');
            fetch('/missing');
            </script>
            </body>
            </html>
            """;

        /// <summary>
        /// Home page with hover CSS, forms, navigation, and a scroll pad.
        /// </summary>
        internal const string HomeHtml =
            """
            <!DOCTYPE html>
            <html>
            <head>
            <meta charset="utf-8" />
            <title>Interactive tests</title>
            <style>
            .menu a { text-decoration: none; color: rgb(0, 0, 255); }
            .menu a:hover { text-decoration: underline; color: rgb(0, 128, 0); }
            @media (max-width: 500px) {
                h1 { color: rgb(255, 0, 0); }
            }
            </style>
            </head>
            <body>
            <h1>Home page</h1>
            <nav class="menu">
                <a id="hover-demo" href="#">Hover me</a>
                <a id="other-page" href="/other">Other</a>
                <a id="external-page" href="https://example.com/">External</a>
                <a class="hit-text" href="#">Unique hit name</a>
            </nav>
            <input id="name" role="combobox" />
            <form id="save-form" action="/submit" method="get">
                <label>
                    <input id="agree" type="checkbox" />
                    Agree
                </label>
                <button type="submit">Save</button>
            </form>
            <p data-agreed="">no</p>
            <p data-submitted="">no</p>
            <button id="noop" type="button">Noop</button>
            <div id="no-a11y" role="none"></div>
            <div id="scroll-pad" style="height: 2000px"></div>
            <script>
            document.getElementById('agree').addEventListener('change', function () {
                document.querySelector('[data-agreed]').textContent = this.checked ? 'yes' : 'no';
            });
            document.getElementById('save-form').addEventListener('submit', function (e) {
                e.preventDefault();
                document.querySelector('[data-submitted]').textContent = 'yes';
            });
            </script>
            </body>
            </html>
            """;

        /// <summary>
        /// Second page used for history and host navigation tests.
        /// </summary>
        internal const string OtherHtml =
            """
            <!DOCTYPE html>
            <html>
            <head><title>Other</title></head>
            <body>
            <h1>Other page</h1>
            <p data-page="other">Arrived</p>
            </body>
            </html>
            """;

        #endregion

        #region Public Methods

        /// <summary>
        /// Maps the static test pages onto <paramref name="app"/>.
        /// </summary>
        /// <param name="app">The application to map.</param>
        internal static void Map(WebApplication app)
        {
            app.MapGet("/", () => Results.Content(HomeHtml, "text/html"));
            app.MapGet("/other", () => Results.Content(OtherHtml, "text/html"));
            app.MapGet("/errors", () => Results.Content(ErrorsHtml, "text/html"));
        }

        #endregion

    }

}

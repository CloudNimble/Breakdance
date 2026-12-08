using CloudNimble.Breakdance.AspNetCore.Headless;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Holds Breakdance's JS initializer for a Blazor app hosted by <see cref="BlazorHeadlessBreakdanceTestBase"/>: the script,
    /// the route it is served at, and the console lines it writes. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Blazor tells nothing outside the page when a runtime becomes interactive, or when Interactive Auto has finished
    /// downloading WebAssembly: the first is a script callback, and the second is a <c>localStorage</c> item
    /// (<c>blazor-resource-hash</c>). A Starling host can read neither, but it can read the console. A JS initializer is a
    /// module <c>blazor.web.js</c> loads by itself and calls as each runtime starts, so Breakdance ships one that writes those
    /// facts to the console.
    /// </para>
    /// <para>
    /// The app under test does not change. <see cref="HeadlessInitializerFileProvider"/> adds the script to the manifest
    /// the host reads its initializers from, and <see cref="ServeScriptAsync"/> serves the script from this assembly.
    /// </para>
    /// </remarks>
    internal static class HeadlessInitializer
    {

        #region Fields

        /// <summary>
        /// The route <c>blazor.web.js</c> fetches the list of JS initializers from when a circuit starts.
        /// </summary>
        internal const string ListRoute = "/_blazor/initializers";

        /// <summary>
        /// The suffix of the manifest the host reads its JS initializers from: <c>&lt;ApplicationName&gt;.modules.json</c>.
        /// </summary>
        internal const string ManifestSuffix = ".modules.json";

        /// <summary>
        /// The route the initializer is served at, relative to the app's base path, as it appears in the manifest.
        /// </summary>
        internal const string ScriptPath = "_breakdance/" + ScriptResourceName;

        /// <summary>
        /// The route the initializer is served at.
        /// </summary>
        internal const string ScriptRoute = "/" + ScriptPath;

        /// <summary>
        /// The state written when the Interactive Server runtime has started.
        /// </summary>
        internal const string ServerStarted = "server-started";

        /// <summary>
        /// The query added to the initializer's path to make it watch for the end of the WebAssembly download.
        /// </summary>
        internal const string WatchDownloadQuery = "?download=watch";

        /// <summary>
        /// The state written when Blazor has recorded that every WebAssembly resource is downloaded.
        /// </summary>
        internal const string WebAssemblyResourcesCached = "webassembly-resources-cached";

        /// <summary>
        /// The state written when the Interactive WebAssembly runtime has started.
        /// </summary>
        internal const string WebAssemblyStarted = "webassembly-started";

        /// <summary>
        /// The state written when <c>blazor.web.js</c> has started on a document.
        /// </summary>
        internal const string WebStarted = "web-started";

        /// <summary>
        /// The text that comes before the document id in a console line of the initializer.
        /// </summary>
        private const string DocumentSeparator = " document=";

        /// <summary>
        /// The content type of a JavaScript module.
        /// </summary>
        private const string JavaScriptContentType = "text/javascript; charset=utf-8";

        /// <summary>
        /// The text every console line of the initializer starts with.
        /// </summary>
        private const string MarkerPrefix = "[Breakdance.Headless] ";

        /// <summary>
        /// The initializer's file name, which is also its manifest resource name in this assembly.
        /// </summary>
        private const string ScriptResourceName = "Breakdance.Blazor.Headless.lib.module.js";

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds the initializer to an app's manifest of JS initializers.
        /// </summary>
        /// <param name="manifest">The app's own manifest, a JSON array of module paths, or <see langword="null"/> when the app has none.</param>
        /// <param name="watchDownload">
        /// <see langword="true"/> to have the initializer watch for the end of the WebAssembly download, for an app that can run on WebAssembly;
        /// <see langword="false"/> for a Server-only app, where the initializer then starts no timer at all.
        /// </param>
        /// <returns>The JSON of the list with <see cref="ScriptPath"/> appended once, followed by <see cref="WatchDownloadQuery"/> when <paramref name="watchDownload"/> is <see langword="true"/>.</returns>
        /// <exception cref="InvalidOperationException">
        /// <paramref name="manifest"/> is not a JSON array of strings.
        /// </exception>
        public static byte[] AddToManifest(byte[]? manifest, bool watchDownload)
        {
            var entry = watchDownload ? ScriptPath + WatchDownloadQuery : ScriptPath;
            var modules = new List<string>();
            if (manifest is { Length: > 0 })
            {
                try
                {
                    modules = JsonSerializer.Deserialize<List<string>>(manifest) ?? [];
                }
                catch (JsonException exception)
                {
                    throw new InvalidOperationException(
                        "Breakdance could not add its JS initializer, because the app's module manifest is not a JSON array of strings. " +
                        $"It holds: {Encoding.UTF8.GetString(manifest)}", exception);
                }
            }

            if (!modules.Contains(entry, StringComparer.Ordinal))
            {
                modules.Add(entry);
            }

            return JsonSerializer.SerializeToUtf8Bytes(modules);
        }

        /// <summary>
        /// Opens the initializer script that is embedded in this assembly.
        /// </summary>
        /// <returns>A stream over the script's UTF-8 text.</returns>
        /// <exception cref="InvalidOperationException">
        /// The script is missing from the assembly.
        /// </exception>
        public static Stream OpenScript() =>
            typeof(HeadlessInitializer).Assembly.GetManifestResourceStream(ScriptResourceName)
            ?? throw new InvalidOperationException($"The resource '{ScriptResourceName}' is missing from {typeof(HeadlessInitializer).Assembly.GetName().Name}.");

        /// <summary>
        /// Reads the states the initializer wrote, with the document that wrote each one, from a console log.
        /// </summary>
        /// <param name="console">The console entries, oldest first.</param>
        /// <returns>The states in the order they were written. Lines the initializer did not write are skipped.</returns>
        /// <remarks>
        /// The console keeps the lines of earlier documents after a navigation, so the document id is what tells this page's
        /// states from the last page's.
        /// </remarks>
        public static IReadOnlyList<(string State, string DocumentId)> ReadStates(IEnumerable<BrowserConsoleEntry> console)
        {
            ArgumentNullException.ThrowIfNull(console);

            var states = new List<(string State, string DocumentId)>();
            foreach (var entry in console)
            {
                var start = entry.Message.IndexOf(MarkerPrefix, StringComparison.Ordinal);
                if (start < 0)
                {
                    continue;
                }

                var line = entry.Message[(start + MarkerPrefix.Length)..].Trim();
                var separator = line.IndexOf(DocumentSeparator, StringComparison.Ordinal);
                if (separator > 0)
                {
                    states.Add((line[..separator], line[(separator + DocumentSeparator.Length)..]));
                }
            }

            return states;
        }

        /// <summary>
        /// Asynchronously serves the initializer script at <see cref="ScriptRoute"/>, and passes every other request on.
        /// </summary>
        /// <param name="context">The request.</param>
        /// <param name="next">The rest of the pipeline.</param>
        /// <returns>A task that represents the asynchronous handling of the request.</returns>
        public static async Task ServeScriptAsync(HttpContext context, RequestDelegate next)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(next);

            if (!HttpMethods.IsGet(context.Request.Method) || !context.Request.Path.Equals(ScriptRoute, StringComparison.OrdinalIgnoreCase))
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            context.Response.ContentType = JavaScriptContentType;
            using var script = OpenScript();
            await script.CopyToAsync(context.Response.Body, context.RequestAborted).ConfigureAwait(false);
        }

        #endregion

    }

}

using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using System;
using System.IO;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Wraps a host's web root so the manifest it reads its JS initializers from always includes Breakdance's.
    /// </summary>
    /// <param name="inner">The host's own web root file provider.</param>
    /// <param name="applicationName">The host's application name, which names the manifest.</param>
    /// <param name="watchDownload">Whether the initializer should watch for the end of the WebAssembly download.</param>
    /// <remarks>
    /// <para>
    /// A Blazor host reads <c>&lt;ApplicationName&gt;.modules.json</c> from its web root and uses the list twice: it renders it
    /// into each page for <c>blazor.web.js</c> and the WebAssembly runtime, and it returns it from
    /// <c>/_blazor/initializers</c> for a circuit. Changing the file as the host sees it reaches both, where rewriting the
    /// endpoint's response reaches only the circuit.
    /// </para>
    /// <para>
    /// The app's own manifest, when it has one, is kept and extended. Every other file comes from the wrapped provider
    /// unchanged. Nothing is written to the app's folder.
    /// </para>
    /// </remarks>
    internal sealed class HeadlessInitializerFileProvider(IFileProvider inner, string applicationName, bool watchDownload) : IFileProvider
    {

        #region Fields

        /// <summary>
        /// The manifest's file name, <c>&lt;ApplicationName&gt;.modules.json</c>.
        /// </summary>
        private readonly string manifestName = applicationName + HeadlessInitializer.ManifestSuffix;

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public IDirectoryContents GetDirectoryContents(string subpath) => inner.GetDirectoryContents(subpath);

        /// <inheritdoc />
        /// <remarks>
        /// For the manifest, the result always exists and holds the app's list with Breakdance's initializer appended.
        /// </remarks>
        public IFileInfo GetFileInfo(string subpath)
        {
            var file = inner.GetFileInfo(subpath);
            if (!string.Equals(subpath.TrimStart('/', '\\'), manifestName, StringComparison.OrdinalIgnoreCase))
            {
                return file;
            }

            byte[]? manifest = null;
            if (file.Exists)
            {
                using var stream = file.CreateReadStream();
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                manifest = copy.ToArray();
            }

            return new HeadlessInitializerManifest(manifestName, HeadlessInitializer.AddToManifest(manifest, watchDownload),file.Exists ? file.LastModified : DateTimeOffset.UtcNow);
        }

        /// <inheritdoc />
        public IChangeToken Watch(string filter) => inner.Watch(filter);

        #endregion

    }

}

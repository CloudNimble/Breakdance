using Microsoft.Extensions.FileProviders;
using System;
using System.IO;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// The JS initializer manifest <see cref="HeadlessInitializerFileProvider"/> gives a host: a file that exists only in memory.
    /// </summary>
    /// <param name="name">The manifest's file name.</param>
    /// <param name="content">The manifest's JSON.</param>
    /// <param name="lastModified">When the app's own manifest last changed, or when this one was made.</param>
    internal sealed class HeadlessInitializerManifest(string name, byte[] content, DateTimeOffset lastModified) : IFileInfo
    {

        #region Properties

        /// <inheritdoc />
        public bool Exists => true;

        /// <inheritdoc />
        public bool IsDirectory => false;

        /// <inheritdoc />
        public DateTimeOffset LastModified { get; } = lastModified;

        /// <inheritdoc />
        public long Length => content.Length;

        /// <inheritdoc />
        public string Name { get; } = name;

        /// <inheritdoc />
        /// <value>
        /// Always <see langword="null"/>: the manifest is not a file on disk.
        /// </value>
        public string? PhysicalPath => null;

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public Stream CreateReadStream() => new MemoryStream(content, writable: false);

        #endregion

    }

}

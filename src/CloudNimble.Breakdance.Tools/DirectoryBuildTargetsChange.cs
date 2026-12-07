namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Specifies what <see cref="DirectoryBuildTargetsWriter.Write(string)"/> or <see cref="DirectoryBuildTargetsWriter.Remove(string)"/>
    /// did to the <c>Directory.Build.targets</c> file.
    /// </summary>
    public enum DirectoryBuildTargetsChange
    {

        /// <summary>
        /// A new file, created because none existed, that holds the Breakdance block.
        /// </summary>
        Created,

        /// <summary>
        /// An existing file to which the Breakdance block was added, or in which it was replaced.
        /// </summary>
        Updated,

        /// <summary>
        /// A file left as it was, because it already had the current Breakdance block or, when removing, had none.
        /// </summary>
        Unchanged,

        /// <summary>
        /// A file from which the Breakdance block was removed, with the rest of its content kept.
        /// </summary>
        Removed,

        /// <summary>
        /// A file that was deleted, because it held nothing but the Breakdance block that was removed.
        /// </summary>
        Deleted,

    }

}

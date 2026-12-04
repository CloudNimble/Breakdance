namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// What <see cref="DirectoryBuildTargetsWriter.Write(string)"/> or <see cref="DirectoryBuildTargetsWriter.Remove(string)"/> did to
    /// the <c>Directory.Build.targets</c> file.
    /// </summary>
    public enum DirectoryBuildTargetsChange
    {

        /// <summary>
        /// The file did not exist and was created with the Breakdance block.
        /// </summary>
        Created,

        /// <summary>
        /// The file existed and the Breakdance block was added or replaced.
        /// </summary>
        Updated,

        /// <summary>
        /// The file already had the current Breakdance block, or, when removing, had no Breakdance block.
        /// </summary>
        Unchanged,

        /// <summary>
        /// The Breakdance block was removed and the rest of the file was kept.
        /// </summary>
        Removed,

        /// <summary>
        /// The Breakdance block was removed and the file, which held nothing else, was deleted.
        /// </summary>
        Deleted,

    }

}

using System;

namespace CloudNimble.Breakdance.Azurite
{

    /// <summary>
    /// Specifies which Azurite services to start.
    /// </summary>
    [Flags]
    public enum AzuriteServiceType
    {
        /// <summary>
        /// No services. This value is not valid for starting an instance.
        /// </summary>
        None = 0,

        /// <summary>
        /// The Azure Blob Storage emulator.
        /// </summary>
        Blob = 1,

        /// <summary>
        /// The Azure Queue Storage emulator.
        /// </summary>
        Queue = 2,

        /// <summary>
        /// The Azure Table Storage emulator.
        /// </summary>
        Table = 4,

        /// <summary>
        /// All services: Blob, Queue, and Table.
        /// </summary>
        All = Blob | Queue | Table
    }

}

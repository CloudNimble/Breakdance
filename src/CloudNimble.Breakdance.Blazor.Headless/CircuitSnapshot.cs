namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Represents a point-in-time view of Interactive Server circuit activity. This class cannot be inherited.
    /// </summary>
    /// <param name="Opened">An array that contains the ids of the circuits that have opened.</param>
    /// <param name="Closed">An array that contains the ids of the circuits that have closed.</param>
    /// <param name="Inbound">The number of inbound hub activities observed so far.</param>
    public sealed record CircuitSnapshot(string[] Opened, string[] Closed, int Inbound);

}

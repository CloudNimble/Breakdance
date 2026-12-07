namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// A point-in-time view of Interactive Server circuit activity.
    /// </summary>
    /// <param name="Opened">Circuit ids that have opened.</param>
    /// <param name="Closed">Circuit ids that have closed.</param>
    /// <param name="Inbound">Inbound hub activities observed so far.</param>
    public sealed record CircuitSnapshot(string[] Opened, string[] Closed, int Inbound);

}

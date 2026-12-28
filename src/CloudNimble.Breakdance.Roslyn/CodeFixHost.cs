using System;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// Specifies which Fix All host a <see cref="BreakdanceCodeFixTest{TAnalyzer, TCodeFix}"/> runs.
    /// </summary>
    /// <remarks>
    /// The compiler host gives Fix All every diagnostic the code fix lists, including a compiler id. The IDE host gives Fix All
    /// only diagnostics an analyzer declares. The lightbulb path is the same on both hosts.
    /// </remarks>
    [Flags]
    public enum CodeFixHost
    {

        /// <summary>
        /// Fix All receives compiler diagnostics whose ids a code fix lists.
        /// </summary>
        Compiler = 1,

        /// <summary>
        /// Fix All receives only diagnostics declared by an analyzer.
        /// </summary>
        Ide = 2,

    }

}

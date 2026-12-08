using System.Collections.Generic;
using Microsoft.Build.Framework;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// An MSBuild logger that keeps every warning a build raises, so a test can check what the targets reported.
    /// </summary>
    public class WarningCollectingLogger : ILogger
    {

        #region Properties

        /// <summary>
        /// Gets or sets the logger parameters, which this logger does not use.
        /// </summary>
        public string Parameters { get; set; }

        /// <summary>
        /// Gets or sets the verbosity, which this logger does not use: warnings are raised at every verbosity.
        /// </summary>
        public LoggerVerbosity Verbosity { get; set; } = LoggerVerbosity.Normal;

        /// <summary>
        /// Gets the warnings raised so far, in order.
        /// </summary>
        public List<BuildWarningEventArgs> Warnings { get; } = [];

        #endregion

        #region Public Methods

        /// <summary>
        /// Subscribes to the build's warnings.
        /// </summary>
        /// <param name="eventSource">The build's events.</param>
        public void Initialize(IEventSource eventSource)
        {
            eventSource.WarningRaised += (_, warning) => Warnings.Add(warning);
        }

        /// <summary>
        /// Does nothing: the logger holds no resources.
        /// </summary>
        public void Shutdown()
        {
        }

        #endregion

    }

}

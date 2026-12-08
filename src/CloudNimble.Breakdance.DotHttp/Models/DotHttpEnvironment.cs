using System.Collections.Generic;

namespace CloudNimble.Breakdance.DotHttp.Models
{

    /// <summary>
    /// Represents the variables loaded from an <c>http-client.env.json</c> file.
    /// </summary>
    /// <example>
    /// <code>
    /// {
    ///   "$shared": {
    ///     "ApiVersion": "v2"
    ///   },
    ///   "dev": {
    ///     "HostAddress": "https://localhost:5001"
    ///   },
    ///   "prod": {
    ///     "HostAddress": "https://api.example.com"
    ///   }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// The file holds <c>$shared</c> variables, environment-specific values, and provider-based secrets.
    /// </remarks>
    public class DotHttpEnvironment
    {

        #region Properties

        /// <summary>
        /// Gets or sets the environment-specific variable sets.
        /// </summary>
        /// <value>
        /// The variable sets, keyed by environment name. The default is an empty dictionary.
        /// </value>
        /// <remarks>
        /// Common environment names include <c>dev</c>, <c>staging</c>, and <c>prod</c>.
        /// </remarks>
        public Dictionary<string, Dictionary<string, EnvironmentValue>> Environments { get; set; }
            = new Dictionary<string, Dictionary<string, EnvironmentValue>>();

        /// <summary>
        /// Gets or sets the shared variables that apply to every environment.
        /// </summary>
        /// <value>
        /// The variables from the <c>$shared</c> section, keyed by variable name. The default is an empty dictionary.
        /// </value>
        /// <remarks>
        /// An environment-specific value overrides a shared value with the same name.
        /// </remarks>
        public Dictionary<string, EnvironmentValue> Shared { get; set; } = new Dictionary<string, EnvironmentValue>();

        #endregion

    }

}

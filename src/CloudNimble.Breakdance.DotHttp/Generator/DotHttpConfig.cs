using System;
using System.Xml.Linq;

namespace CloudNimble.Breakdance.DotHttp.Generator
{

    /// <summary>
    /// Represents the options that control the tests the DotHttp source generator emits.
    /// </summary>
    /// <example>
    /// <code>
    /// // Configuration can be provided as nested XML:
    /// // &lt;BreakdanceDotHttpConfig&gt;
    /// //   &lt;DotHttp&gt;
    /// //     &lt;TestFramework&gt;MSTest&lt;/TestFramework&gt;
    /// //     &lt;UseFluentAssertions&gt;true&lt;/UseFluentAssertions&gt;
    /// //     &lt;Assertions&gt;
    /// //       &lt;CheckStatusCode&gt;true&lt;/CheckStatusCode&gt;
    /// //     &lt;/Assertions&gt;
    /// //   &lt;/DotHttp&gt;
    /// // &lt;/BreakdanceDotHttpConfig&gt;
    /// //
    /// // Or as individual MSBuild properties:
    /// // &lt;BreakdanceDotHttp_TestFramework&gt;MSTest&lt;/BreakdanceDotHttp_TestFramework&gt;
    /// </code>
    /// </example>
    /// <remarks>
    /// The source generator fills these properties from MSBuild <c>build_property</c> values.
    /// </remarks>
    internal class DotHttpConfig
    {

        #region Properties

        /// <summary>
        /// Gets or sets the base path of the .http files.
        /// </summary>
        /// <value>
        /// The base path, or <see langword="null"/> when none is configured.
        /// </value>
        public string BasePath { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether generated tests scan response bodies for error patterns.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if generated tests scan response bodies; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool CheckBodyForErrors { get; set; } = true;

        /// <summary>
        /// Gets or sets a value that indicates whether generated tests check the <c>Content-Type</c> header.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if generated tests check the header; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool CheckContentType { get; set; } = true;

        /// <summary>
        /// Gets or sets a value that indicates whether generated tests check the status code.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if generated tests check the status code; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool CheckStatusCode { get; set; } = true;

        /// <summary>
        /// Gets or sets the name of the environment whose variables generated tests use.
        /// </summary>
        /// <value>
        /// The environment name from <c>http-client.env.json</c>. The default is <c>dev</c>.
        /// </value>
        public string Environment { get; set; } = "dev";

        /// <summary>
        /// Gets or sets the HTTP client type that generated tests use.
        /// </summary>
        /// <value>
        /// The full name of a custom client type, or <see langword="null"/> for the default.
        /// </value>
        public string HttpClientType { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether a failing generated test reports the response body.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if failure messages include the response body; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool LogResponseOnFailure { get; set; } = true;

        /// <summary>
        /// Gets or sets the namespace of the generated test classes.
        /// </summary>
        /// <value>
        /// The namespace, or <see langword="null"/> when none is configured.
        /// </value>
        public string Namespace { get; set; }

        /// <summary>
        /// Gets or sets the test framework that generated tests target.
        /// </summary>
        /// <value>
        /// <c>MSTest</c> or <c>XUnit</c>, compared without regard to case. The default is <c>MSTest</c>.
        /// </value>
        public string TestFramework { get; set; } = "MSTest";

        /// <summary>
        /// Gets or sets a value that indicates whether generated tests use FluentAssertions.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if generated tests use FluentAssertions; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool UseFluentAssertions { get; set; } = true;

        #endregion

        #region Public Methods

        /// <summary>
        /// Reads options from a nested XML fragment that contains a <c>DotHttp</c> element.
        /// </summary>
        /// <param name="xml">The XML fragment. A <see langword="null"/>, empty, or malformed fragment leaves the options unchanged.</param>
        /// <param name="config">The options to fill in, or <see langword="null"/> to create a new instance.</param>
        /// <example>
        /// <code>
        /// var xml = @"
        ///   &lt;DotHttp&gt;
        ///     &lt;TestFramework&gt;XUnit&lt;/TestFramework&gt;
        ///     &lt;Assertions&gt;
        ///       &lt;CheckStatusCode&gt;false&lt;/CheckStatusCode&gt;
        ///     &lt;/Assertions&gt;
        ///   &lt;/DotHttp&gt;";
        /// var config = new DotHttpConfig();
        /// DotHttpConfig.ParseFromXml(xml, config);
        /// </code>
        /// </example>
        /// <returns>
        /// The options, with every value found in the XML applied.
        /// </returns>
        /// <remarks>
        /// The XML is parsed once. Options the XML does not name keep their current values.
        /// </remarks>
        public static DotHttpConfig ParseFromXml(string xml, DotHttpConfig config = null)
        {
            config ??= new DotHttpConfig();

            if (string.IsNullOrWhiteSpace(xml))
            {
                return config;
            }

            XDocument doc;
            try
            {
                doc = XDocument.Parse($"<root>{xml}</root>");
            }
            catch
            {
                return config;
            }

            var dotHttp = doc.Root?.Element("DotHttp");
            if (dotHttp is null)
            {
                return config;
            }

            // Parse top-level properties
            var testFramework = dotHttp.Element("TestFramework")?.Value;
            if (!string.IsNullOrWhiteSpace(testFramework))
            {
                config.TestFramework = testFramework;
            }

            var basePath = dotHttp.Element("BasePath")?.Value;
            if (!string.IsNullOrWhiteSpace(basePath))
            {
                config.BasePath = basePath;
            }

            var ns = dotHttp.Element("Namespace")?.Value;
            if (!string.IsNullOrWhiteSpace(ns))
            {
                config.Namespace = ns;
            }

            var env = dotHttp.Element("Environment")?.Value;
            if (!string.IsNullOrWhiteSpace(env))
            {
                config.Environment = env;
            }

            var httpClientType = dotHttp.Element("HttpClientType")?.Value;
            if (!string.IsNullOrWhiteSpace(httpClientType))
            {
                config.HttpClientType = httpClientType;
            }

            var useFluentAssertions = dotHttp.Element("UseFluentAssertions")?.Value;
            if (!string.IsNullOrWhiteSpace(useFluentAssertions))
            {
                config.UseFluentAssertions = string.Equals(useFluentAssertions, "true", StringComparison.OrdinalIgnoreCase);
            }

            // Parse Assertions section
            var assertions = dotHttp.Element("Assertions");
            if (assertions is not null)
            {
                var checkStatusCode = assertions.Element("CheckStatusCode")?.Value;
                if (!string.IsNullOrWhiteSpace(checkStatusCode))
                {
                    config.CheckStatusCode = !string.Equals(checkStatusCode, "false", StringComparison.OrdinalIgnoreCase);
                }

                var checkContentType = assertions.Element("CheckContentType")?.Value;
                if (!string.IsNullOrWhiteSpace(checkContentType))
                {
                    config.CheckContentType = !string.Equals(checkContentType, "false", StringComparison.OrdinalIgnoreCase);
                }

                var checkBodyForErrors = assertions.Element("CheckBodyForErrors")?.Value;
                if (!string.IsNullOrWhiteSpace(checkBodyForErrors))
                {
                    config.CheckBodyForErrors = !string.Equals(checkBodyForErrors, "false", StringComparison.OrdinalIgnoreCase);
                }

                var logResponseOnFailure = assertions.Element("LogResponseOnFailure")?.Value;
                if (!string.IsNullOrWhiteSpace(logResponseOnFailure))
                {
                    config.LogResponseOnFailure = !string.Equals(logResponseOnFailure, "false", StringComparison.OrdinalIgnoreCase);
                }
            }

            return config;
        }

        #endregion

    }

}

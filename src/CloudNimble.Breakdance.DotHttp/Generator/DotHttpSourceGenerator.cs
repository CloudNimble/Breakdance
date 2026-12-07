using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CloudNimble.Breakdance.DotHttp.Models;
using Humanizer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace CloudNimble.Breakdance.DotHttp.Generator
{

    /// <summary>
    /// Generates a test class for each .http file in the project's additional files. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// // Given an api.http file with:
    /// // @baseUrl = https://api.example.com
    /// //
    /// // ### Get all users
    /// // # @name GetAllUsers
    /// // GET {{baseUrl}}/users
    /// // Accept: application/json
    /// //
    /// // The generator produces ApiTests.g.cs with:
    /// // [TestClass]
    /// // public partial class ApiTests : DotHttpTestBase
    /// // {
    /// //     [TestMethod]
    /// //     public async Task GetAllUsers() { ... }
    /// // }
    /// </code>
    /// </example>
    /// <remarks>
    /// The <c>TestFramework</c> option selects MSTest or xUnit. Each generated class is partial and declares an
    /// <c>On{Test}Setup</c> and <c>On{Test}Assert</c> partial method per request, so a test project can add setup and assertions.
    /// Parse diagnostics for each file are reported as compiler diagnostics.
    /// </remarks>
    [Generator(LanguageNames.CSharp)]
    public sealed class DotHttpSourceGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// Represents the regular expression that matches any <c>{{...}}</c> reference.
        /// </summary>
        private static readonly Regex VariableReferenceRegex = new(@"\{\{[^}]+\}\}", RegexOptions.Compiled);

        /// <summary>
        /// Represents the regular expression that matches an <c>http://</c> or <c>https://</c> prefix.
        /// </summary>
        private static readonly Regex ProtocolPrefixRegex = new(@"^https?://", RegexOptions.Compiled);

        /// <summary>
        /// Represents the regular expression that matches any character other than an ASCII letter, digit, or underscore.
        /// </summary>
        private static readonly Regex InvalidIdentifierCharRegex = new(@"[^a-zA-Z0-9_]", RegexOptions.Compiled);

        /// <summary>
        /// Represents the regular expression that matches a run of one or more underscores.
        /// </summary>
        private static readonly Regex ConsecutiveUnderscoreRegex = new(@"_+", RegexOptions.Compiled);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // Get configuration from build properties
            var config = context.AnalyzerConfigOptionsProvider
                .Select((provider, _) => GetConfiguration(provider.GlobalOptions));

            // Get all .http files
            var httpFiles = context.AdditionalTextsProvider
                .Where(file => file.Path.EndsWith(".http", StringComparison.OrdinalIgnoreCase));

            // Parse each file
            var parsed = httpFiles.Select((file, ct) =>
            {
                var content = file.GetText(ct)?.ToString() ?? "";
                var parser = new DotHttpFileParser();
                return (File: parser.Parse(content, file.Path), AdditionalText: file);
            });

            // Combine parsed files with config
            var combined = parsed.Collect().Combine(config);

            // Generate source for each file
            context.RegisterSourceOutput(combined, (spc, source) =>
            {
                var (files, cfg) = source;

                foreach (var (file, additionalText) in files)
                {
                    // Report parse diagnostics
                    ReportDiagnostics(spc, file);

                    if (file.Requests.Count == 0)
                    {
                        continue;
                    }

                    var code = GenerateTestClass(file, cfg);
                    var fileName = SanitizeClassName(Path.GetFileNameWithoutExtension(file.FilePath));
                    spc.AddSource($"{fileName}Tests.g.cs", SourceText.From(code, Encoding.UTF8));
                }
            });
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Escapes a value for use inside a regular C# string literal.
        /// </summary>
        /// <param name="value">The value to escape.</param>
        /// <returns>
        /// The value with backslashes, double quotes, carriage returns, line feeds, and tabs escaped; or an empty string
        /// when <paramref name="value"/> is <see langword="null"/> or empty.
        /// </returns>
        /// <remarks>
        /// A value that needs no escaping is returned without allocating; otherwise a single pass over the span builds the result,
        /// with no intermediate strings.
        /// </remarks>
        internal static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            // Quick check if any escaping is needed
            var span = value.AsSpan();
            var needsEscaping = false;
            foreach (var c in span)
            {
                if (c is '\\' or '"' or '\r' or '\n' or '\t')
                {
                    needsEscaping = true;
                    break;
                }
            }

            if (!needsEscaping)
            {
                return value;
            }

            // Single pass to build escaped string
            var sb = new StringBuilder(value.Length + 16);
            foreach (var c in span)
            {
                switch (c)
                {
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Escapes a value for use inside a C# verbatim string literal.
        /// </summary>
        /// <param name="value">The value to escape.</param>
        /// <returns>
        /// The value with each double quote doubled, or an empty string when <paramref name="value"/> is <see langword="null"/> or empty.
        /// </returns>
        /// <remarks>
        /// A span-based check returns a value that needs no escaping without allocating.
        /// </remarks>
        internal static string EscapeVerbatim(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            // Quick check if any escaping is needed
            if (value.AsSpan().IndexOf('"') < 0)
            {
                return value;
            }

            // For verbatim strings, only double-quotes need escaping
            var sb = new StringBuilder(value.Length + 8);
            foreach (var c in value.AsSpan())
            {
                if (c == '"')
                {
                    sb.Append("\"\"");
                }
                else
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Escapes a value for use in a generated XML documentation comment.
        /// </summary>
        /// <param name="value">The value to escape.</param>
        /// <returns>
        /// The value with <c>&amp;</c>, <c>&lt;</c>, and <c>&gt;</c> escaped as entities; or an empty string when
        /// <paramref name="value"/> is <see langword="null"/> or empty.
        /// </returns>
        /// <remarks>
        /// A value that needs no escaping is returned without allocating; otherwise a single pass over the span builds the result,
        /// with no intermediate strings.
        /// </remarks>
        internal static string EscapeXml(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            // Quick check if any escaping is needed
            var span = value.AsSpan();
            var needsEscaping = false;
            foreach (var c in span)
            {
                if (c is '&' or '<' or '>')
                {
                    needsEscaping = true;
                    break;
                }
            }

            if (!needsEscaping)
            {
                return value;
            }

            // Single pass to build escaped string
            var sb = new StringBuilder(value.Length + 16);
            foreach (var c in span)
            {
                switch (c)
                {
                    case '&':
                        sb.Append("&amp;");
                        break;
                    case '<':
                        sb.Append("&lt;");
                        break;
                    case '>':
                        sb.Append("&gt;");
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Appends the call to <see cref="DotHttpAssertions.AssertValidResponseAsync"/> that checks a generated test's response.
        /// </summary>
        /// <param name="sb">The builder that receives the generated code.</param>
        /// <param name="cfg">The options whose assertion switches are passed to the call.</param>
        internal static void GenerateAssertions(StringBuilder sb, DotHttpConfig cfg)
        {
            // Generate call to DotHttpAssertions.AssertValidResponseAsync with config values
            sb.AppendLine($"            await DotHttpAssertions.AssertValidResponseAsync(response,");
            sb.AppendLine($"                checkStatusCode: {cfg.CheckStatusCode.ToString().ToLowerInvariant()},");
            sb.AppendLine($"                checkContentType: {cfg.CheckContentType.ToString().ToLowerInvariant()},");
            sb.AppendLine($"                checkBodyForErrors: {cfg.CheckBodyForErrors.ToString().ToLowerInvariant()},");
            sb.AppendLine($"                logResponseOnFailure: {cfg.LogResponseOnFailure.ToString().ToLowerInvariant()});");
        }

        /// <summary>
        /// Generates the test class for a parsed .http file.
        /// </summary>
        /// <param name="file">The parsed .http file.</param>
        /// <param name="cfg">The generator options.</param>
        /// <returns>
        /// The C# source of a partial <c>{File}Tests</c> class that derives from <see cref="DotHttpTestBase"/>, with one test method
        /// per request and the matching setup and assert partial methods.
        /// </returns>
        internal static string GenerateTestClass(DotHttpFile file, DotHttpConfig cfg)
        {
            var sb = new StringBuilder();
            var className = SanitizeClassName(Path.GetFileNameWithoutExtension(file.FilePath));
            var isXUnit = string.Equals(cfg.TestFramework, "XUnit", StringComparison.OrdinalIgnoreCase);

            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("#nullable enable");
            sb.AppendLine();
            sb.AppendLine("using System;");
            sb.AppendLine("using System.IO;");
            sb.AppendLine("using System.Net.Http;");
            sb.AppendLine("using System.Text;");
            sb.AppendLine("using System.Threading.Tasks;");
            sb.AppendLine("using CloudNimble.Breakdance.DotHttp;");

            // Framework-specific usings
            if (isXUnit)
            {
                sb.AppendLine("using Xunit;");
            }
            else
            {
                sb.AppendLine("using Microsoft.VisualStudio.TestTools.UnitTesting;");
            }

            if (cfg.UseFluentAssertions)
            {
                sb.AppendLine("using FluentAssertions;");
            }

            sb.AppendLine();
            sb.AppendLine($"namespace {cfg.Namespace}");
            sb.AppendLine("{");

            // Class attribute based on framework
            if (!isXUnit)
            {
                sb.AppendLine("    [TestClass]");
            }

            sb.AppendLine($"    public partial class {className}Tests : DotHttpTestBase");
            sb.AppendLine("    {");

            // Generate file-level variables as static initialization
            if (file.Variables.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("        #region File Variables");
                sb.AppendLine();
                sb.AppendLine("        private void InitializeFileVariables()");
                sb.AppendLine("        {");
                foreach (var variable in file.Variables.OrderBy(v => v.Key))
                {
                    sb.AppendLine($"            SetVariable(\"{Escape(variable.Key)}\", \"{Escape(variable.Value)}\");");
                }
                sb.AppendLine("        }");
                sb.AppendLine();
                sb.AppendLine("        #endregion");
            }

            // Generate tests for each request
            sb.AppendLine();
            sb.AppendLine("        #region Tests");

            foreach (var request in file.Requests)
            {
                GenerateTestMethod(sb, request, cfg, isXUnit, file.Variables.Count > 0);
            }

            sb.AppendLine();
            sb.AppendLine("        #endregion");

            // Generate partial methods
            sb.AppendLine();
            sb.AppendLine("        #region Partial Methods");
            sb.AppendLine();

            foreach (var request in file.Requests)
            {
                var methodName = GetTestMethodName(request);
                sb.AppendLine($"        partial void On{methodName}Setup();");
                sb.AppendLine($"        partial void On{methodName}Assert(HttpResponseMessage response);");
            }

            sb.AppendLine();
            sb.AppendLine("        #endregion");

            sb.AppendLine("    }");
            sb.AppendLine("}");

            return sb.ToString();
        }

        /// <summary>
        /// Appends the test method for one request.
        /// </summary>
        /// <param name="sb">The builder that receives the generated code.</param>
        /// <param name="request">The request to generate a test for.</param>
        /// <param name="cfg">The generator options.</param>
        /// <param name="isXUnit"><see langword="true"/> to emit an xUnit <c>[Fact]</c>; <see langword="false"/> to emit an MSTest <c>[TestMethod]</c>.</param>
        /// <param name="hasFileVariables"><see langword="true"/> if the test must call <c>InitializeFileVariables</c> first; otherwise, <see langword="false"/>.</param>
        /// <remarks>
        /// The request's comments become the method's summary. A named request captures its response for later requests.
        /// </remarks>
        internal static void GenerateTestMethod(StringBuilder sb, DotHttpRequest request, DotHttpConfig cfg, bool isXUnit, bool hasFileVariables)
        {
            var methodName = GetTestMethodName(request);

            sb.AppendLine();

            // Add comments from the request as test summary
            if (request.Comments.Count > 0)
            {
                sb.AppendLine("        /// <summary>");
                foreach (var comment in request.Comments)
                {
                    sb.AppendLine($"        /// {EscapeXml(comment)}");
                }
                sb.AppendLine("        /// </summary>");
            }

            // Test method attribute
            sb.AppendLine(isXUnit ? "        [Fact]" : "        [TestMethod]");
            sb.AppendLine($"        public async Task {methodName}()");
            sb.AppendLine("        {");

            // Initialize file variables if present
            if (hasFileVariables)
            {
                sb.AppendLine("            InitializeFileVariables();");
            }

            // Initialize request-level variables if present
            if (request.Variables.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("            // Request-level variable overrides");
                foreach (var variable in request.Variables.OrderBy(v => v.Key))
                {
                    sb.AppendLine($"            SetVariable(\"{Escape(variable.Key)}\", \"{Escape(variable.Value)}\");");
                }
            }

            // Call partial setup method
            sb.AppendLine($"            On{methodName}Setup();");
            sb.AppendLine();

            // Build the request
            sb.AppendLine($"            var request = new HttpRequestMessage(");
            sb.AppendLine($"                HttpMethod.{GetHttpMethodProperty(request.Method)},");
            sb.AppendLine($"                ResolveVariables(\"{Escape(request.Url)}\"));");

            // Add HTTP version if specified
            if (!string.IsNullOrEmpty(request.HttpVersion))
            {
                sb.AppendLine($"            request.Version = new Version(\"{GetHttpVersion(request.HttpVersion)}\");");
            }

            // Add headers
            if (request.Headers.Count > 0)
            {
                sb.AppendLine();
                foreach (var header in request.Headers.OrderBy(h => h.Key))
                {
                    sb.AppendLine($"            request.Headers.TryAddWithoutValidation(\"{Escape(header.Key)}\", ResolveVariables(\"{Escape(header.Value)}\"));");
                }
            }

            // Add body if present
            if (request.IsFileBody)
            {
                // File-based body
                sb.AppendLine();
                sb.AppendLine($"            var bodyFilePath = ResolveVariables(\"{Escape(request.BodyFilePath)}\");");
                sb.AppendLine($"            var bodyContent = await File.ReadAllBytesAsync(bodyFilePath);");

                var contentType = request.Headers.TryGetValue("Content-Type", out var ct) ? ct : "application/octet-stream";
                sb.AppendLine($"            request.Content = new ByteArrayContent(bodyContent);");
                sb.AppendLine($"            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(\"{Escape(contentType)}\");");
            }
            else if (!string.IsNullOrEmpty(request.Body))
            {
                sb.AppendLine();
                var contentType = request.Headers.TryGetValue("Content-Type", out var ct) ? ct : "application/json";
                sb.AppendLine($"            request.Content = new StringContent(");
                sb.AppendLine($"                ResolveVariables(@\"{EscapeVerbatim(request.Body)}\"),");
                sb.AppendLine($"                Encoding.UTF8,");
                sb.AppendLine($"                \"{Escape(contentType)}\");");
            }

            // Send request
            sb.AppendLine();
            sb.AppendLine("            var response = await HttpClient.SendAsync(request);");

            // Capture response if named (for chaining)
            if (!string.IsNullOrEmpty(request.Name))
            {
                sb.AppendLine($"            await CaptureResponseAsync(\"{Escape(request.Name)}\", response);");
            }

            // Generate assertions
            sb.AppendLine();
            GenerateAssertions(sb, cfg);

            // Call partial assert method
            sb.AppendLine();
            sb.AppendLine($"            On{methodName}Assert(response);");

            sb.AppendLine("        }");
        }

        /// <summary>
        /// Reads the generator options from the project's MSBuild properties.
        /// </summary>
        /// <param name="globalOptions">The global analyzer config options that carry the <c>build_property</c> values.</param>
        /// <returns>
        /// The generator options. The namespace falls back to <c>RootNamespace</c>, then to <c>GeneratedTests</c>.
        /// </returns>
        /// <example>
        /// <code>
        /// // Configuration can come from nested XML (preferred):
        /// // &lt;BreakdanceDotHttpConfig&gt;
        /// //   &lt;DotHttp&gt;
        /// //     &lt;TestFramework&gt;MSTest&lt;/TestFramework&gt;
        /// //   &lt;/DotHttp&gt;
        /// // &lt;/BreakdanceDotHttpConfig&gt;
        /// //
        /// // Or individual properties (for backwards compatibility):
        /// // &lt;BreakdanceDotHttp_TestFramework&gt;MSTest&lt;/BreakdanceDotHttp_TestFramework&gt;
        /// </code>
        /// </example>
        /// <remarks>
        /// The nested <c>BreakdanceDotHttpConfig</c> XML is read first, then each individual <c>BreakdanceDotHttp_*</c> property
        /// overrides the matching value.
        /// </remarks>
        internal static DotHttpConfig GetConfiguration(AnalyzerConfigOptions globalOptions)
        {
            var config = new DotHttpConfig();

            // First, try to parse nested XML configuration (single parse, no intermediate files)
            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttpConfig", out var xmlConfig) &&
                !string.IsNullOrWhiteSpace(xmlConfig))
            {
                DotHttpConfig.ParseFromXml(xmlConfig, config);
            }

            // Individual properties can override nested XML values (backwards compatibility)
            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_TestFramework", out var framework) &&
                !string.IsNullOrWhiteSpace(framework))
            {
                config.TestFramework = framework;
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_Namespace", out var ns) &&
                !string.IsNullOrWhiteSpace(ns))
            {
                config.Namespace = ns;
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_BasePath", out var basePath) &&
                !string.IsNullOrWhiteSpace(basePath))
            {
                config.BasePath = basePath;
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_UseFluentAssertions", out var fluentAssertions) &&
                !string.IsNullOrWhiteSpace(fluentAssertions))
            {
                config.UseFluentAssertions = string.Equals(fluentAssertions, "true", StringComparison.OrdinalIgnoreCase);
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_CheckStatusCode", out var checkStatus) &&
                !string.IsNullOrWhiteSpace(checkStatus))
            {
                config.CheckStatusCode = !string.Equals(checkStatus, "false", StringComparison.OrdinalIgnoreCase);
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_CheckContentType", out var checkContentType) &&
                !string.IsNullOrWhiteSpace(checkContentType))
            {
                config.CheckContentType = !string.Equals(checkContentType, "false", StringComparison.OrdinalIgnoreCase);
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_CheckBodyForErrors", out var checkBody) &&
                !string.IsNullOrWhiteSpace(checkBody))
            {
                config.CheckBodyForErrors = !string.Equals(checkBody, "false", StringComparison.OrdinalIgnoreCase);
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_LogResponseOnFailure", out var logResponse) &&
                !string.IsNullOrWhiteSpace(logResponse))
            {
                config.LogResponseOnFailure = !string.Equals(logResponse, "false", StringComparison.OrdinalIgnoreCase);
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_Environment", out var env) &&
                !string.IsNullOrWhiteSpace(env))
            {
                config.Environment = env;
            }

            if (globalOptions.TryGetValue("build_property.BreakdanceDotHttp_HttpClientType", out var httpClientType) &&
                !string.IsNullOrWhiteSpace(httpClientType))
            {
                config.HttpClientType = httpClientType;
            }

            // Fall back to RootNamespace if Namespace not set
            if (string.IsNullOrWhiteSpace(config.Namespace) &&
                globalOptions.TryGetValue("build_property.RootNamespace", out var rootNamespace) &&
                !string.IsNullOrWhiteSpace(rootNamespace))
            {
                config.Namespace = rootNamespace;
            }

            // Default namespace fallback
            if (string.IsNullOrWhiteSpace(config.Namespace))
            {
                config.Namespace = "GeneratedTests";
            }

            return config;
        }

        /// <summary>
        /// Gets the C# expression, relative to <see cref="System.Net.Http.HttpMethod"/>, for an HTTP method.
        /// </summary>
        /// <param name="method">The HTTP method, such as <c>GET</c> or <c>POST</c>, in any case.</param>
        /// <returns>
        /// The property name, such as <c>Get</c> or <c>Post</c>; a constructor call for <c>CONNECT</c>; or <c>Get</c> for an unknown method.
        /// </returns>
        internal static string GetHttpMethodProperty(string method)
        {
            return method.ToUpperInvariant() switch
            {
                "GET" => "Get",
                "POST" => "Post",
                "PUT" => "Put",
                "DELETE" => "Delete",
                "PATCH" => "Patch",
                "HEAD" => "Head",
                "OPTIONS" => "Options",
                "TRACE" => "Trace",
                "CONNECT" => "new HttpMethod(\"CONNECT\")",
                _ => "Get"
            };
        }

        /// <summary>
        /// Converts an HTTP version token to a version number.
        /// </summary>
        /// <param name="version">The version token, such as <c>HTTP/1.1</c> or <c>HTTP/2</c>.</param>
        /// <returns>
        /// The version number in <c>major.minor</c> form, such as <c>1.1</c> or <c>2.0</c>; or <c>1.1</c> when the token cannot be read.
        /// </returns>
        internal static string GetHttpVersion(string version)
        {
            if (string.IsNullOrEmpty(version))
            {
                return "1.1";
            }

            // Parse "HTTP/1.1" or "HTTP/2" or "HTTP/3" format using span
            var span = version.AsSpan();
            var httpPrefix = "HTTP/".AsSpan();

            var prefixIndex = span.IndexOf(httpPrefix, StringComparison.OrdinalIgnoreCase);
            if (prefixIndex < 0)
            {
                return "1.1";
            }

            var versionStart = prefixIndex + httpPrefix.Length;
            if (versionStart >= span.Length)
            {
                return "1.1";
            }

            // Find the end of the version number (digits and dots only)
            var versionSpan = span[versionStart..];
            var versionEnd = 0;
            foreach (var c in versionSpan)
            {
                if (char.IsDigit(c) || c == '.')
                {
                    versionEnd++;
                }
                else
                {
                    break;
                }
            }

            if (versionEnd == 0)
            {
                return "1.1";
            }

            var v = versionSpan[..versionEnd];

            // Ensure we have major.minor format
            if (v.IndexOf('.') < 0)
            {
                return $"{v.ToString()}.0";
            }

            return v.ToString();
        }

        /// <summary>
        /// Gets the name of the test method generated for a request.
        /// </summary>
        /// <param name="request">The request to name.</param>
        /// <returns>
        /// A valid C# method name.
        /// </returns>
        /// <remarks>
        /// The first available source wins:
        /// <list type="number">
        /// <item><description>The <c># @name</c> value, through <see cref="SanitizeMethodName"/>.</description></item>
        /// <item><description>The text after the <c>###</c> separator, dehumanized, with acronyms normalized.</description></item>
        /// <item><description>The URL path, without variables, host, or query, dehumanized and followed by <c>_{METHOD}</c>.</description></item>
        /// </list>
        /// </remarks>
        internal static string GetTestMethodName(DotHttpRequest request)
        {
            // Priority 1: Use @name if specified - sanitize but preserve camelCase
            if (!string.IsNullOrEmpty(request.Name))
            {
                return SanitizeMethodName(request.Name);
            }

            // Priority 2: Use separator title if present (no method suffix for human-readable titles)
            if (!string.IsNullOrEmpty(request.SeparatorTitle))
            {
                // Dehumanize handles most cases, then clean up to valid identifier
                var titleDehumanized = request.SeparatorTitle.Dehumanize().Replace(" ", "");
                titleDehumanized = CleanupAfterDehumanize(titleDehumanized);
                return NormalizeAcronyms(titleDehumanized);
            }

            // Priority 3: Use URL path
            var urlPart = request.Url;

            // Remove variable references for naming
            urlPart = VariableReferenceRegex.Replace(urlPart, "");

            // Remove protocol
            urlPart = ProtocolPrefixRegex.Replace(urlPart, "");

            // Remove host/domain portion (everything before first /)
            var pathStart = urlPart.IndexOf('/');
            if (pathStart >= 0)
            {
                urlPart = urlPart[pathStart..];
            }

            // Remove query string
            var queryStart = urlPart.IndexOf('?');
            if (queryStart >= 0)
            {
                urlPart = urlPart[..queryStart];
            }

            var dehumanized = CleanupAfterDehumanize(urlPart.Dehumanize().Replace(" ", ""));

            // If result is empty, use a default
            if (string.IsNullOrEmpty(dehumanized))
            {
                dehumanized = "Request";
            }

            return $"{dehumanized}_{request.Method}";
        }

        /// <summary>
        /// Capitalizes the first letter of a string and keeps the rest.
        /// </summary>
        /// <param name="input">The string to capitalize.</param>
        /// <returns>
        /// The string with its first letter in uppercase, or <paramref name="input"/> unchanged when it is <see langword="null"/>, empty, or already capitalized.
        /// </returns>
        internal static string CapitalizeFirst(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            if (char.IsUpper(input[0]))
            {
                return input;
            }

            return char.ToUpperInvariant(input[0]) + input[1..];
        }

        /// <summary>
        /// Converts each run of uppercase letters in a PascalCase string to title case.
        /// </summary>
        /// <param name="input">The string, which may contain all-caps acronyms.</param>
        /// <returns>
        /// The string with its acronyms normalized, so <c>URL</c> becomes <c>Url</c> and <c>API</c> becomes <c>Api</c>.
        /// </returns>
        /// <remarks>
        /// Humanizer's <c>Dehumanize</c> keeps acronyms in all caps. When a lowercase letter follows a run, the last capital
        /// starts the next word, so <c>AddDocumentURLContent</c> becomes <c>AddDocumentUrlContent</c>.
        /// </remarks>
        internal static string NormalizeAcronyms(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            var span = input.AsSpan();
            var result = new StringBuilder(input.Length);

            for (var i = 0; i < span.Length; i++)
            {
                var c = span[i];

                if (char.IsUpper(c))
                {
                    // Check if this is the start of an acronym (2+ consecutive uppercase letters)
                    var acronymLength = 1;
                    while (i + acronymLength < span.Length && char.IsUpper(span[i + acronymLength]))
                    {
                        acronymLength++;
                    }

                    if (acronymLength >= 2)
                    {
                        // Check if the next char after the acronym is lowercase (part of next word)
                        // In that case, the last uppercase letter belongs to the next word
                        var effectiveLength = acronymLength;
                        if (i + acronymLength < span.Length && char.IsLower(span[i + acronymLength]))
                        {
                            effectiveLength = acronymLength - 1;
                        }

                        // Append first letter as uppercase, rest as lowercase
                        result.Append(span[i]);
                        for (var j = 1; j < effectiveLength; j++)
                        {
                            result.Append(char.ToLowerInvariant(span[i + j]));
                        }
                        i += effectiveLength - 1; // -1 because loop will increment
                    }
                    else
                    {
                        result.Append(c);
                    }
                }
                else
                {
                    result.Append(c);
                }
            }

            return result.ToString();
        }

        /// <summary>
        /// Removes the characters that a C# identifier cannot contain from a dehumanized string.
        /// </summary>
        /// <param name="input">The output of Humanizer's <c>Dehumanize</c>.</param>
        /// <returns>
        /// The string with only ASCII letters, digits, and underscores, prefixed with <c>N</c> when it would not start with a letter;
        /// or an empty string when <paramref name="input"/> is <see langword="null"/> or whitespace.
        /// </returns>
        /// <remarks>
        /// Running after <c>Dehumanize</c> leaves fewer characters to check than sanitizing first.
        /// </remarks>
        internal static string CleanupAfterDehumanize(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            // Remove any characters that aren't valid in C# identifiers (letters, digits, underscores)
            var result = InvalidIdentifierCharRegex.Replace(input, "");

            // Ensure result starts with a letter (valid C# identifier requirement)
            if (!string.IsNullOrEmpty(result) && !char.IsLetter(result[0]))
            {
                result = "N" + result;
            }

            return result;
        }

        /// <summary>
        /// Reports the parse diagnostics of a .http file to the compiler.
        /// </summary>
        /// <param name="context">The source production context that receives the diagnostics.</param>
        /// <param name="file">The parsed file whose diagnostics are reported.</param>
        internal static void ReportDiagnostics(SourceProductionContext context, DotHttpFile file)
        {
            foreach (var diagnostic in file.Diagnostics)
            {
                context.ReportDiagnostic(diagnostic);
            }
        }

        /// <summary>
        /// Converts a string, such as a file name, into a valid C# class name.
        /// </summary>
        /// <param name="name">The name to convert.</param>
        /// <returns>
        /// A PascalCase class name, prefixed with <c>Http</c> when the name would not start with a letter;
        /// or <c>HttpTests</c> when <paramref name="name"/> is <see langword="null"/> or empty.
        /// </returns>
        internal static string SanitizeClassName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "HttpTests";
            }

            // Remove invalid characters and convert to PascalCase
            var result = InvalidIdentifierCharRegex.Replace(name, "_");

            // Ensure it starts with a letter
            if (!char.IsLetter(result[0]))
            {
                result = "Http" + result;
            }

            return ToPascalCase(result);
        }

        /// <summary>
        /// Converts a string, such as a request name, into a valid C# method name.
        /// </summary>
        /// <param name="name">The name to convert.</param>
        /// <returns>
        /// A PascalCase method name, prefixed with <c>Test</c> when the name would not start with a letter;
        /// or <c>Test</c> when <paramref name="name"/> is <see langword="null"/> or empty.
        /// </returns>
        internal static string SanitizeMethodName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "Test";
            }

            // Remove invalid characters
            var result = InvalidIdentifierCharRegex.Replace(name, "_");

            // Remove consecutive underscores
            result = ConsecutiveUnderscoreRegex.Replace(result, "_");

            // Remove leading/trailing underscores
            result = result.Trim('_');

            // Ensure it starts with a letter
            if (string.IsNullOrEmpty(result) || !char.IsLetter(result[0]))
            {
                result = "Test" + result;
            }

            return ToPascalCase(result);
        }

        /// <summary>
        /// Converts a string to PascalCase.
        /// </summary>
        /// <param name="input">The string to convert.</param>
        /// <returns>
        /// The PascalCase string, or <paramref name="input"/> unchanged when it is <see langword="null"/> or empty.
        /// </returns>
        /// <remarks>
        /// <para>
        /// Delimited input (snake_case or kebab-case, split on underscores, hyphens, or spaces) has the first letter of each word
        /// capitalized and the rest lowercased, so <c>HELLO_WORLD</c> becomes <c>HelloWorld</c>.
        /// </para>
        /// <para>
        /// Non-delimited input (camelCase) has only its first letter capitalized and keeps its existing case, so
        /// <c>batchAddDocuments</c> becomes <c>BatchAddDocuments</c>.
        /// </para>
        /// </remarks>
        internal static string ToPascalCase(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            var span = input.AsSpan();

            // Check if input has any delimiters
            var hasDelimiters = false;
            foreach (var c in span)
            {
                if (c is '_' or '-' or ' ')
                {
                    hasDelimiters = true;
                    break;
                }
            }

            var result = new StringBuilder(input.Length);

            if (hasDelimiters)
            {
                // Snake_case or kebab-case: standard PascalCase conversion
                var capitalizeNext = true;
                foreach (var c in span)
                {
                    if (c is '_' or '-' or ' ')
                    {
                        capitalizeNext = true;
                    }
                    else if (capitalizeNext)
                    {
                        result.Append(char.ToUpperInvariant(c));
                        capitalizeNext = false;
                    }
                    else
                    {
                        result.Append(char.ToLowerInvariant(c));
                    }
                }
            }
            else
            {
                // No delimiters (already camelCase or PascalCase): just uppercase first letter, preserve rest
                result.Append(char.ToUpperInvariant(span[0]));
                for (var i = 1; i < span.Length; i++)
                {
                    result.Append(span[i]);
                }
            }

            return result.ToString();
        }

        #endregion

    }

}

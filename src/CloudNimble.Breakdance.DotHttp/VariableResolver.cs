// This file contains runtime code, not analyzer code. Environment variable access is allowed at runtime.
#pragma warning disable RS1035

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Substitutes <c>{{variable}}</c> references in .http file text. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// var resolver = new VariableResolver();
    /// resolver.SetVariable("baseUrl", "https://api.example.com");
    /// resolver.SetVariable("apiKey", "my-secret-key");
    /// var result = resolver.Resolve("GET {{baseUrl}}/users?key={{apiKey}}");
    /// // result = "GET https://api.example.com/users?key=my-secret-key"
    /// </code>
    /// </example>
    /// <remarks>
    /// The resolver substitutes simple variables and the dynamic variables of the Microsoft .http file specification,
    /// such as <c>$datetime</c>, <c>$randomInt</c>, and <c>$guid</c>. It detects response references but leaves resolving them
    /// to <see cref="ResponseCapture"/>. Variable names are case-sensitive.
    /// </remarks>
    public sealed partial class VariableResolver
    {

        #region Fields

        private readonly Dictionary<string, string> _variables = new(StringComparer.Ordinal);
        private readonly Random _random = new();

        #endregion

        #region Public Methods

        /// <summary>
        /// Removes every variable that has been set.
        /// </summary>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// resolver.SetVariable("foo", "bar");
        /// resolver.Clear();
        /// // All variables are now removed
        /// </code>
        /// </example>
        public void Clear()
        {
            _variables.Clear();
        }

        /// <summary>
        /// Gets the names of the requests that a string's response references point to.
        /// </summary>
        /// <param name="input">The text to search.</param>
        /// <returns>
        /// A set of the referenced request names, which is empty when <paramref name="input"/> is <see langword="null"/>, empty, or has no references.
        /// </returns>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// var input = "Authorization: Bearer {{login.response.body.$.token}}";
        /// var names = resolver.GetResponseReferenceNames(input);
        /// // names contains "login"
        /// </code>
        /// </example>
        public HashSet<string> GetResponseReferenceNames(string input)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);

            if (string.IsNullOrEmpty(input))
            {
                return names;
            }

            var matches = ResponseReferenceRegex().Matches(input);
            foreach (Match match in matches)
            {
                names.Add(match.Groups[1].Value);
            }

            return names;
        }

        /// <summary>
        /// Gets the names of the simple <c>{{variable}}</c> references in a string.
        /// </summary>
        /// <param name="input">The text to search.</param>
        /// <returns>
        /// A set of the variable names, which is empty when <paramref name="input"/> is <see langword="null"/>, empty, or has no references.
        /// Dynamic variables and response references are not included.
        /// </returns>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// var input = "{{baseUrl}}/users/{{userId}}";
        /// var names = resolver.GetVariableNames(input);
        /// // names contains "baseUrl" and "userId"
        /// </code>
        /// </example>
        public HashSet<string> GetVariableNames(string input)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);

            if (string.IsNullOrEmpty(input))
            {
                return names;
            }

            var matches = SimpleVariableRegex().Matches(input);
            foreach (Match match in matches)
            {
                names.Add(match.Groups[1].Value);
            }

            return names;
        }

        /// <summary>
        /// Determines whether a string contains a response reference, such as <c>{{name.response.body.$.path}}</c>.
        /// </summary>
        /// <param name="input">The text to check.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="input"/> contains a response reference; otherwise, <see langword="false"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// var hasRefs = resolver.HasResponseReferences("Bearer {{login.response.body.$.token}}");
        /// // hasRefs = true
        /// </code>
        /// </example>
        public bool HasResponseReferences(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return false;
            }

            return ResponseReferenceRegex().IsMatch(input);
        }

        /// <summary>
        /// Determines whether a string still contains any variable, dynamic variable, or response reference.
        /// </summary>
        /// <param name="input">The text to check, usually the output of <see cref="Resolve(string)"/>.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="input"/> contains an unresolved reference; otherwise, <see langword="false"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// resolver.SetVariable("baseUrl", "https://api.example.com");
        /// var resolved = resolver.Resolve("{{baseUrl}}/{{userId}}");
        /// var hasUnresolved = resolver.HasUnresolvedVariables(resolved);
        /// // hasUnresolved = true (userId was not set)
        /// </code>
        /// </example>
        public bool HasUnresolvedVariables(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return false;
            }

            return SimpleVariableRegex().IsMatch(input) ||
                   ResponseReferenceRegex().IsMatch(input) ||
                   DynamicVariableRegex().IsMatch(input);
        }

        /// <summary>
        /// Substitutes the dynamic variables, then the simple variables, in a string.
        /// </summary>
        /// <param name="input">The text, which may contain <c>{{variable}}</c> references.</param>
        /// <returns>
        /// The text with its references substituted, or <paramref name="input"/> unchanged when it is <see langword="null"/> or empty.
        /// A variable that has not been set is left as written.
        /// </returns>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// resolver.SetVariable("baseUrl", "https://api.example.com");
        /// var result = resolver.Resolve("GET {{baseUrl}}/users");
        /// // result = "GET https://api.example.com/users"
        /// </code>
        /// </example>
        public string Resolve(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            // First resolve dynamic variables
            var result = ResolveDynamicVariables(input);

            // Then resolve simple variables
            result = ResolveSimpleVariables(result);

            return result;
        }

        /// <summary>
        /// Substitutes the dynamic variables, such as <c>{{$datetime}}</c>, <c>{{$randomInt}}</c>, and <c>{{$timestamp}}</c>, in a string.
        /// </summary>
        /// <param name="input">The text to resolve.</param>
        /// <returns>
        /// The text with its dynamic variables substituted, or <paramref name="input"/> unchanged when it is <see langword="null"/> or empty.
        /// An unknown dynamic variable is left as written.
        /// </returns>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// var result = resolver.ResolveDynamicVariables("ID: {{$guid}}");
        /// // result = "ID: 550e8400-e29b-41d4-a716-446655440000" (example GUID)
        /// </code>
        /// </example>
        public string ResolveDynamicVariables(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            return DynamicVariableRegex().Replace(input, match =>
            {
                var functionName = match.Groups[1].Value.ToLowerInvariant();
                var arguments = match.Groups[2].Success ? match.Groups[2].Value.Trim() : null;

                return ResolveDynamicVariable(functionName, arguments);
            });
        }

        /// <summary>
        /// Substitutes the simple <c>{{variable}}</c> references in a string.
        /// </summary>
        /// <param name="input">The text to resolve.</param>
        /// <returns>
        /// The text with its variables substituted, or <paramref name="input"/> unchanged when it is <see langword="null"/> or empty.
        /// A variable that has not been set is left as written.
        /// </returns>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// resolver.SetVariable("name", "John");
        /// var result = resolver.ResolveSimpleVariables("Hello, {{name}}!");
        /// // result = "Hello, John!"
        /// </code>
        /// </example>
        public string ResolveSimpleVariables(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            return SimpleVariableRegex().Replace(input, match =>
            {
                var variableName = match.Groups[1].Value;
                if (_variables.TryGetValue(variableName, out var value))
                {
                    return value;
                }
                // Return original if not found (may be resolved later or is invalid)
                return match.Value;
            });
        }

        /// <summary>
        /// Sets the value of a variable, replacing any earlier value.
        /// </summary>
        /// <param name="name">The case-sensitive variable name, without the <c>@</c> prefix or the <c>{{ }}</c> braces.</param>
        /// <param name="value">The value to substitute for the variable.</param>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// resolver.SetVariable("baseUrl", "https://api.example.com");
        /// </code>
        /// </example>
        public void SetVariable(string name, string value)
        {
            _variables[name] = value;
        }

        /// <summary>
        /// Sets the values of several variables, replacing any earlier values.
        /// </summary>
        /// <param name="variables">The variable values keyed by name, or <see langword="null"/> to set nothing.</param>
        /// <example>
        /// <code>
        /// var resolver = new VariableResolver();
        /// resolver.SetVariables(new Dictionary&lt;string, string&gt;
        /// {
        ///     ["baseUrl"] = "https://api.example.com",
        ///     ["apiKey"] = "secret-key"
        /// });
        /// </code>
        /// </example>
        public void SetVariables(IDictionary<string, string> variables)
        {
            if (variables is null)
            {
                return;
            }

            foreach (var kvp in variables)
            {
                _variables[kvp.Key] = kvp.Value;
            }
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Adds an offset to a date and time.
        /// </summary>
        /// <param name="dateTime">The date and time to adjust.</param>
        /// <param name="offsetValue">The number of units to add. A negative number moves back in time.</param>
        /// <param name="offsetUnit">The case-sensitive unit: <c>ms</c>, <c>s</c>, <c>m</c>, <c>h</c>, <c>d</c>, <c>w</c>, <c>M</c>, or <c>y</c>.</param>
        /// <returns>
        /// The adjusted date and time, or <paramref name="dateTime"/> unchanged when the unit is not recognized.
        /// </returns>
        /// <remarks>
        /// The units are milliseconds, seconds, minutes, hours, days, weeks, months, and years. Lowercase <c>m</c> is minutes
        /// and uppercase <c>M</c> is months.
        /// </remarks>
        internal static DateTimeOffset ApplyOffset(DateTimeOffset dateTime, int offsetValue, string offsetUnit)
        {
            return offsetUnit switch
            {
                "ms" => dateTime.AddMilliseconds(offsetValue),
                "s" => dateTime.AddSeconds(offsetValue),
                "m" => dateTime.AddMinutes(offsetValue),
                "h" => dateTime.AddHours(offsetValue),
                "d" => dateTime.AddDays(offsetValue),
                "w" => dateTime.AddDays(offsetValue * 7),
                "M" => dateTime.AddMonths(offsetValue),
                "y" => dateTime.AddYears(offsetValue),
                _ => dateTime
            };
        }

        /// <summary>
        /// Parses the format and offset arguments of a date and time dynamic variable.
        /// </summary>
        /// <param name="arguments">The arguments, such as <c>rfc1123 1 d</c> or <c>-5 h</c>.</param>
        /// <param name="format">When this method returns, contains the format, or <see langword="null"/> when none is given. This parameter is treated as uninitialized.</param>
        /// <param name="offsetValue">When this method returns, contains the offset amount, or 0 when none is given. This parameter is treated as uninitialized.</param>
        /// <param name="offsetUnit">When this method returns, contains the offset unit, or <see langword="null"/> when none is given. This parameter is treated as uninitialized.</param>
        /// <remarks>
        /// The format comes first and is <c>rfc1123</c>, <c>iso8601</c>, or a custom format, optionally in single or double quotes.
        /// The offset follows as a number and a unit (<c>ms</c>, <c>s</c>, <c>m</c>, <c>h</c>, <c>d</c>, <c>w</c>, <c>M</c>, or <c>y</c>).
        /// </remarks>
        internal static void ParseDateTimeArguments(string arguments, out string format, out int offsetValue, out string offsetUnit)
        {
            format = null;
            offsetValue = 0;
            offsetUnit = null;

            if (string.IsNullOrWhiteSpace(arguments))
            {
                return;
            }

            var parts = arguments.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var index = 0;

            // Check for format (rfc1123, iso8601, or quoted string)
            if (parts.Length > 0)
            {
                var firstPart = parts[0];

                // Check for quoted format string
                if (firstPart.StartsWith("\"") || firstPart.StartsWith("'"))
                {
                    // Find the closing quote
                    var quoteChar = firstPart[0];
                    var formatBuilder = new System.Text.StringBuilder();
                    formatBuilder.Append(firstPart[1..]);

                    while (index < parts.Length)
                    {
                        var part = parts[index];
                        if (part.EndsWith(quoteChar.ToString()))
                        {
                            if (index == 0)
                            {
                                format = part[1..^1];
                            }
                            else
                            {
                                formatBuilder.Append(' ');
                                formatBuilder.Append(part[..^1]);
                                format = formatBuilder.ToString();
                            }
                            index++;
                            break;
                        }
                        else if (index > 0)
                        {
                            formatBuilder.Append(' ');
                            formatBuilder.Append(part);
                        }
                        index++;
                    }
                }
                // Check for named format
                else if (firstPart.Equals("rfc1123", StringComparison.OrdinalIgnoreCase) ||
                         firstPart.Equals("iso8601", StringComparison.OrdinalIgnoreCase))
                {
                    format = firstPart.ToLowerInvariant();
                    index++;
                }
                // Check if it's a number (offset without format)
                else if (int.TryParse(firstPart, out _))
                {
                    // No format, starts with offset
                }
                else
                {
                    // Assume it's a custom format without quotes
                    format = firstPart;
                    index++;
                }
            }

            // Parse offset: number unit
            if (index < parts.Length && int.TryParse(parts[index], out var parsedOffset))
            {
                offsetValue = parsedOffset;
                index++;

                if (index < parts.Length)
                {
                    offsetUnit = parts[index];
                }
            }
        }

        /// <summary>
        /// Resolves a <c>$datetime</c> variable to the current UTC date and time.
        /// </summary>
        /// <param name="arguments">The format and offset arguments, or <see langword="null"/> for none.</param>
        /// <returns>
        /// The UTC date and time, offset as requested, in ISO 8601 format unless another format is given.
        /// </returns>
        /// <example>
        /// <code>
        /// // {{$datetime}} -> ISO 8601 format
        /// // {{$datetime rfc1123}} -> RFC 1123 format
        /// // {{$datetime "dd-MM-yyyy"}} -> Custom format
        /// // {{$datetime rfc1123 1 d}} -> Tomorrow in RFC 1123 format
        /// // {{$datetime iso8601 -1 y}} -> One year ago in ISO 8601 format
        /// </code>
        /// </example>
        internal string ResolveDatetime(string arguments)
        {
            ParseDateTimeArguments(arguments, out var format, out var offsetValue, out var offsetUnit);

            var now = DateTimeOffset.UtcNow;

            if (offsetUnit is not null)
            {
                now = ApplyOffset(now, offsetValue, offsetUnit);
            }

            return FormatDateTime(now, format);
        }

        /// <summary>
        /// Resolves a <c>$dotEnv</c> variable.
        /// </summary>
        /// <param name="variableName">The name of the variable to resolve.</param>
        /// <returns>
        /// The value of the variable, or an empty string when it is not set.
        /// </returns>
        /// <remarks>
        /// No .env file is read yet; the value comes from the process environment, as with <c>$processEnv</c>.
        /// Full .env file loading would need a project-specific implementation.
        /// </remarks>
        internal string ResolveDotEnv(string variableName)
        {
            // .env file loading would need to be implemented based on project requirements
            // For now, fall back to process environment
            return ResolveProcessEnv(variableName);
        }

        /// <summary>
        /// Resolves one dynamic variable by its function name.
        /// </summary>
        /// <param name="functionName">The lowercase function name, without the <c>$</c>, such as <c>datetime</c> or <c>guid</c>.</param>
        /// <param name="arguments">The arguments that follow the function name, or <see langword="null"/> for none.</param>
        /// <returns>
        /// The resolved value, or the variable as written when the function is not recognized.
        /// </returns>
        /// <remarks>
        /// The supported functions are <c>datetime</c>, <c>localDatetime</c>, <c>timestamp</c>, <c>randomInt</c>, <c>guid</c>,
        /// <c>processEnv</c>, and <c>dotEnv</c>.
        /// </remarks>
        internal string ResolveDynamicVariable(string functionName, string arguments)
        {
            switch (functionName)
            {
                case "datetime":
                    return ResolveDatetime(arguments);

                case "localdatetime":
                    return ResolveLocalDatetime(arguments);

                case "timestamp":
                    return ResolveTimestamp(arguments);

                case "randomint":
                    return ResolveRandomInt(arguments);

                case "guid":
                    return Guid.NewGuid().ToString();

                case "processenv":
                    return ResolveProcessEnv(arguments);

                case "dotenv":
                    return ResolveDotEnv(arguments);

                default:
                    // Return original for unknown dynamic variables
                    return arguments is not null ? $"{{{{${functionName} {arguments}}}}}" : $"{{{{${functionName}}}}}";
            }
        }

        /// <summary>
        /// Resolves a <c>$localDatetime</c> variable to the current local date and time.
        /// </summary>
        /// <param name="arguments">The format and offset arguments, or <see langword="null"/> for none.</param>
        /// <returns>
        /// The local date and time, offset as requested, in ISO 8601 format with the time zone offset unless another format is given.
        /// </returns>
        /// <example>
        /// <code>
        /// // {{$localDatetime}} -> Local time with timezone
        /// // {{$localDatetime "dd-MM-yyyy"}} -> Custom format
        /// // {{$localDatetime 1 h}} -> One hour from now
        /// </code>
        /// </example>
        internal string ResolveLocalDatetime(string arguments)
        {
            ParseDateTimeArguments(arguments, out var format, out var offsetValue, out var offsetUnit);

            var now = DateTimeOffset.Now;

            if (offsetUnit is not null)
            {
                now = ApplyOffset(now, offsetValue, offsetUnit);
            }

            return FormatLocalDateTime(now, format);
        }

        /// <summary>
        /// Resolves a <c>$processEnv</c> variable from the process environment.
        /// </summary>
        /// <param name="variableName">The name of the environment variable. Surrounding whitespace is ignored.</param>
        /// <returns>
        /// The value of the environment variable, or an empty string when it is not set or <paramref name="variableName"/> is <see langword="null"/> or empty.
        /// </returns>
        internal string ResolveProcessEnv(string variableName)
        {
            if (string.IsNullOrEmpty(variableName))
            {
                return string.Empty;
            }

            return Environment.GetEnvironmentVariable(variableName.Trim()) ?? string.Empty;
        }

        /// <summary>
        /// Resolves a <c>$randomInt</c> variable to a random integer.
        /// </summary>
        /// <param name="arguments">The upper bound as <c>max</c>, or the range as <c>min max</c>; or <see langword="null"/> for any non-negative integer.</param>
        /// <returns>
        /// A random integer, as text, that is at least the lower bound and less than the upper bound.
        /// </returns>
        /// <example>
        /// <code>
        /// // {{$randomInt}} -> 0 up to, but not including, int.MaxValue
        /// // {{$randomInt 100}} -> 0 up to, but not including, 100
        /// // {{$randomInt 10 100}} -> 10 up to, but not including, 100
        /// </code>
        /// </example>
        internal string ResolveRandomInt(string arguments)
        {
            if (string.IsNullOrEmpty(arguments))
            {
                return _random.Next(0, int.MaxValue).ToString();
            }

            // Parse min max format: "min max" or just "max"
            var parts = arguments.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 1 && int.TryParse(parts[0], out var max))
            {
                return _random.Next(0, max).ToString();
            }

            if (parts.Length >= 2 &&
                int.TryParse(parts[0], out var min) &&
                int.TryParse(parts[1], out var maxVal))
            {
                return _random.Next(min, maxVal).ToString();
            }

            return _random.Next(0, int.MaxValue).ToString();
        }

        /// <summary>
        /// Resolves a <c>$timestamp</c> variable to the current Unix time.
        /// </summary>
        /// <param name="arguments">The offset arguments, such as <c>1 d</c> for one day from now; or <see langword="null"/> for none.</param>
        /// <returns>
        /// The number of seconds since the Unix epoch, offset as requested, as text.
        /// </returns>
        /// <example>
        /// <code>
        /// // {{$timestamp}} -> Current Unix timestamp
        /// // {{$timestamp 1 d}} -> Tomorrow's Unix timestamp
        /// // {{$timestamp -1 h}} -> One hour ago
        /// </code>
        /// </example>
        internal string ResolveTimestamp(string arguments)
        {
            var now = DateTimeOffset.UtcNow;

            if (!string.IsNullOrWhiteSpace(arguments))
            {
                ParseDateTimeArguments(arguments, out _, out var offsetValue, out var offsetUnit);

                if (offsetUnit is not null)
                {
                    now = ApplyOffset(now, offsetValue, offsetUnit);
                }
            }

            return now.ToUnixTimeSeconds().ToString();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Formats a UTC date and time.
        /// </summary>
        /// <param name="dateTime">The date and time to format.</param>
        /// <param name="format"><c>rfc1123</c>, <c>iso8601</c>, a custom format string, or <see langword="null"/> for ISO 8601.</param>
        /// <returns>
        /// The formatted date and time. An invalid custom format falls back to ISO 8601.
        /// </returns>
        private static string FormatDateTime(DateTimeOffset dateTime, string format)
        {
            if (string.IsNullOrEmpty(format) || format == "iso8601")
            {
                return dateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            }

            if (format == "rfc1123")
            {
                return dateTime.ToString("R", CultureInfo.InvariantCulture);
            }

            try
            {
                return dateTime.ToString(format, CultureInfo.InvariantCulture);
            }
            catch
            {
                return dateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Formats a local date and time.
        /// </summary>
        /// <param name="dateTime">The date and time to format.</param>
        /// <param name="format"><c>rfc1123</c>, <c>iso8601</c>, a custom format string, or <see langword="null"/> for ISO 8601.</param>
        /// <returns>
        /// The formatted date and time; ISO 8601 output includes the time zone offset. An invalid custom format falls back to ISO 8601.
        /// </returns>
        private static string FormatLocalDateTime(DateTimeOffset dateTime, string format)
        {
            if (string.IsNullOrEmpty(format) || format == "iso8601")
            {
                return dateTime.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
            }

            if (format == "rfc1123")
            {
                return dateTime.ToString("R", CultureInfo.InvariantCulture);
            }

            try
            {
                return dateTime.ToString(format, CultureInfo.InvariantCulture);
            }
            catch
            {
                return dateTime.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
            }
        }

        #endregion

        #region Regex Patterns

        // Pattern constants - single source of truth for both GeneratedRegex and compiled Regex
        private const string DynamicVariablePattern = @"\{\{\$(\w+)(?:\s+(.+?))?\}\}";
        private const string ResponseReferencePattern = @"\{\{(\w+)\.(response|request)\.(body|headers)\.([^}]+)\}\}";
        private const string SimpleVariablePattern = @"\{\{(\w+)\}\}";

#if NET10_0_OR_GREATER
        /// <summary>
        /// Gets the regular expression that matches a dynamic variable, <c>{{$functionName arguments}}</c>.
        /// </summary>
        /// <returns>
        /// The source-generated regular expression.
        /// </returns>
        [GeneratedRegex(DynamicVariablePattern, RegexOptions.CultureInvariant)]
        internal static partial Regex DynamicVariableRegex();

        /// <summary>
        /// Gets the regular expression that matches a response reference, such as <c>{{name.response.body.$.path}}</c>.
        /// </summary>
        /// <returns>
        /// The source-generated regular expression.
        /// </returns>
        [GeneratedRegex(ResponseReferencePattern, RegexOptions.CultureInvariant)]
        internal static partial Regex ResponseReferenceRegex();

        /// <summary>
        /// Gets the regular expression that matches a simple variable reference, <c>{{variableName}}</c>.
        /// </summary>
        /// <returns>
        /// The source-generated regular expression.
        /// </returns>
        [GeneratedRegex(SimpleVariablePattern, RegexOptions.CultureInvariant)]
        internal static partial Regex SimpleVariableRegex();
#else
        private static readonly Regex _dynamicVariableRegex = new Regex(
            DynamicVariablePattern,
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex _responseReferenceRegex = new Regex(
            ResponseReferencePattern,
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex _simpleVariableRegex = new Regex(
            SimpleVariablePattern,
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        internal static Regex DynamicVariableRegex() => _dynamicVariableRegex;
        internal static Regex ResponseReferenceRegex() => _responseReferenceRegex;
        internal static Regex SimpleVariableRegex() => _simpleVariableRegex;
#endif

        #endregion

    }

}

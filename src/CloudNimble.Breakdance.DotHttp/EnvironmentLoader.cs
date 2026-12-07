// This file contains runtime code, not analyzer code. File I/O is allowed at runtime.
#pragma warning disable RS1035

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CloudNimble.Breakdance.DotHttp.Models;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Provides methods that load <c>http-client.env.json</c> files and resolve their variables for an environment.
    /// </summary>
    /// <example>
    /// <code>
    /// var loader = new EnvironmentLoader();
    /// var environment = loader.LoadFromFile("http-client.env.json");
    /// var variables = loader.GetResolvedVariables(environment, "dev");
    /// </code>
    /// </example>
    /// <remarks>
    /// The loader handles <c>$shared</c> variables, environment-specific values, provider-based secrets,
    /// and overrides from an <c>http-client.env.json.user</c> file.
    /// </remarks>
    public class EnvironmentLoader
    {

        #region Public Methods

        /// <summary>
        /// Resolves the variables for the specified environment, including the <c>$shared</c> values.
        /// </summary>
        /// <param name="environment">The loaded environment file.</param>
        /// <param name="environmentName">The name of the environment, such as <c>dev</c> or <c>staging</c>. An unknown name yields only the shared values.</param>
        /// <returns>
        /// A dictionary of variable values keyed by name, where an environment-specific value replaces a shared value of the same name,
        /// and each secret is replaced by a <c>{{secret:provider:secretName}}</c> placeholder.
        /// </returns>
        /// <example>
        /// <code>
        /// var loader = new EnvironmentLoader();
        /// var env = loader.LoadFromFile("http-client.env.json");
        /// var devVars = loader.GetResolvedVariables(env, "dev");
        /// // devVars contains merged $shared and dev-specific variables
        /// </code>
        /// </example>
        public Dictionary<string, string> GetResolvedVariables(DotHttpEnvironment environment, string environmentName)
        {
            var result = new Dictionary<string, string>();

            // Start with shared variables
            foreach (var kvp in environment.Shared)
            {
                result[kvp.Key] = ResolveValue(kvp.Value);
            }

            // Override with environment-specific variables
            if (environment.Environments.TryGetValue(environmentName, out var envVars))
            {
                foreach (var kvp in envVars)
                {
                    result[kvp.Key] = ResolveValue(kvp.Value);
                }
            }

            return result;
        }

        /// <summary>
        /// Loads an environment file from disk.
        /// </summary>
        /// <param name="filePath">The path of the <c>http-client.env.json</c> file.</param>
        /// <returns>
        /// The parsed environment file, or an empty one when <paramref name="filePath"/> does not exist.
        /// </returns>
        /// <example>
        /// <code>
        /// var loader = new EnvironmentLoader();
        /// var environment = loader.LoadFromFile("http-client.env.json");
        /// foreach (var envName in environment.Environments.Keys)
        /// {
        ///     Console.WriteLine($"Environment: {envName}");
        /// }
        /// </code>
        /// </example>
        public DotHttpEnvironment LoadFromFile(string filePath)
        {
            if (!File.Exists(filePath))
            {
                return new DotHttpEnvironment();
            }

            var content = File.ReadAllText(filePath);
            return Parse(content);
        }

        /// <summary>
        /// Merges the values from a user override file into an environment.
        /// </summary>
        /// <param name="baseEnvironment">The environment loaded from <c>http-client.env.json</c>. This instance is modified in place.</param>
        /// <param name="userFilePath">The path of the <c>http-client.env.json.user</c> file.</param>
        /// <returns>
        /// <paramref name="baseEnvironment"/>, with the user values merged in; or unchanged when <paramref name="userFilePath"/> does not exist.
        /// </returns>
        /// <example>
        /// <code>
        /// var loader = new EnvironmentLoader();
        /// var baseEnv = loader.LoadFromFile("http-client.env.json");
        /// var mergedEnv = loader.MergeWithUserOverrides(baseEnv, "http-client.env.json.user");
        /// </code>
        /// </example>
        /// <remarks>
        /// A user value replaces the base value of the same name. Environments that only the user file defines are added.
        /// </remarks>
        public DotHttpEnvironment MergeWithUserOverrides(DotHttpEnvironment baseEnvironment, string userFilePath)
        {
            if (!File.Exists(userFilePath))
            {
                return baseEnvironment;
            }

            var userEnvironment = LoadFromFile(userFilePath);

            // Merge shared variables
            foreach (var kvp in userEnvironment.Shared)
            {
                baseEnvironment.Shared[kvp.Key] = kvp.Value;
            }

            // Merge environment-specific variables
            foreach (var env in userEnvironment.Environments)
            {
                if (!baseEnvironment.Environments.ContainsKey(env.Key))
                {
                    baseEnvironment.Environments[env.Key] = new Dictionary<string, EnvironmentValue>();
                }

                foreach (var kvp in env.Value)
                {
                    baseEnvironment.Environments[env.Key][kvp.Key] = kvp.Value;
                }
            }

            return baseEnvironment;
        }

        /// <summary>
        /// Parses the JSON text of an environment file.
        /// </summary>
        /// <param name="jsonContent">The JSON text of an <c>http-client.env.json</c> file.</param>
        /// <returns>
        /// The parsed environment file, or an empty one when <paramref name="jsonContent"/> is <see langword="null"/> or whitespace.
        /// </returns>
        /// <exception cref="JsonException">
        /// <paramref name="jsonContent"/> is not valid JSON.
        /// </exception>
        /// <example>
        /// <code>
        /// var loader = new EnvironmentLoader();
        /// var json = @"{
        ///   ""$shared"": { ""ApiVersion"": ""v2"" },
        ///   ""dev"": { ""HostAddress"": ""https://localhost:5001"" }
        /// }";
        /// var environment = loader.Parse(json);
        /// </code>
        /// </example>
        public DotHttpEnvironment Parse(string jsonContent)
        {
            var environment = new DotHttpEnvironment();

            if (string.IsNullOrWhiteSpace(jsonContent))
            {
                return environment;
            }

            using var document = JsonDocument.Parse(jsonContent);
            var root = document.RootElement;

            foreach (var property in root.EnumerateObject())
            {
                if (property.Name == "$shared")
                {
                    environment.Shared = ParseEnvironmentValues(property.Value);
                }
                else
                {
                    environment.Environments[property.Name] = ParseEnvironmentValues(property.Value);
                }
            }

            return environment;
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Parses a JSON object whose properties define environment variables.
        /// </summary>
        /// <param name="element">The JSON object to parse.</param>
        /// <returns>
        /// A dictionary of values keyed by variable name.
        /// </returns>
        /// <remarks>
        /// Each property may be a plain value or a provider-based secret object.
        /// </remarks>
        internal Dictionary<string, EnvironmentValue> ParseEnvironmentValues(JsonElement element)
        {
            var result = new Dictionary<string, EnvironmentValue>();

            foreach (var property in element.EnumerateObject())
            {
                result[property.Name] = ParseValue(property.Value);
            }

            return result;
        }

        /// <summary>
        /// Parses one JSON value into an environment value.
        /// </summary>
        /// <param name="element">The JSON value to parse.</param>
        /// <returns>
        /// The parsed value.
        /// </returns>
        /// <remarks>
        /// Strings, numbers, booleans, and <see langword="null"/> become plain values. An object becomes a secret reference
        /// built from its <c>provider</c>, <c>secretName</c>, <c>resourceId</c>, and <c>value</c> properties.
        /// </remarks>
        internal EnvironmentValue ParseValue(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    return EnvironmentValue.FromString(element.GetString());

                case JsonValueKind.Object:
                    // Provider-based secret
                    var envValue = new EnvironmentValue();

                    if (element.TryGetProperty("provider", out var providerElement))
                    {
                        envValue.Provider = providerElement.GetString();
                    }

                    if (element.TryGetProperty("secretName", out var secretNameElement))
                    {
                        envValue.SecretName = secretNameElement.GetString();
                    }

                    if (element.TryGetProperty("resourceId", out var resourceIdElement))
                    {
                        envValue.ResourceId = resourceIdElement.GetString();
                    }

                    if (element.TryGetProperty("value", out var valueElement))
                    {
                        envValue.Value = valueElement.GetString();
                    }

                    return envValue;

                case JsonValueKind.Number:
                    return EnvironmentValue.FromString(element.GetRawText());

                case JsonValueKind.True:
                    return EnvironmentValue.FromString("true");

                case JsonValueKind.False:
                    return EnvironmentValue.FromString("false");

                case JsonValueKind.Null:
                    return EnvironmentValue.FromString(null);

                default:
                    return EnvironmentValue.FromString(element.GetRawText());
            }
        }

        /// <summary>
        /// Converts an environment value to the string that variable substitution uses.
        /// </summary>
        /// <param name="value">The value to convert, or <see langword="null"/>.</param>
        /// <returns>
        /// The plain value; a <c>{{secret:provider:secretName}}</c> placeholder for a secret; or <see langword="null"/>
        /// when <paramref name="value"/> is <see langword="null"/>.
        /// </returns>
        /// <remarks>
        /// Secrets are not read here, so the source generator never needs access to them. The placeholder is resolved when the tests run.
        /// </remarks>
        internal string ResolveValue(EnvironmentValue value)
        {
            if (value == null)
            {
                return null;
            }

            if (!value.IsSecret)
            {
                return value.Value;
            }

            // For secret providers, we return a placeholder.
            // The actual resolution happens at runtime when the tests execute.
            // This allows the generator to work without secrets access.
            return $"{{{{secret:{value.Provider}:{value.SecretName}}}}}";
        }

        #endregion

    }

}

using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.DotHttp.Models;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Defines the core behavior of tests generated from .http files and provides a base for them: the HTTP client,
    /// variable resolution, and the response capture that request chaining needs.
    /// </summary>
    /// <example>
    /// <code>
    /// public partial class ApiTests : DotHttpTestBase
    /// {
    ///     protected override HttpMessageHandler CreateHttpMessageHandler()
    ///     {
    ///         // Use cached responses for deterministic tests
    ///         return new TestCacheReadDelegatingHandler("ResponseFiles");
    ///     }
    ///
    ///     partial void OnLoginSetup()
    ///     {
    ///         SetVariable("baseUrl", "https://api.example.com");
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// The class derives from <see cref="BreakdanceTestBase"/> for integration with the Breakdance testing framework.
    /// Generated test classes are partial, so a test project can customize setup and assertions in its own half of the class.
    /// </remarks>
    public abstract class DotHttpTestBase : BreakdanceTestBase
    {

        #region Fields

        private string _currentEnvironmentName = "dev";
        private DotHttpEnvironment _environment;
        private readonly EnvironmentLoader _environmentLoader = new EnvironmentLoader();
        private HttpClient _httpClient;
        private HttpMessageHandler _httpMessageHandler;
        private readonly ResponseCapture _responseCapture = new ResponseCapture();
        private readonly VariableResolver _variableResolver = new VariableResolver();

        #endregion

        #region Properties

        /// <summary>
        /// Gets the name of the environment whose variables are applied.
        /// </summary>
        /// <value>
        /// The environment name. The default is <c>dev</c>.
        /// </value>
        protected string CurrentEnvironmentName => _currentEnvironmentName;

        /// <summary>
        /// Gets the HTTP client that sends requests.
        /// </summary>
        /// <value>
        /// The client from <see cref="CreateHttpClient"/>, created on first use.
        /// </value>
        protected HttpClient HttpClient => _httpClient ??= CreateHttpClient();

        /// <summary>
        /// Gets the store of captured responses that chained requests reference.
        /// </summary>
        /// <value>
        /// The response capture, which is cleared before and after each test.
        /// </value>
        protected ResponseCapture ResponseCapture => _responseCapture;

        /// <summary>
        /// Gets the resolver that substitutes <c>{{variable}}</c> references.
        /// </summary>
        /// <value>
        /// The variable resolver for this test instance.
        /// </value>
        protected VariableResolver VariableResolver => _variableResolver;

        #endregion

        #region Public Methods

        /// <summary>
        /// Loads an <c>http-client.env.json</c> file and applies the variables of the specified environment.
        /// </summary>
        /// <param name="filePath">The path of the environment file. A missing file loads no variables.</param>
        /// <param name="environmentName">The environment to apply, such as <c>dev</c> or <c>staging</c>; or <see langword="null"/> to keep <see cref="CurrentEnvironmentName"/>.</param>
        /// <example>
        /// <code>
        /// LoadEnvironment("http-client.env.json", "dev");
        /// // Now variables from the dev environment are available
        /// </code>
        /// </example>
        public void LoadEnvironment(string filePath, string environmentName = null)
        {
            _environment = _environmentLoader.LoadFromFile(filePath);
            _currentEnvironmentName = environmentName ?? _currentEnvironmentName;

            ApplyEnvironmentVariables();
        }

        /// <summary>
        /// Loads an <c>http-client.env.json</c> file, merges its user override file, and applies the variables of the specified environment.
        /// </summary>
        /// <param name="baseFilePath">The path of the <c>http-client.env.json</c> file.</param>
        /// <param name="userFilePath">The path of the <c>http-client.env.json.user</c> file. A missing file adds no overrides.</param>
        /// <param name="environmentName">The environment to apply, or <see langword="null"/> to keep <see cref="CurrentEnvironmentName"/>.</param>
        /// <example>
        /// <code>
        /// LoadEnvironmentWithOverrides(
        ///     "http-client.env.json",
        ///     "http-client.env.json.user",
        ///     "dev");
        /// </code>
        /// </example>
        public void LoadEnvironmentWithOverrides(string baseFilePath, string userFilePath, string environmentName = null)
        {
            _environment = _environmentLoader.LoadFromFile(baseFilePath);
            _environment = _environmentLoader.MergeWithUserOverrides(_environment, userFilePath);
            _currentEnvironmentName = environmentName ?? _currentEnvironmentName;

            ApplyEnvironmentVariables();
        }

        /// <summary>
        /// Sets a variable that requests can reference.
        /// </summary>
        /// <param name="name">The variable name, without the <c>@</c> prefix or the <c>{{ }}</c> braces.</param>
        /// <param name="value">The value to substitute for the variable.</param>
        /// <example>
        /// <code>
        /// SetVariable("baseUrl", "https://api.example.com");
        /// SetVariable("apiKey", "my-secret-key");
        /// </code>
        /// </example>
        public void SetVariable(string name, string value)
        {
            _variableResolver.SetVariable(name, value);
        }

        /// <summary>
        /// Applies the variables of another environment from the loaded environment file.
        /// </summary>
        /// <param name="environmentName">The name of the environment to apply.</param>
        /// <example>
        /// <code>
        /// LoadEnvironment("http-client.env.json", "dev");
        /// // Run dev tests...
        /// SwitchEnvironment("staging");
        /// // Now running with staging variables
        /// </code>
        /// </example>
        public void SwitchEnvironment(string environmentName)
        {
            _currentEnvironmentName = environmentName;
            ApplyEnvironmentVariables();
        }

        #endregion

        #region Protected Methods

        /// <summary>
        /// Asynchronously captures a response so that later requests can reference it.
        /// </summary>
        /// <param name="name">The request name from its <c># @name</c> directive.</param>
        /// <param name="response">The HTTP response to capture.</param>
        /// <param name="requestBody">The body of the request that produced the response, or <see langword="null"/>.</param>
        /// <returns>
        /// A task that represents the asynchronous capture.
        /// </returns>
        /// <example>
        /// <code>
        /// var response = await HttpClient.SendAsync(request);
        /// await CaptureResponseAsync("login", response, requestBody);
        /// // Now {{login.response.body.$.token}} can be resolved
        /// </code>
        /// </example>
        protected async Task CaptureResponseAsync(string name, HttpResponseMessage response, string requestBody = null)
        {
            await _responseCapture.CaptureAsync(name, response, requestBody).ConfigureAwait(false);
        }

        /// <summary>
        /// Creates the HTTP client that sends requests.
        /// </summary>
        /// <returns>
        /// A client that uses the handler from <see cref="CreateHttpMessageHandler"/>, or the default handler when that returns <see langword="null"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// protected override HttpClient CreateHttpClient()
        /// {
        ///     var handler = CreateHttpMessageHandler();
        ///     var client = new HttpClient(handler);
        ///     client.Timeout = TimeSpan.FromSeconds(30);
        ///     return client;
        /// }
        /// </code>
        /// </example>
        /// <remarks>
        /// Override this method to configure the client, for example to set a timeout.
        /// </remarks>
        protected virtual HttpClient CreateHttpClient()
        {
            _httpMessageHandler = CreateHttpMessageHandler();

            if (_httpMessageHandler != null)
            {
                return new HttpClient(_httpMessageHandler);
            }

            return new HttpClient();
        }

        /// <summary>
        /// Creates the HTTP message handler that the client sends requests through.
        /// </summary>
        /// <returns>
        /// The handler, or <see langword="null"/> to use the default handler. The base implementation returns <see langword="null"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// protected override HttpMessageHandler CreateHttpMessageHandler()
        /// {
        ///     return new TestCacheReadDelegatingHandler("ResponseFiles");
        /// }
        /// </code>
        /// </example>
        /// <remarks>
        /// Override this method to provide a custom handler, such as <c>TestCacheReadDelegatingHandler</c> for cached responses.
        /// </remarks>
        protected virtual HttpMessageHandler CreateHttpMessageHandler()
        {
            return null;
        }

        /// <summary>
        /// Substitutes the variable and response references in a URL.
        /// </summary>
        /// <param name="url">The URL, which may contain <c>{{variable}}</c> references.</param>
        /// <returns>
        /// The URL with its references resolved.
        /// </returns>
        protected string ResolveUrl(string url)
        {
            return ResolveVariables(url);
        }

        /// <summary>
        /// Substitutes the response references, then the variable references, in a string.
        /// </summary>
        /// <param name="input">The text, which may contain <c>{{variable}}</c> references.</param>
        /// <returns>
        /// The text with its references resolved, or <paramref name="input"/> unchanged when it is <see langword="null"/> or empty.
        /// </returns>
        /// <example>
        /// <code>
        /// SetVariable("baseUrl", "https://api.example.com");
        /// var url = ResolveVariables("{{baseUrl}}/users");
        /// // url = "https://api.example.com/users"
        /// </code>
        /// </example>
        protected string ResolveVariables(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            // First resolve response references
            var result = _responseCapture.ResolveAllReferences(input);

            // Then resolve regular variables
            result = _variableResolver.Resolve(result);

            return result;
        }

        /// <summary>
        /// Asynchronously resolves the references in a parsed request and sends it.
        /// </summary>
        /// <param name="request">The parsed request to send.</param>
        /// <returns>
        /// A task object that, when awaited, produces the HTTP response.
        /// </returns>
        /// <example>
        /// <code>
        /// var request = new DotHttpRequest
        /// {
        ///     Method = "GET",
        ///     Url = "{{baseUrl}}/users",
        ///     Name = "getUsers"
        /// };
        /// var response = await SendRequestAsync(request);
        /// </code>
        /// </example>
        /// <remarks>
        /// A body is sent with the request's <c>Content-Type</c> header, or <c>application/json</c> when it has none.
        /// When the request has a <see cref="DotHttpRequest.Name"/>, its response is captured for later requests.
        /// </remarks>
        protected async Task<HttpResponseMessage> SendRequestAsync(DotHttpRequest request)
        {
            var httpRequest = new HttpRequestMessage(
                new HttpMethod(request.Method),
                ResolveUrl(request.Url));

            // Add headers
            foreach (var header in request.Headers)
            {
                var resolvedValue = ResolveVariables(header.Value);
                httpRequest.Headers.TryAddWithoutValidation(header.Key, resolvedValue);
            }

            // Add body if present
            if (!string.IsNullOrEmpty(request.Body))
            {
                var resolvedBody = ResolveVariables(request.Body);
                var contentType = request.Headers.ContainsKey("Content-Type")
                    ? request.Headers["Content-Type"]
                    : "application/json";
                httpRequest.Content = new StringContent(resolvedBody, Encoding.UTF8, contentType);
            }

            var response = await HttpClient.SendAsync(httpRequest).ConfigureAwait(false);

            // Capture response if request has a name
            if (!string.IsNullOrEmpty(request.Name))
            {
                await CaptureResponseAsync(request.Name, response, request.Body).ConfigureAwait(false);
            }

            return response;
        }

        #endregion

        #region Overrides

        /// <summary>
        /// Releases the HTTP client and message handler, then the resources the base class holds.
        /// </summary>
        /// <param name="disposing"><see langword="true"/> to release managed and unmanaged resources; <see langword="false"/> to release only unmanaged resources.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _httpClient?.Dispose();
                _httpMessageHandler?.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Asynchronously clears the captured responses, then runs the base setup.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous setup.
        /// </returns>
        public override Task TestSetupAsync()
        {
            _responseCapture.Clear();
            return base.TestSetupAsync();
        }

        /// <summary>
        /// Asynchronously clears the captured responses, then runs the base teardown.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous teardown.
        /// </returns>
        public override Task TestTearDownAsync()
        {
            _responseCapture.Clear();
            return base.TestTearDownAsync();
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Copies the variables of <see cref="CurrentEnvironmentName"/> into the variable resolver.
        /// </summary>
        /// <remarks>
        /// Does nothing until an environment file is loaded.
        /// </remarks>
        internal void ApplyEnvironmentVariables()
        {
            if (_environment == null)
            {
                return;
            }

            var resolved = _environmentLoader.GetResolvedVariables(_environment, _currentEnvironmentName);
            _variableResolver.SetVariables(resolved);
        }

        #endregion

    }

}

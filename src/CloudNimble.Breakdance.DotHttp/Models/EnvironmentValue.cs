namespace CloudNimble.Breakdance.DotHttp.Models
{

    /// <summary>
    /// Represents one variable value in an <c>http-client.env.json</c> file.
    /// </summary>
    /// <example>
    /// <code>
    /// // Simple string value
    /// { "ApiKey": "dev-key-123" }
    ///
    /// // Provider-based secret
    /// {
    ///   "ApiKey": {
    ///     "provider": "AzureKeyVault",
    ///     "secretName": "ProdApiKey",
    ///     "resourceId": "/subscriptions/.../vaults/my-vault"
    ///   }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// A value is either a plain string or a reference to a secret held by a provider such as
    /// <c>AspnetUserSecrets</c> or <c>AzureKeyVault</c>.
    /// </remarks>
    public class EnvironmentValue
    {

        #region Properties

        /// <summary>
        /// Gets a value that indicates whether the value is a provider-based secret.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if <see cref="Provider"/> is set to a non-whitespace string; otherwise, <see langword="false"/>.
        /// </value>
        public bool IsSecret => !string.IsNullOrWhiteSpace(Provider);

        /// <summary>
        /// Gets or sets the provider that resolves the secret.
        /// </summary>
        /// <value>
        /// The provider name, or <see langword="null"/> for a plain string value.
        /// </value>
        /// <remarks>
        /// Supported providers include <c>AspnetUserSecrets</c>, <c>AzureKeyVault</c>, and <c>Encrypted</c>.
        /// </remarks>
        public string Provider { get; set; }

        /// <summary>
        /// Gets or sets the Azure resource ID of the key vault that holds the secret.
        /// </summary>
        /// <value>
        /// The resource ID, used only by the <c>AzureKeyVault</c> provider.
        /// </value>
        public string ResourceId { get; set; }

        /// <summary>
        /// Gets or sets the name of the secret to look up.
        /// </summary>
        /// <value>
        /// The secret name, used only when <see cref="Provider"/> is set.
        /// </value>
        public string SecretName { get; set; }

        /// <summary>
        /// Gets or sets the plain string value.
        /// </summary>
        /// <value>
        /// The value, used only when <see cref="Provider"/> is not set.
        /// </value>
        public string Value { get; set; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Creates an <see cref="EnvironmentValue"/> that holds a plain string.
        /// </summary>
        /// <param name="value">The string value of the variable.</param>
        /// <returns>
        /// A new instance whose <see cref="Value"/> is <paramref name="value"/>.
        /// </returns>
        public static EnvironmentValue FromString(string value)
        {
            return new EnvironmentValue { Value = value };
        }

        #endregion

    }

}

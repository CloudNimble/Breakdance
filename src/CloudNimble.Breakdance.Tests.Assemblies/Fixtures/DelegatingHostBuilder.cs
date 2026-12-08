using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;

namespace CloudNimble.Breakdance.Tests.Assemblies.Fixtures
{

    /// <summary>
    /// Represents an <see cref="IHostBuilder"/> that is not a <see cref="HostBuilder"/> and passes every call to one.
    /// </summary>
    public class DelegatingHostBuilder : IHostBuilder
    {

        #region Fields

        /// <summary>
        /// Represents the builder that does the work.
        /// </summary>
        private readonly HostBuilder _inner = new();

        #endregion

        #region Properties

        /// <inheritdoc />
        public IDictionary<object, object> Properties => _inner.Properties;

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public IHost Build()
        {
            return _inner.Build();
        }

        /// <inheritdoc />
        public IHostBuilder ConfigureAppConfiguration(Action<HostBuilderContext, IConfigurationBuilder> configureDelegate)
        {
            _inner.ConfigureAppConfiguration(configureDelegate);
            return this;
        }

        /// <inheritdoc />
        public IHostBuilder ConfigureContainer<TContainerBuilder>(Action<HostBuilderContext, TContainerBuilder> configureDelegate)
        {
            _inner.ConfigureContainer(configureDelegate);
            return this;
        }

        /// <inheritdoc />
        public IHostBuilder ConfigureHostConfiguration(Action<IConfigurationBuilder> configureDelegate)
        {
            _inner.ConfigureHostConfiguration(configureDelegate);
            return this;
        }

        /// <inheritdoc />
        public IHostBuilder ConfigureServices(Action<HostBuilderContext, IServiceCollection> configureDelegate)
        {
            _inner.ConfigureServices(configureDelegate);
            return this;
        }

        /// <inheritdoc />
        public IHostBuilder UseServiceProviderFactory<TContainerBuilder>(IServiceProviderFactory<TContainerBuilder> factory)
        {
            _inner.UseServiceProviderFactory(factory);
            return this;
        }

        /// <inheritdoc />
        public IHostBuilder UseServiceProviderFactory<TContainerBuilder>(Func<HostBuilderContext, IServiceProviderFactory<TContainerBuilder>> factory)
        {
            _inner.UseServiceProviderFactory(factory);
            return this;
        }

        #endregion

    }

}

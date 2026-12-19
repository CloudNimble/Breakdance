using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.AspNetCore
{

    /// <summary>
    /// Provides methods that create in-memory ASP.NET Core servers for tests. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// using var server = await AspNetCoreTestHelpers.GetTestableHttpServerAsync(
    ///     services =&gt; services.AddControllers(),
    ///     app =&gt;
    ///     {
    ///         app.UseRouting();
    ///         app.UseEndpoints(endpoints =&gt; endpoints.MapControllers());
    ///     });
    /// var client = server.CreateClient();
    /// </code>
    /// </example>
    public static class AspNetCoreTestHelpers
    {
        /// <summary>
        /// Creates and starts a <see cref="TestServer"/> with default services.
        /// </summary>
        /// <returns>
        /// The started server.
        /// </returns>
        /// <remarks>
        /// This API is obsolete. Use <see cref="GetTestableHttpServerAsync()"/> instead.
        /// </remarks>
        [Obsolete("Please use GetTestableHttpServerAsync instead.", false, DiagnosticId = "BREAK7004")]
        public static TestServer GetTestableHttpServer()
            => GetTestableHttpServer(null, null, null);

        /// <summary>
        /// Creates and starts a <see cref="TestServer"/> with the specified service registrations.
        /// </summary>
        /// <param name="registration">A delegate that registers services in the <see cref="IServiceCollection"/>, or <see langword="null"/> to register none.</param>
        /// <returns>
        /// The started server.
        /// </returns>
        /// <remarks>
        /// This API is obsolete. Use <see cref="GetTestableHttpServerAsync(Action{IServiceCollection})"/> instead.
        /// </remarks>
        [Obsolete("Please use GetTestableHttpServerAsync instead.", false, DiagnosticId = "BREAK7004")]
        public static TestServer GetTestableHttpServer(Action<IServiceCollection> registration)
            => GetTestableHttpServer(registration, null, null);

        /// <summary>
        /// Creates and starts a <see cref="TestServer"/> with the specified service registrations and request pipeline.
        /// </summary>
        /// <param name="registration">A delegate that registers services in the <see cref="IServiceCollection"/>, or <see langword="null"/> to register none.</param>
        /// <param name="builder">A delegate that configures the request pipeline on the <see cref="IApplicationBuilder"/>, or <see langword="null"/> to leave it unconfigured.</param>
        /// <returns>
        /// The started server.
        /// </returns>
        /// <remarks>
        /// This API is obsolete. Use <see cref="GetTestableHttpServerAsync(Action{IServiceCollection}, Action{IApplicationBuilder})"/> instead.
        /// </remarks>
        [Obsolete("Please use GetTestableHttpServerAsync instead.", false, DiagnosticId = "BREAK7004")]
        public static TestServer GetTestableHttpServer(Action<IServiceCollection> registration, Action<IApplicationBuilder> builder)
            => GetTestableHttpServer(registration, builder, null);

        /// <summary>
        /// Creates and starts a <see cref="TestServer"/> with the specified service registrations, request pipeline, and configuration.
        /// </summary>
        /// <param name="registration">A delegate that registers services in the <see cref="IServiceCollection"/>, or <see langword="null"/> to register none.</param>
        /// <param name="builder">A delegate that configures the request pipeline on the <see cref="IApplicationBuilder"/>, or <see langword="null"/> to leave it unconfigured.</param>
        /// <param name="configuration">A delegate that adds sources to the <see cref="IConfigurationBuilder"/> that produces the server's <see cref="IConfiguration"/>, or <see langword="null"/> to add none.</param>
        /// <returns>
        /// The started server.
        /// </returns>
        /// <remarks>
        /// This API is obsolete. Use <see cref="GetTestableHttpServerAsync(Action{IServiceCollection}, Action{IApplicationBuilder}, Action{IConfigurationBuilder})"/> instead.
        /// </remarks>
        [Obsolete("Please use GetTestableHttpServerAsync instead.", false, DiagnosticId = "BREAK7004")]
        public static TestServer GetTestableHttpServer(Action<IServiceCollection> registration, Action<IApplicationBuilder> builder, Action<IConfigurationBuilder> configuration)
        {
            var testBase = new AspNetCoreBreakdanceTestBase();
            if (registration is not null)
            {
                testBase.TestHostBuilder.ConfigureServices(services => registration.Invoke(services));
            }

            if (builder is not null)
            {
                testBase.TestHostBuilder.Configure(appBuilder => builder.Invoke(appBuilder));
            }

            if (configuration is not null)
            {
                testBase.TestHostBuilder.ConfigureAppConfiguration(appConfig => configuration.Invoke(appConfig));
            }

            testBase.EnsureTestServerAsync().GetAwaiter().GetResult();
            return testBase.TestServer;
        }

        /// <summary>
        /// Asynchronously creates and starts a <see cref="TestServer"/> with default services.
        /// </summary>
        /// <returns>
        /// A task object that, when awaited, produces the started server.
        /// </returns>
        public static Task<TestServer> GetTestableHttpServerAsync()
            => GetTestableHttpServerAsync(null, null, null);

        /// <summary>
        /// Asynchronously creates and starts a <see cref="TestServer"/> with the specified service registrations.
        /// </summary>
        /// <param name="registration">A delegate that registers services in the <see cref="IServiceCollection"/>, or <see langword="null"/> to register none.</param>
        /// <returns>
        /// A task object that, when awaited, produces the started server.
        /// </returns>
        public static Task<TestServer> GetTestableHttpServerAsync(Action<IServiceCollection> registration)
            => GetTestableHttpServerAsync(registration, null, null);

        /// <summary>
        /// Asynchronously creates and starts a <see cref="TestServer"/> with the specified service registrations and request pipeline.
        /// </summary>
        /// <param name="registration">A delegate that registers services in the <see cref="IServiceCollection"/>, or <see langword="null"/> to register none.</param>
        /// <param name="builder">A delegate that configures the request pipeline on the <see cref="IApplicationBuilder"/>, or <see langword="null"/> to leave it unconfigured.</param>
        /// <returns>
        /// A task object that, when awaited, produces the started server.
        /// </returns>
        public static Task<TestServer> GetTestableHttpServerAsync(Action<IServiceCollection> registration, Action<IApplicationBuilder> builder)
            => GetTestableHttpServerAsync(registration, builder, null);

        /// <summary>
        /// Asynchronously creates and starts a <see cref="TestServer"/> with the specified service registrations, request pipeline, and configuration.
        /// </summary>
        /// <param name="registration">A delegate that registers services in the <see cref="IServiceCollection"/>, or <see langword="null"/> to register none.</param>
        /// <param name="builder">A delegate that configures the request pipeline on the <see cref="IApplicationBuilder"/>, or <see langword="null"/> to leave it unconfigured.</param>
        /// <param name="configuration">A delegate that adds sources to the <see cref="IConfigurationBuilder"/> that produces the server's <see cref="IConfiguration"/>, or <see langword="null"/> to add none.</param>
        /// <returns>
        /// A task object that, when awaited, produces the started server.
        /// </returns>
        public static async Task<TestServer> GetTestableHttpServerAsync(Action<IServiceCollection> registration, Action<IApplicationBuilder> builder, Action<IConfigurationBuilder> configuration)
        {
            var testBase = new AspNetCoreBreakdanceTestBase();
            if (registration is not null)
            {
                testBase.TestHostBuilder.ConfigureServices(services => registration.Invoke(services));
            }

            if (builder is not null)
            {
                testBase.TestHostBuilder.Configure(appBuilder => builder.Invoke(appBuilder));
            }

            if (configuration is not null)
            {
                testBase.TestHostBuilder.ConfigureAppConfiguration(appConfig => configuration.Invoke(appConfig));
            }

            await testBase.EnsureTestServerAsync();
            return testBase.TestServer;
        }

    }
}

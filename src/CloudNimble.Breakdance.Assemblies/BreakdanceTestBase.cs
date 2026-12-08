using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Defines the core behavior of a test class that maintains an <see cref="IHost"/> with configuration and a dependency
    /// injection container, and provides a base for test classes in any test framework.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class WidgetTests : BreakdanceTestBase
    /// {
    ///
    ///     public WidgetTests()
    ///     {
    ///         TestHostBuilder.ConfigureServices(services =&gt; services.AddSingleton&lt;WidgetService&gt;());
    ///     }
    ///
    ///     [TestInitialize]
    ///     public void Setup() =&gt; TestSetup();
    ///
    ///     [TestMethod]
    ///     public void WidgetService_Resolves() =&gt; GetService&lt;WidgetService&gt;().Should().NotBeNull();
    ///
    /// }
    /// </code>
    /// </example>
    public abstract class BreakdanceTestBase : IDisposable, IAsyncDisposable
    {
        private bool disposedValue;

        #region Properties

        /// <summary>
        /// Gets or sets the scope that holds scoped services resolved without an explicit scope.
        /// </summary>
        /// <value>
        /// The default scope, or <see langword="null"/> until <see cref="GetScopedService{T}()"/> or
        /// <see cref="GetScopedServices{T}()"/> creates it.
        /// </value>
        public IServiceScope DefaultScope { get; set; }

        /// <summary>
        /// Gets the host that the tests run against.
        /// </summary>
        /// <value>
        /// The host built from <see cref="TestHostBuilder"/>, or <see langword="null"/> until a setup method builds it.
        /// </value>
        public IHost TestHost { get; internal set; }

        /// <summary>
        /// Gets the builder that configures the test host.
        /// </summary>
        /// <value>
        /// The builder created by <c>Host.CreateDefaultBuilder()</c>. Configure it before a setup method builds
        /// <see cref="TestHost"/>.
        /// </value>
        public IHostBuilder TestHostBuilder { get; internal set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Called from constructors in derived classes to initialize the <see cref="BreakdanceTestBase"/> class with a default
        /// <see cref="TestHostBuilder"/>.
        /// </summary>
        public BreakdanceTestBase()
        {
            TestHostBuilder = Host.CreateDefaultBuilder();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Asynchronously sets up the environment once for the test assembly, building <see cref="TestHost"/> if it has not been
        /// built.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous operation.
        /// </returns>
        /// <remarks>
        /// Call it from an MSTest <c>[AssemblyInitialize]</c> or NUnit <c>[OneTimeSetUp]</c> method that returns <c>Task</c>. For
        /// xUnit, see <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual Task AssemblySetupAsync()
        {
            EnsureTestHost();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Sets up the environment once for the test assembly by calling <see cref="AssemblySetupAsync"/> synchronously.
        /// </summary>
        /// <remarks>
        /// Call it from an MSTest <c>[AssemblyInitialize]</c> or NUnit <c>[OneTimeSetUp]</c> method. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual void AssemblySetup()
        {
            AssemblySetupAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Asynchronously cleans up the environment once for the test assembly, stopping and disposing <see cref="TestHost"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous operation.
        /// </returns>
        /// <remarks>
        /// Call it from an MSTest <c>[AssemblyCleanup]</c> or NUnit <c>[OneTimeTearDown]</c> method that returns <c>Task</c>. For
        /// xUnit, see <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual async Task AssemblyTearDownAsync()
        {
            await DisposeAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Cleans up the environment once for the test assembly by calling <see cref="AssemblyTearDownAsync"/> synchronously.
        /// </summary>
        /// <remarks>
        /// Call it from an MSTest <c>[AssemblyCleanup]</c> or NUnit <c>[OneTimeTearDown]</c> method. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual void AssemblyTearDown()
        {
            AssemblyTearDownAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Asynchronously sets up the environment once for the test class, building <see cref="TestHost"/> if it has not been
        /// built.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous operation.
        /// </returns>
        /// <remarks>
        /// Call it from an MSTest <c>[ClassInitialize]</c> or NUnit <c>[OneTimeSetUp]</c> method that returns <c>Task</c>. For
        /// xUnit, see <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual Task ClassSetupAsync()
        {
            EnsureTestHost();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Sets up the environment once for the test class by calling <see cref="ClassSetupAsync"/> synchronously.
        /// </summary>
        /// <remarks>
        /// Call it from an MSTest <c>[ClassInitialize]</c> or NUnit <c>[OneTimeSetUp]</c> method. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual void ClassSetup()
        {
            ClassSetupAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Asynchronously cleans up the environment once for the test class, stopping and disposing <see cref="TestHost"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous operation.
        /// </returns>
        /// <remarks>
        /// Call it from an MSTest <c>[ClassCleanup]</c> or NUnit <c>[OneTimeTearDown]</c> method that returns <c>Task</c>. For
        /// xUnit, see <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual async Task ClassTearDownAsync()
        {
            await DisposeAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Cleans up the environment once for the test class by calling <see cref="ClassTearDownAsync"/> synchronously.
        /// </summary>
        /// <remarks>
        /// Call it from an MSTest <c>[ClassCleanup]</c> or NUnit <c>[OneTimeTearDown]</c> method. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual void ClassTearDown()
        {
            ClassTearDownAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Releases the resources used by the current instance of the <see cref="BreakdanceTestBase"/> class.
        /// </summary>
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Asynchronously releases the resources used by the current instance of the <see cref="BreakdanceTestBase"/> class.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous dispose operation.
        /// </returns>
        public async ValueTask DisposeAsync()
        {
            // Perform async cleanup.
            await DisposeAsyncCore().ConfigureAwait(false);

            // Dispose of unmanaged resources.
            Dispose(disposing: false);

            // Suppress finalization.
            GC.SuppressFinalize(this);
        }

#if NET10_0_OR_GREATER

        /// <summary>
        /// Gets the service registered with the specified key from the services of <see cref="TestHost"/>.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <param name="key">The key the service is registered with.</param>
        /// <returns>
        /// The service, or <see langword="null"/> when no service is registered with <paramref name="key"/> or
        /// <see cref="TestHost"/> has not been built.
        /// </returns>
        public virtual T GetKeyedService<T>(string key) where T : class => TestHost?.Services.GetKeyedService<T>(key);

        /// <summary>
        /// Gets every service registered with the specified key from the services of <see cref="TestHost"/>.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <param name="key">The key the services are registered with.</param>
        /// <returns>
        /// The services registered with <paramref name="key"/>, or <see langword="null"/> when <see cref="TestHost"/> has not
        /// been built.
        /// </returns>
        public virtual IEnumerable<T> GetKeyedServices<T>(string key) where T : class => TestHost?.Services.GetKeyedServices<T>(key);

#endif

        /// <summary>
        /// Gets a service from the specified scope.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <param name="scope">The scope to resolve the service from.</param>
        /// <returns>
        /// The service, or <see langword="null"/> when none is registered.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="scope"/> is <see langword="null"/>.</exception>
        public T GetScopedService<T>(IServiceScope scope) where T : class
        {
            Ensure.ArgumentNotNull(scope, nameof(scope));
            return scope.ServiceProvider.GetService<T>();
        }

        /// <summary>
        /// Gets a service from <see cref="DefaultScope"/>, creating the scope if it does not exist.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <returns>
        /// The service, or <see langword="null"/> when none is registered.
        /// </returns>
        public T GetScopedService<T>() where T : class
        {
            DefaultScope ??= TestHost.Services.CreateScope();
            return GetScopedService<T>(DefaultScope);
        }

        /// <summary>
        /// Gets every service of the specified type from the specified scope.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <param name="scope">The scope to resolve the services from.</param>
        /// <returns>
        /// The registered services, which is empty when none is registered.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="scope"/> is <see langword="null"/>.</exception>
        public IEnumerable<T> GetScopedServices<T>(IServiceScope scope) where T : class
        {
            Ensure.ArgumentNotNull(scope, nameof(scope));
            return scope.ServiceProvider.GetServices<T>();
        }

        /// <summary>
        /// Gets every service of the specified type from <see cref="DefaultScope"/>, creating the scope if it does not exist.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <returns>
        /// The registered services, which is empty when none is registered.
        /// </returns>
        public IEnumerable<T> GetScopedServices<T>() where T : class
        {
            DefaultScope ??= TestHost.Services.CreateScope();
            return GetScopedServices<T>(DefaultScope);
        }

        /// <summary>
        /// Gets a service from the services of <see cref="TestHost"/>.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <returns>
        /// The service, or <see langword="null"/> when none is registered or <see cref="TestHost"/> has not been built.
        /// </returns>
        public virtual T GetService<T>() where T : class => TestHost?.Services.GetService<T>();

        /// <summary>
        /// Gets every service of the specified type from the services of <see cref="TestHost"/>.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <returns>
        /// The registered services, or <see langword="null"/> when <see cref="TestHost"/> has not been built.
        /// </returns>
        public virtual IEnumerable<T> GetServices<T>() where T : class => TestHost?.Services.GetServices<T>();

        /// <summary>
        /// Disposes <see cref="TestHost"/> and replaces <see cref="TestHostBuilder"/> with a new default builder, so the next
        /// setup method builds a fresh host.
        /// </summary>
        public void ResetTestHostBuilder()
        {
            TestHost?.Dispose();
            TestHost = null;
            TestHostBuilder = Host.CreateDefaultBuilder();
        }

        /// <summary>
        /// Sets <see cref="ClaimsPrincipal.ClaimsPrincipalSelector"/> to return <see cref="Thread.CurrentPrincipal"/>.
        /// </summary>
        /// <remarks>
        /// Use it in tests outside ASP.NET Core, where the identity does not come from a request's dependency injection container.
        /// </remarks>
        public static void SetClaimsPrincipalSelectorToThreadPrincipal()
        {
            ClaimsPrincipal.ClaimsPrincipalSelector = () => (ClaimsPrincipal)Thread.CurrentPrincipal;
        }

        /// <summary>
        /// Sets <see cref="ClaimsPrincipal.ClaimsPrincipalSelector"/> to return <see cref="Thread.CurrentPrincipal"/>, and sets
        /// <see cref="Thread.CurrentPrincipal"/> to a new principal with the specified claims.
        /// </summary>
        /// <param name="claims">The claims of the principal's identity.</param>
        /// <param name="authenticationType">The authentication type of the identity. The default is <c>BreakdanceTests</c>.</param>
        /// <param name="nameType">The claim type that holds the identity's name. The default is <see cref="ClaimTypes.NameIdentifier"/>.</param>
        /// <param name="roleType">The claim type that holds the identity's roles. The default is <see cref="ClaimTypes.Role"/>.</param>
        /// <example>
        /// <code>
        /// BreakdanceTestBase.SetClaimsPrincipalSelectorToThreadPrincipal(new List&lt;Claim&gt;
        /// {
        ///     new(ClaimTypes.NameIdentifier, "user@example.com"),
        ///     new(ClaimTypes.Role, "Administrator"),
        /// });
        /// </code>
        /// </example>
        /// <remarks>
        /// Use it in tests outside ASP.NET Core, where the identity does not come from a request's dependency injection container.
        /// </remarks>
        public static void SetClaimsPrincipalSelectorToThreadPrincipal(List<Claim> claims, string authenticationType = "BreakdanceTests", string nameType = ClaimTypes.NameIdentifier, string roleType = ClaimTypes.Role)
        {
            SetClaimsPrincipalSelectorToThreadPrincipal();
            SetThreadPrincipal(claims, authenticationType, nameType, roleType);
        }

        /// <summary>
        /// Sets <see cref="ClaimsPrincipal.ClaimsPrincipalSelector"/> to return <see cref="Thread.CurrentPrincipal"/>, and sets
        /// <see cref="Thread.CurrentPrincipal"/> to a new principal with the specified claim.
        /// </summary>
        /// <param name="claim">The only claim of the principal's identity.</param>
        /// <param name="authenticationType">The authentication type of the identity. The default is <c>BreakdanceTests</c>.</param>
        /// <param name="nameType">The claim type that holds the identity's name. The default is <see cref="ClaimTypes.NameIdentifier"/>.</param>
        /// <param name="roleType">The claim type that holds the identity's roles. The default is <see cref="ClaimTypes.Role"/>.</param>
        /// <remarks>
        /// Use it in tests outside ASP.NET Core, where the identity does not come from a request's dependency injection container.
        /// </remarks>
        public static void SetClaimsPrincipalSelectorToThreadPrincipal(Claim claim, string authenticationType = "BreakdanceTests", string nameType = ClaimTypes.NameIdentifier, string roleType = ClaimTypes.Role)
        {
            SetClaimsPrincipalSelectorToThreadPrincipal();
            SetThreadPrincipal(claim, authenticationType, nameType, roleType);
        }

        /// <summary>
        /// Sets <see cref="Thread.CurrentPrincipal"/> to a new principal with the specified claims.
        /// </summary>
        /// <param name="claims">The claims of the principal's identity.</param>
        /// <param name="authenticationType">The authentication type of the identity. The default is <c>BreakdanceTests</c>.</param>
        /// <param name="nameType">The claim type that holds the identity's name. The default is <see cref="ClaimTypes.NameIdentifier"/>.</param>
        /// <param name="roleType">The claim type that holds the identity's roles. The default is <see cref="ClaimTypes.Role"/>.</param>
        /// <remarks>
        /// Use it in tests outside ASP.NET Core, where the identity does not come from a request's dependency injection container.
        /// </remarks>
        public static void SetThreadPrincipal(List<Claim> claims, string authenticationType = "BreakdanceTests", string nameType = ClaimTypes.NameIdentifier, string roleType = ClaimTypes.Role)
        {
            Thread.CurrentPrincipal = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType, nameType, roleType));
        }

        /// <summary>
        /// Sets <see cref="Thread.CurrentPrincipal"/> to a new principal with the specified claim.
        /// </summary>
        /// <param name="claim">The only claim of the principal's identity.</param>
        /// <param name="authenticationType">The authentication type of the identity. The default is <c>BreakdanceTests</c>.</param>
        /// <param name="nameType">The claim type that holds the identity's name. The default is <see cref="ClaimTypes.NameIdentifier"/>.</param>
        /// <param name="roleType">The claim type that holds the identity's roles. The default is <see cref="ClaimTypes.Role"/>.</param>
        /// <remarks>
        /// Use it in tests outside ASP.NET Core, where the identity does not come from a request's dependency injection container.
        /// </remarks>
        public static void SetThreadPrincipal(Claim claim, string authenticationType = "BreakdanceTests", string nameType = ClaimTypes.NameIdentifier, string roleType = ClaimTypes.Role)
        {
            Thread.CurrentPrincipal = new ClaimsPrincipal(new ClaimsIdentity(new List<Claim> { claim }, authenticationType, nameType, roleType));
        }

        /// <summary>
        /// Asynchronously sets up the environment before each test, building <see cref="TestHost"/> if it has not been built.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous operation.
        /// </returns>
        /// <remarks>
        /// Call it from an MSTest <c>[TestInitialize]</c> or NUnit <c>[SetUp]</c> method that returns <c>Task</c>. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual Task TestSetupAsync()
        {
            EnsureTestHost();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Sets up the environment before each test by calling <see cref="TestSetupAsync"/> synchronously.
        /// </summary>
        /// <remarks>
        /// Call it from an MSTest <c>[TestInitialize]</c> or NUnit <c>[SetUp]</c> method. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual void TestSetup()
        {
            TestSetupAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Asynchronously cleans up the environment after each test. The base implementation does nothing.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous operation.
        /// </returns>
        /// <remarks>
        /// Call it from an MSTest <c>[TestCleanup]</c> or NUnit <c>[TearDown]</c> method that returns <c>Task</c>. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual Task TestTearDownAsync()
        {
            return Task.CompletedTask;
        }

        /// <summary>
        /// Cleans up the environment after each test by calling <see cref="TestTearDownAsync"/> synchronously.
        /// </summary>
        /// <remarks>
        /// Call it from an MSTest <c>[TestCleanup]</c> or NUnit <c>[TearDown]</c> method. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">Shared Context between Tests</see>.
        /// </remarks>
        public virtual void TestTearDown()
        {
            TestTearDownAsync().GetAwaiter().GetResult();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Builds <see cref="TestHost"/> from <see cref="TestHostBuilder"/> if it has not been built.
        /// </summary>
        internal void EnsureTestHost()
        {
            TestHost ??= TestHostBuilder.Build();
        }

        /// <summary>
        /// Disposes <see cref="DefaultScope"/> and <see cref="TestHost"/>, and releases the references the instance holds.
        /// </summary>
        /// <param name="disposing"><see langword="true"/> to release both managed and unmanaged resources; <see langword="false"/> to release only unmanaged resources.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    DefaultScope?.Dispose();
                    TestHost?.Dispose();
                }

                TestHostBuilder = null;
                TestHost = null;
                DefaultScope = null;
                disposedValue = true;
            }
        }

        /// <summary>
        /// Asynchronously stops and disposes <see cref="TestHost"/>, disposes <see cref="DefaultScope"/>, and releases the
        /// references the instance holds.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous dispose operation.
        /// </returns>
        protected virtual async ValueTask DisposeAsyncCore()
        {
            if (!disposedValue)
            {
                if (TestHost != null)
                {
                    await TestHost.StopAsync().ConfigureAwait(false);
                    TestHost.Dispose();
                }

                DefaultScope?.Dispose();

                TestHostBuilder = null;
                TestHost = null;
                DefaultScope = null;
                disposedValue = true;
            }
        }

        #endregion

    }

}

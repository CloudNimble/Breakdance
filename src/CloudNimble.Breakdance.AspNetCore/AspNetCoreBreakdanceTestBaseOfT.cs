using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;

namespace CloudNimble.Breakdance.AspNetCore
{

    /// <summary>
    /// Provides a base for ASP.NET Core API tests that maintains an in-memory <see cref="TestServer"/> configured by an application startup class.
    /// </summary>
    /// <typeparam name="TStartup">The startup class whose <c>ConfigureServices</c> and <c>Configure</c> methods configure the <see cref="TestServer"/>.</typeparam>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class OrdersApiTests : AspNetCoreBreakdanceTestBase&lt;Startup&gt;
    /// {
    ///     [TestInitialize]
    ///     public void Setup() =&gt; TestSetup();
    /// }
    /// </code>
    /// </example>
    public class AspNetCoreBreakdanceTestBase<TStartup> : AspNetCoreBreakdanceTestBase where TStartup : class
    {

        /// <summary>
        /// Initializes a new instance of the <see cref="AspNetCoreBreakdanceTestBase{TStartup}"/> class and registers <typeparamref name="TStartup"/> on the host builder.
        /// </summary>
        /// <remarks>
        /// Registering the startup class gives the host a configured <see cref="IWebHost"/>, so no separate <c>Configure()</c> call is needed.
        /// </remarks>
        public AspNetCoreBreakdanceTestBase() : base()
        {
            TestHostBuilder.UseStartup<TStartup>();
        }

    }

}

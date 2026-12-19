using CloudNimble.Breakdance.Assemblies.Http;
using CloudNimble.Breakdance.Tests.Assemblies.Fixtures;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies.Http
{

    /// <summary>
    /// Tests the obsolete <c>TestCacheWriteDelegatingHandler</c>, which keeps working as a
    /// <see cref="ResponseSnapshotCaptureHandler"/> until it is removed.
    /// </summary>
    [TestClass]
    public class TestCacheWriteDelegatingHandlerTests
    {

        #region Fields

        /// <summary>
        /// The temporary response folder of the current test.
        /// </summary>
        private string _tempPath;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the test context for the current test.
        /// </summary>
        public TestContext TestContext { get; set; }

        #endregion

        #region Test Lifecycle

        /// <summary>
        /// Creates an empty temporary response folder for the current test.
        /// </summary>
        [TestInitialize]
        public void TestInitialize()
        {
            _tempPath = Path.Combine(Path.GetTempPath(), $"breakdance-testcache-write-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempPath);
        }

        /// <summary>
        /// Deletes the temporary response folder of the current test.
        /// </summary>
        [TestCleanup]
        public void TestCleanup()
        {
            if (Directory.Exists(_tempPath))
            {
                Directory.Delete(_tempPath, recursive: true);
            }
        }

        #endregion

        #region Tests

        [TestMethod]
        public void TestCacheWriteDelegatingHandler_Constructor_SetsResponseSnapshotsPath()
        {
#pragma warning disable BREAK7003 // Type or member is obsolete
            using var handler = new TestCacheWriteDelegatingHandler(_tempPath);
#pragma warning restore BREAK7003 // Type or member is obsolete

            handler.ResponseSnapshotsPath.Should().Be(_tempPath);
            handler.Should().BeAssignableTo<ResponseSnapshotCaptureHandler>();
        }

        [TestMethod]
        public async Task TestCacheWriteDelegatingHandler_SendAsync_WritesResponseFile()
        {
#pragma warning disable BREAK7003 // Type or member is obsolete
            using var handler = new TestCacheWriteDelegatingHandler(_tempPath)
#pragma warning restore BREAK7003 // Type or member is obsolete
            {
                InnerHandler = new FixedResponseHandler("{ \"value\": 4 }")
            };
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/People");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await handler.SendAsyncInternal(request);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var responseFile = Path.Combine(_tempPath, "services.odata.org", "People", "root.json");
            (await File.ReadAllTextAsync(responseFile, TestContext.CancellationToken)).Should().Be("{ \"value\": 4 }");
        }

        #endregion

    }

}

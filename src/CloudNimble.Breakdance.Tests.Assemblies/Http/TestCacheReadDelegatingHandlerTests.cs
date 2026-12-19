using CloudNimble.Breakdance.Assemblies.Http;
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
    /// Tests the obsolete <c>TestCacheReadDelegatingHandler</c>, which keeps working as a
    /// <see cref="ResponseSnapshotReplayHandler"/> until it is removed.
    /// </summary>
    [TestClass]
    public class TestCacheReadDelegatingHandlerTests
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
            _tempPath = Path.Combine(Path.GetTempPath(), $"breakdance-testcache-read-{Guid.NewGuid():N}");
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
        public void TestCacheReadDelegatingHandler_Constructor_SetsResponseSnapshotsPath()
        {
#pragma warning disable BREAK7003 // Type or member is obsolete
            using var handler = new TestCacheReadDelegatingHandler(_tempPath);
#pragma warning restore BREAK7003 // Type or member is obsolete

            handler.ResponseSnapshotsPath.Should().Be(_tempPath);
            handler.Should().BeAssignableTo<ResponseSnapshotReplayHandler>();
        }

        [TestMethod]
        public async Task TestCacheReadDelegatingHandler_SendAsync_ReplaysResponseFile()
        {
            var responseFile = Path.Combine(_tempPath, "services.odata.org", "People", "root.json");
            Directory.CreateDirectory(Path.GetDirectoryName(responseFile));
            await File.WriteAllTextAsync(responseFile, "{ \"value\": 5 }", TestContext.CancellationToken);
#pragma warning disable BREAK7003 // Type or member is obsolete
            using var handler = new TestCacheReadDelegatingHandler(_tempPath);
#pragma warning restore BREAK7003 // Type or member is obsolete

            var response = await handler.SendAsyncInternal(CreateRequest());

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType.MediaType.Should().Be("application/json");
            (await response.Content.ReadAsStringAsync(TestContext.CancellationToken)).Should().Be("{ \"value\": 5 }");
        }

        [TestMethod]
        public async Task TestCacheReadDelegatingHandler_SendAsync_NoResponseFile_Throws()
        {
#pragma warning disable BREAK7003 // Type or member is obsolete
            using var handler = new TestCacheReadDelegatingHandler(_tempPath);
#pragma warning restore BREAK7003 // Type or member is obsolete
            var expectedPath = Path.Combine(_tempPath, "services.odata.org", "People", "root.json");

            Func<Task> act = () => handler.SendAsyncInternal(CreateRequest());

            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage($"No response snapshot file could be found at the path: {expectedPath}.");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates a request for JSON from a fixed URI.
        /// </summary>
        /// <returns>The request.</returns>
        private static HttpRequestMessage CreateRequest()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/People");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            return request;
        }

        #endregion

    }

}

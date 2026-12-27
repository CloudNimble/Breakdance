using CloudNimble.Breakdance.Assemblies.Http;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies.Http
{

    /// <summary>
    /// Tests the functionality of the <see cref="ResponseSnapshotReplayHandler"/>.
    /// </summary>
    [TestClass]
    public class ResponseSnapshotReplayHandlerTests
    {

        #region Fields

        /// <summary>
        /// The temporary snapshot folder of the current test, or <see langword="null"/> when the test did not create one.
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
        /// Deletes the temporary snapshot folder of the current test.
        /// </summary>
        [TestCleanup]
        public void TestCleanup()
        {
            if (_tempPath is not null && Directory.Exists(_tempPath))
            {
                Directory.Delete(_tempPath, recursive: true);
            }
        }

        #endregion

        #region Private Properties

        /// <summary>
        /// Root directory for storing response snapshot files.
        /// </summary>
        private static string ResponseSnapshotsPath => ResponseSnapshotHandlerBaseTests.ResponseSnapshotsPath;

        /// <summary>
        /// Local reference to test data is needed here or MSTest will choke.
        /// </summary>
        private static IEnumerable<object[]> GetPathsAndTestUris => ResponseSnapshotHandlerBaseTests.GetPathsAndTestUris;

        #endregion

        #region Tests

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotReplayHandler"/> can parse the provided set of URIs and read the associated snapshot file.
        /// </summary>
        /// <param name="mediaType">The media type for the request.</param>
        /// <param name="directoryPath">Folder containing response snapshot file.</param>
        /// <param name="fileName">Response snapshot file name.</param>
        /// <param name="requestUri">URI to parse.</param>
        /// <remarks>
        /// If you have not already generated the snapshot files for this test, you should run
        /// the <see cref="ResponseSnapshotCaptureHandlerTests.ResponseSnapshotCaptureHandler_CanWriteFile"/> test first.
        /// </remarks>
        [TestMethod]
#pragma warning disable MSTEST0018 // DynamicData should be valid
        [DynamicData(nameof(GetPathsAndTestUris))]
#pragma warning restore MSTEST0018 // DynamicData should be valid
        public async Task ResponseSnapshotReplayHandler_CanReadFile(string mediaType, string directoryPath, string fileName, string requestUri)
        {
            var handler = new ResponseSnapshotReplayHandler(ResponseSnapshotsPath);
            var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));
            var response = await handler.SendAsyncInternal(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var content = await response.Content.ReadAsStringAsync();
            content.Should().NotBeNullOrEmpty();
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotReplayHandler"/> throws an exception when the expected snapshot file does not exist.
        /// </summary>
        [TestMethod]
        public void ResponseSnapshotReplayHandler_ThrowsException_OnFileMissing()
        {
            var path = Path.Combine(ResponseSnapshotsPath, "services.odata.org", "missing-snapshot-file");
            File.Exists(path).Should().BeFalse();
            var handler = new ResponseSnapshotReplayHandler(ResponseSnapshotsPath);
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/missing-snapshot-file");
            Action act = () => handler.SendAsyncInternal(request).GetAwaiter().GetResult();
            act.Should().Throw<InvalidOperationException>().WithMessage("No response snapshot file could be found at the path: *");
        }

        /// <summary>
        /// Tests that providing a <see cref="MediaTypeWithQualityHeaderValue"/> in the Accept header will cause the <see cref="ResponseSnapshotReplayHandler"/>
        /// to look for a file with a specific extension. The file must already exist.
        /// </summary>
        /// <remarks>
        /// The <see cref="ResponseSnapshotReplayHandler"/> will automatically set the response ContentType to the
        /// appropriate value based on the Accept header ContentType.
        /// </remarks>
        [TestMethod]
        public async Task ResponseSnapshotReplayHandler_MediaType_ReflectsFileExtension()
        {
            var path = Path.Combine(ResponseSnapshotsPath, "services.odata.org", "metadata.xml");
            var dir = Directory.GetCurrentDirectory();
            File.Exists(path).Should().BeTrue();
            var handler = new ResponseSnapshotReplayHandler(ResponseSnapshotsPath);
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/$metadata");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/xml"));
            var response = await handler.SendAsyncInternal(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType.ToString().Should().StartWith("text/xml");
            var content = await response.Content.ReadAsStringAsync();
            content.Should().NotBeNullOrEmpty();
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotReplayHandler"/> retries a locked snapshot read three times by default.
        /// </summary>
        [TestMethod]
        public void ResponseSnapshotReplayHandler_ReadRetryCount_DefaultsToThree()
        {
            var handler = new ResponseSnapshotReplayHandler(ResponseSnapshotsPath);

            handler.ReadRetryCount.Should().Be(3);
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotReplayHandler"/> waits for a locked snapshot file and reads it once the
        /// lock is released.
        /// </summary>
        [TestMethod]
        public async Task ResponseSnapshotReplayHandler_SendAsync_FileLocked_RetriesUntilReleased()
        {
            var snapshotPath = CreateSnapshot("{ \"value\": 4 }");
            var handler = new ResponseSnapshotReplayHandler(_tempPath);
            var request = CreatePeopleRequest();

            Task<HttpResponseMessage> sendTask;
            using (new FileStream(snapshotPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                sendTask = handler.SendAsyncInternal(request);
                await Task.Delay(40, TestContext.CancellationToken);
                sendTask.IsCompleted.Should().BeFalse();
            }

            var response = await sendTask;

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync(TestContext.CancellationToken)).Should().Be("{ \"value\": 4 }");
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotReplayHandler"/> stops retrying a snapshot file that stays locked.
        /// </summary>
        [TestMethod]
        public async Task ResponseSnapshotReplayHandler_SendAsync_FileStaysLocked_ThrowsAfterRetries()
        {
            var snapshotPath = CreateSnapshot("{ \"value\": 5 }");
            var handler = new ResponseSnapshotReplayHandler(_tempPath);
            var request = CreatePeopleRequest();

            using (new FileStream(snapshotPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var stopwatch = Stopwatch.StartNew();
                Func<Task> act = () => handler.SendAsyncInternal(request);

                await act.Should().ThrowAsync<IOException>();

                // Three retries wait 25, 50 and 100 milliseconds.
                stopwatch.ElapsedMilliseconds.Should().BeGreaterThanOrEqualTo(175);
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates the request whose snapshot is <c>services.odata.org/People/root.json</c>.
        /// </summary>
        /// <returns>The request.</returns>
        private static HttpRequestMessage CreatePeopleRequest()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/People");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            return request;
        }

        /// <summary>
        /// Creates a People snapshot in a temporary folder for the current test.
        /// </summary>
        /// <param name="content">The snapshot text.</param>
        /// <returns>The full path of the snapshot file.</returns>
        private string CreateSnapshot(string content)
        {
            _tempPath = Path.Combine(Path.GetTempPath(), $"breakdance-replay-{Guid.NewGuid():N}");
            var snapshotPath = Path.Combine(_tempPath, "services.odata.org", "People", "root.json");
            Directory.CreateDirectory(Path.GetDirectoryName(snapshotPath));
            File.WriteAllText(snapshotPath, content, Encoding.UTF8);

            return snapshotPath;
        }

        #endregion

    }

}

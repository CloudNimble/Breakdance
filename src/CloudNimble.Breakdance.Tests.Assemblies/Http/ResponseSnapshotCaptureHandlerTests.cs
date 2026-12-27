using CloudNimble.Breakdance.Assemblies.Http;
using CloudNimble.Breakdance.Tests.Assemblies.Fixtures;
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
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies.Http
{

    /// <summary>
    /// Tests the functionality of the <see cref="ResponseSnapshotCaptureHandler"/>.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class ResponseSnapshotCaptureHandlerTests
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
        internal static IEnumerable<object[]> GetPathsAndTestUris => ResponseSnapshotHandlerBaseTests.GetPathsAndTestUris;

        #endregion

        #region Tests

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotCaptureHandler"/> can parse the provided set of URIs and write the response to a snapshot file.
        /// </summary>
        /// <param name="mediaType">The media type for the request.</param>
        /// <param name="directoryPath">Folder containing response snapshot file.</param>
        /// <param name="fileName">Response snapshot file name.</param>
        /// <param name="requestUri">URI to parse.</param>
        [TestMethod]
#pragma warning disable MSTEST0018 // DynamicData should be valid
        [DynamicData(nameof(GetPathsAndTestUris))]
#pragma warning restore MSTEST0018 // DynamicData should be valid
        public async Task ResponseSnapshotCaptureHandler_CanWriteFile(string mediaType, string directoryPath, string fileName, string requestUri)
        {
            var handler = new ResponseSnapshotCaptureHandler(ResponseSnapshotsPath)
            {
                InnerHandler = new FakeHttpResponseHandler()
            };

            var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));
            var response = await handler.SendAsyncInternal(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var content = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
            content.Should().NotBeNullOrEmpty();

            // The test data writes paths with Windows separators.
            File.Exists(Path.Combine(ResponseSnapshotsPath, directoryPath.Replace('\\', Path.DirectorySeparatorChar), $"{fileName}{ResponseSnapshotHandlerBase.GetFileExtensionString(request)}")).Should().BeTrue();
        }

        /// <summary>
        /// Tests that providing a <see cref="MediaTypeWithQualityHeaderValue"/> in the Accept header will cause the <see cref="ResponseSnapshotCaptureHandler"/>
        /// to generate a snapshot file with the appropriate extension.
        /// </summary>
        [TestMethod]
        public async Task ResponseSnapshotCaptureHandler_FileExtension_ReflectsMediaType()
        {
            var handler = new ResponseSnapshotCaptureHandler(ResponseSnapshotsPath)
            {
                InnerHandler = new FakeHttpResponseHandler()
            };

            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/$metadata");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/xml"));
            var response = await handler.SendAsyncInternal(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var content = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
            content.Should().NotBeNullOrEmpty();

            File.Exists(Path.Combine(ResponseSnapshotsPath, "services.odata.org", "metadata.xml")).Should().BeTrue();
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotCaptureHandler"/> saves the content of the response it returns.
        /// </summary>
        [TestMethod]
        public async Task ResponseSnapshotCaptureHandler_SendAsync_WritesResponseContent()
        {
            var innerHandler = new FixedResponseHandler("{ \"value\": 1 }");
            var handler = new ResponseSnapshotCaptureHandler(CreateTempPath())
            {
                InnerHandler = innerHandler
            };
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/People?$top=1");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await handler.SendAsyncInternal(request);

            innerHandler.RequestCount.Should().Be(1);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync(TestContext.CancellationToken)).Should().Be("{ \"value\": 1 }");
            var snapshotPath = Path.Combine(_tempPath, "services.odata.org", "People", "top=1.json");
            (await File.ReadAllTextAsync(snapshotPath, TestContext.CancellationToken)).Should().Be("{ \"value\": 1 }");
            Directory.GetFiles(Path.GetDirectoryName(snapshotPath)).Should().ContainSingle().Which.Should().Be(snapshotPath);
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotCaptureHandler"/> saves nothing when the inner handler returns no response.
        /// </summary>
        [TestMethod]
        public async Task ResponseSnapshotCaptureHandler_SendAsync_NullResponse_WritesNothing()
        {
            var handler = new ResponseSnapshotCaptureHandler(CreateTempPath())
            {
                InnerHandler = new NullResponseHandler()
            };
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/People");

            var response = await handler.SendAsyncInternal(request);

            response.Should().BeNull();
            Directory.EnumerateFileSystemEntries(_tempPath).Should().BeEmpty();
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotCaptureHandler"/> rejects a null request.
        /// </summary>
        [TestMethod]
        public async Task ResponseSnapshotCaptureHandler_SendAsync_NullRequest_Throws()
        {
            var handler = new ResponseSnapshotCaptureHandler(CreateTempPath())
            {
                InnerHandler = new FixedResponseHandler("{ }")
            };

            Func<Task> act = () => handler.SendAsyncInternal(null);

            (await act.Should().ThrowAsync<ArgumentNullException>()).Which.ParamName.Should().Be("request");
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotCaptureHandler"/> waits for a locked snapshot file and writes it once the
        /// lock is released.
        /// </summary>
        /// <remarks>
        /// Windows refuses to replace a file another handle opened with <see cref="FileShare.None"/>. Unix lets the replace
        /// succeed while that handle is open, so this lock is a Windows sharing violation.
        /// </remarks>
        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public async Task ResponseSnapshotCaptureHandler_SendAsync_FileLocked_RetriesUntilReleased()
        {
            var handler = new ResponseSnapshotCaptureHandler(CreateTempPath())
            {
                InnerHandler = new FixedResponseHandler("{ \"value\": 2 }")
            };
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/People");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            var snapshotPath = Path.Combine(_tempPath, "services.odata.org", "People", "root.json");
            Directory.CreateDirectory(Path.GetDirectoryName(snapshotPath));

            Task<HttpResponseMessage> sendTask;
            using (new FileStream(snapshotPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                sendTask = handler.SendAsyncInternal(request);
                await Task.Delay(120, TestContext.CancellationToken);
                sendTask.IsCompleted.Should().BeFalse();
            }

            var response = await sendTask;

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await File.ReadAllTextAsync(snapshotPath, TestContext.CancellationToken)).Should().Be("{ \"value\": 2 }");
        }

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotCaptureHandler"/> stops retrying a snapshot file that stays locked.
        /// </summary>
        /// <remarks>
        /// Windows refuses to replace a file another handle opened with <see cref="FileShare.None"/>. Unix lets the replace
        /// succeed while that handle is open, so this lock is a Windows sharing violation.
        /// </remarks>
        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public async Task ResponseSnapshotCaptureHandler_SendAsync_FileStaysLocked_ThrowsAfterRetries()
        {
            var handler = new ResponseSnapshotCaptureHandler(CreateTempPath())
            {
                InnerHandler = new FixedResponseHandler("{ \"value\": 3 }")
            };
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org/People");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            var snapshotPath = Path.Combine(_tempPath, "services.odata.org", "People", "root.json");
            Directory.CreateDirectory(Path.GetDirectoryName(snapshotPath));

            using (new FileStream(snapshotPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                var stopwatch = Stopwatch.StartNew();
                Func<Task> act = () => handler.SendAsyncInternal(request);

                await act.Should().ThrowAsync<IOException>();

                // Five retries wait 50, 100, 200, 400 and 800 milliseconds.
                stopwatch.ElapsedMilliseconds.Should().BeGreaterThanOrEqualTo(1400);
            }

            new FileInfo(snapshotPath).Length.Should().Be(0);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates an empty temporary snapshot folder for the current test, which <see cref="TestCleanup"/> deletes.
        /// </summary>
        /// <returns>The full path of the folder.</returns>
        private string CreateTempPath()
        {
            _tempPath = Path.Combine(Path.GetTempPath(), $"breakdance-capture-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempPath);

            return _tempPath;
        }

        #endregion

        #region Private Classes

        /// <summary>
        /// A fake <see cref="DelegatingHandler"/> to provide the required base handler for testing.
        /// </summary>
        private class FakeHttpResponseHandler : DelegatingHandler
        {

            /// <summary>
            /// Sends the request and returns a fake response.
            /// </summary>
            /// <param name="request">The <see cref="HttpRequestMessage"/> to process.</param>
            /// <param name="cancellationToken">Token for cancelling the asynchronous operation.</param>
            /// <returns>A fake <see cref="HttpResponseMessage"/> with empty JSON content.</returns>
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{ }", Encoding.UTF8)
                };
                return Task.FromResult(response);
            }

        }

        #endregion

    }

}

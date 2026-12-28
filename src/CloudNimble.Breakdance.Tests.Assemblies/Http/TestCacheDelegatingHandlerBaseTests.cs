using CloudNimble.Breakdance.Assemblies.Http;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;

namespace CloudNimble.Breakdance.Tests.Assemblies.Http
{

    /// <summary>
    /// Tests the obsolete <c>TestCacheDelegatingHandlerBase</c>, which keeps working as a
    /// <see cref="ResponseSnapshotHandlerBase"/> until it is removed.
    /// </summary>
    [TestClass]
    public class TestCacheDelegatingHandlerBaseTests
    {

        [TestMethod]
        public void TestCacheDelegatingHandlerBase_Constructor_SetsBothPathProperties()
        {
            var path = Path.Combine("TestData", "Responses");

#pragma warning disable BREAK7003 // Type or member is obsolete
            using var handler = new TestCacheDelegatingHandlerBase(path);

            handler.ResponseFilesPath.Should().Be(path);
#pragma warning restore BREAK7003 // Type or member is obsolete
            handler.ResponseSnapshotsPath.Should().Be(path);
            handler.Should().BeAssignableTo<ResponseSnapshotHandlerBase>();
        }

    }

}

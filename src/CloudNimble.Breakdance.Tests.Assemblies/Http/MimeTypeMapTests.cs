using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MimeTypes;
using System;

namespace CloudNimble.Breakdance.Tests.Assemblies.Http
{

    /// <summary>
    /// Tests the functionality of the <see cref="MimeTypeMap"/>.
    /// </summary>
    [TestClass]
    public class MimeTypeMapTests
    {

        #region TryGetMimeType

        [TestMethod]
        [DataRow(".json")]
        [DataRow("json")]
        [DataRow("snapshot.json")]
        [DataRow("archive.tar.json")]
        [DataRow("SNAPSHOT.JSON")]
        [DataRow("https://services.odata.org/snapshot.json?$top=2&file=other.xml")]
        [DataRow(".json?download=true")]
        public void MimeTypeMap_TryGetMimeType_RegisteredExtension_ReturnsTrue(string name)
        {
            MimeTypeMap.TryGetMimeType(name, out var mimeType).Should().BeTrue();

            mimeType.Should().Be("application/json");
        }

        [TestMethod]
        [DataRow(".breakdance-unregistered")]
        [DataRow("breakdance-unregistered")]
        [DataRow("snapshot.breakdance-unregistered")]
        [DataRow("snapshot.")]
        [DataRow("")]
        [DataRow("?file=snapshot.json")]
        public void MimeTypeMap_TryGetMimeType_UnregisteredExtension_ReturnsFalse(string name)
        {
            MimeTypeMap.TryGetMimeType(name, out var mimeType).Should().BeFalse();

            mimeType.Should().BeNull();
        }

        [TestMethod]
        public void MimeTypeMap_TryGetMimeType_Null_Throws()
        {
            Action act = () => MimeTypeMap.TryGetMimeType(null, out _);

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("str");
        }

        #endregion

        #region GetMimeType

        [TestMethod]
        public void MimeTypeMap_GetMimeType_RegisteredExtension_ReturnsMediaType()
        {
            MimeTypeMap.GetMimeType("metadata.xml").Should().Be("text/xml");
        }

        [TestMethod]
        public void MimeTypeMap_GetMimeType_UnregisteredExtension_ReturnsOctetStream()
        {
            MimeTypeMap.GetMimeType("snapshot.breakdance-unregistered").Should().Be("application/octet-stream");
        }

        [TestMethod]
        public void MimeTypeMap_GetMimeType_Null_Throws()
        {
            Action act = () => MimeTypeMap.GetMimeType(null);

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("str");
        }

        #endregion

        #region GetExtension

        [TestMethod]
        public void MimeTypeMap_GetExtension_RegisteredMediaType_ReturnsExtension()
        {
            MimeTypeMap.GetExtension("application/json").Should().Be(".json");
            MimeTypeMap.GetExtension("APPLICATION/JSON", throwErrorIfNotFound: false).Should().Be(".json");
        }

        [TestMethod]
        public void MimeTypeMap_GetExtension_Null_ReturnsEmptyString()
        {
            MimeTypeMap.GetExtension(null).Should().BeEmpty();
        }

        [TestMethod]
        public void MimeTypeMap_GetExtension_StartsWithPeriod_Throws()
        {
            Action act = () => MimeTypeMap.GetExtension(".json", throwErrorIfNotFound: false);

            act.Should().Throw<ArgumentException>().WithMessage("Requested mime type is not valid: .json");
        }

        [TestMethod]
        public void MimeTypeMap_GetExtension_UnregisteredMediaType_Throws()
        {
            Action act = () => MimeTypeMap.GetExtension("application/x-breakdance-unregistered");

            act.Should().Throw<ArgumentException>().WithMessage("Requested mime type is not registered: application/x-breakdance-unregistered");
        }

        [TestMethod]
        public void MimeTypeMap_GetExtension_UnregisteredMediaType_ThrowErrorIfNotFoundFalse_ReturnsEmptyString()
        {
            MimeTypeMap.GetExtension("application/x-breakdance-unregistered", throwErrorIfNotFound: false).Should().BeEmpty();
        }

        #endregion

    }

}

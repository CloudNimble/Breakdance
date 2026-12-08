using CloudNimble.Breakdance.Assemblies.Http;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;

namespace CloudNimble.Breakdance.Tests.Assemblies.Http
{

    /// <summary>
    /// Tests the functionality of the <see cref="ResponseSnapshotHandlerBase"/>.
    /// </summary>
    [TestClass]
    public class ResponseSnapshotHandlerBaseTests
    {

        #region Properties

        /// <summary>
        /// Root directory for storing response snapshot files.
        /// </summary>
        internal static string ResponseSnapshotsPath = Path.Combine("..", "..", "..", "..", "CloudNimble.Breakdance.Tests.Assemblies", "ResponseFiles");

        /// <summary>
        /// A short root directory for the path-length tests. Nothing is written to it.
        /// </summary>
        private static readonly string LongPathRoot = Path.Combine(Path.GetTempPath(), "breakdance-snapshots");

        /// <summary>
        /// Provides a set of URIs for testing functionality of the <see cref="ResponseSnapshotHandlerBase"/>.
        /// </summary>
        /// <remarks>
        /// PLEASE NOTE: Based on your installation folder and your operating system, you may end up with a file path that
        ///              exceeds the allowable maximum for your operating system. If that is the case, you can choose to comment
        ///              out the longer lines in the data set below or modify the folder specified in the <see cref="ResponseSnapshotsPath"/>
        ///              variable above to shorten the path.
        /// </remarks>
        internal static IEnumerable<object[]> GetPathsAndTestUris =>
            new List<object[]>
            {
                new object[] { "application/json", "test.somewebsite.io\\v2\\TestCaseStages\\expand=TestCase\\expand=Test\\expand=Offering\\expand=CompanyTemplateDepartmentCaseStageType", "orderby=TestSortOrderName", "https://test.somewebsite.io/v2/TestCaseStages?$expand=TestCase($expand=Test($expand=Offering($expand=Company)),Template),Department,CaseStageType&$orderby=Test/SortOrder,Name" },
                new object[] { "application/json", "services.odata.org", "root", "https://services.odata.org" },
                new object[] { "text/xml",         "services.odata.org", "metadata", "https://services.odata.org/$metadata" },
                new object[] { "application/json", "services.odata.org\\Entity", "filter=query", "https://services.odata.org/Entity?$filter=query" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People", "root", "https://services.odata.org/TripPinRESTierService/People" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'russellwhyte'", "root", "https://services.odata.org/TripPinRESTierService/People('russellwhyte')" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Airports\\'KSFO'\\Name", "root", "https://services.odata.org/TripPinRESTierService/Airports('KSFO')/Name" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Airports\\'KSFO'\\Location\\Address", "root", "https://services.odata.org/TripPinRESTierService/Airports('KSFO')/Location/Address" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Airports\\'KSFO'\\Name", "value", "https://services.odata.org/TripPinRESTierService/Airports('KSFO')/Name/$value" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'russellwhyte'\\Gender", "value", "https://services.odata.org/TripPinRESTierService/People('russellwhyte')/Gender/$value" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Airports\\'KSFO'\\Location", "root", "https://services.odata.org/TripPinRESTierService/Airports('KSFO')/Location" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'russellwhyte'\\AddressInfo", "root", "https://services.odata.org/TripPinRESTierService/People('russellwhyte')/AddressInfo" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People", "filter=FirstName_eq_'Scott'", "https://services.odata.org/TripPinRESTierService/People?$filter=FirstName eq 'Scott'" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Airports", "filter=containsLocationAddress_'San_Francisco'", "https://services.odata.org/TripPinRESTierService/Airports?$filter=contains(Location/Address, 'San Francisco')" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Airports", "select=Name_IcaoCode", "https://services.odata.org/TripPinRESTierService/Airports?$select=Name, IcaoCode" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'scottketchum'\\Trips", "orderby=EndsAt_desc", "https://services.odata.org/TripPinRESTierService/People('scottketchum')/Trips?$orderby=EndsAt desc" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People", "top=2", "https://services.odata.org/TripPinRESTierService/People?$top=2" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People", "skip=18", "https://services.odata.org/TripPinRESTierService/People?$skip=18" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People", "count", "https://services.odata.org/TripPinRESTierService/People/$count" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Me\\Friends", "filter=FriendsanyffFirstName_eq_'Scott'", "https://services.odata.org/TripPinRESTierService/Me/Friends?$filter=Friends/any(f:f/FirstName eq 'Scott')" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'keithpinckney'\\expand=Trips", "root", "https://services.odata.org/TripPinRESTierService/People('keithpinckney')?$expand=Trips" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'russellwhyte'\\expand=Trips", "top=1", "https://services.odata.org/TripPinRESTierService/People('russellwhyte')?$expand=Trips($top=1)" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'russellwhyte'\\expand=Trips", "select=TripId_Name", "https://services.odata.org/TripPinRESTierService/People('russellwhyte')?$expand=Trips($select=TripId, Name)" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'russellwhyte'\\expand=Trips", "filter=Name_eq_'Trip_in_US'", "https://services.odata.org/TripPinRESTierService/People('russellwhyte')?$expand=Trips($filter=Name eq 'Trip in US')" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\GetNearestAirport\\lat_=_33_lon_=_-118", "root", "https://services.odata.org/TripPinRESTierService/GetNearestAirport(lat = 33, lon = -118)" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\ResetDataSource", "root", "https://services.odata.org/TripPinRESTierService/ResetDataSource" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Airlines", "root", "https://services.odata.org/TripPinRESTierService/Airlines" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\Airlines\\'AA'", "root", "https://services.odata.org/TripPinRESTierService/Airlines('AA')" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People", "filter=Gender_eq_Microsoft.OData.Service.Sample.TrippinInMemory.Models.PersonGender'Female'", "https://services.odata.org/TripPinRESTierService/People?$filter=Gender eq Microsoft.OData.Service.Sample.TrippinInMemory.Models.PersonGender'Female'" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'russellwhyte'\\Trips\\0\\Microsoft.OData.Service.Sample.TrippinInMemory.Models.GetInvolvedPeople", "root", "https://services.odata.org/TripPinRESTierService/People('russellwhyte')/Trips(0)/Microsoft.OData.Service.Sample.TrippinInMemory.Models.GetInvolvedPeople" },
                new object[] { "application/json", "services.odata.org\\TripPinRESTierService\\People\\'russellwhyte'\\Microsoft.OData.Service.Sample.TrippinInMemory.Models.ShareTrip", "root", "https://services.odata.org/TripPinRESTierService/People('russellwhyte')/Microsoft.OData.Service.Sample.TrippinInMemory.Models.ShareTrip" },
            };

        #endregion

        #region Tests

        /// <summary>
        /// Tests that the <see cref="ResponseSnapshotHandlerBase"/> can correctly parse all of the records provided in <see cref="GetPathsAndTestUris"/>.
        /// </summary>
        /// <param name="mediaType">The media type for the request.</param>
        /// <param name="directoryPath">The expected directory path.</param>
        /// <param name="fileName">The expected file name.</param>
        /// <param name="requestUri">The request URI to parse.</param>
        [TestMethod]
#pragma warning disable MSTEST0018 // DynamicData should be valid
        [DynamicData(nameof(GetPathsAndTestUris))]
#pragma warning restore MSTEST0018 // DynamicData should be valid
        public void GetPathInfo_CanParse_Uris(string mediaType, string directoryPath, string fileName, string requestUri)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));

            var (DirectoryPath, FilePath) = ResponseSnapshotHandlerBase.GetPathInfo(request, ResponseSnapshotsPath);

            Path.GetFileName(FilePath).IndexOfAny(Path.GetInvalidFileNameChars()).Should().BeLessThan(0);
            // The test data writes paths with Windows separators; GetPathInfo uses this platform's.
            DirectoryPath.Should().Be(directoryPath.Replace('\\', Path.DirectorySeparatorChar));
            FilePath.Should().Be($"{fileName}{ResponseSnapshotHandlerBase.GetFileExtensionString(request)}");
        }

        /// <summary>
        /// Tests that a URI without path segments is rejected.
        /// </summary>
        [TestMethod]
        public void GetPathInfo_UriWithoutSegments_Throws()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "mailto:someone@example.com");
            request.RequestUri.Segments.Should().BeEmpty();

            Action act = () => ResponseSnapshotHandlerBase.GetPathInfo(request, LongPathRoot);

            act.Should().Throw<ArgumentException>()
                .WithMessage("The specified HttpRequestMessage has an invalid RequestUri.*")
                .Which.ParamName.Should().Be("request");
        }

        /// <summary>
        /// Tests that a file name that makes the full path longer than 260 characters is shortened to fit.
        /// </summary>
        [TestMethod]
        public void GetPathInfo_PathTooLong_LongFileName_TrimsFileName()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"https://services.odata.org/People?$filter={new string('a', 300)}");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var (DirectoryPath, FilePath) = ResponseSnapshotHandlerBase.GetPathInfo(request, LongPathRoot);

            DirectoryPath.Should().Be(Path.Combine("services.odata.org", "People"));
            FilePath.Should().StartWith("filter=aaaa").And.EndWith("a.json");
            FilePath.Length.Should().BeLessThan("filter=".Length + 300 + ".json".Length);
            Path.Combine(Path.GetFullPath(LongPathRoot), DirectoryPath, FilePath).Length.Should().Be(259);
        }

        /// <summary>
        /// Tests that a directory that makes the full path longer than 260 characters cannot be shortened.
        /// </summary>
        [TestMethod]
        public void GetPathInfo_PathTooLong_LongDirectory_Throws()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"https://services.odata.org/{new string('a', 300)}/People");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            var fullPath = Path.Combine(Path.GetFullPath(LongPathRoot), "services.odata.org", new string('a', 300), "People", "root.json");

            Action act = () => ResponseSnapshotHandlerBase.GetPathInfo(request, LongPathRoot);

            act.Should().Throw<InvalidOperationException>()
                .WithMessage($"Unable to convert the specified URI into a path that can be stored on the file system because the path is too long. Full path = {fullPath}");
        }

        /// <summary>
        /// Tests that a directory that leaves room for none of the file name's characters cannot be shortened.
        /// </summary>
        [TestMethod]
        public void GetPathInfo_PathTooLong_ByTheLengthOfTheFileName_Throws()
        {
            // The file name is "root", so the path has to be four characters too long: 264.
            var fixedLength = Path.Combine(Path.GetFullPath(LongPathRoot), "services.odata.org", "a", "People", "root.json").Length;
            var segment = new string('a', 1 + 264 - fixedLength);
            var request = new HttpRequestMessage(HttpMethod.Get, $"https://services.odata.org/{segment}/People");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            var fullPath = Path.Combine(Path.GetFullPath(LongPathRoot), "services.odata.org", segment, "People", "root.json");
            fullPath.Length.Should().Be(264);

            Action act = () => ResponseSnapshotHandlerBase.GetPathInfo(request, LongPathRoot);

            act.Should().Throw<InvalidOperationException>()
                .WithMessage($"Unable to convert the specified URI into a path that can be stored on the file system because the path is too long. Full path = {fullPath}");
        }

        /// <summary>
        /// Tests that the first media type in the Accept header selects the file extension.
        /// </summary>
        [TestMethod]
        public void GetFileExtensionString_AcceptHeader_ReturnsExtensionOfFirstMediaType()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/xml"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            ResponseSnapshotHandlerBase.GetFileExtensionString(request).Should().Be(".xml");
        }

        /// <summary>
        /// Tests that a request without an Accept header has no file extension.
        /// </summary>
        [TestMethod]
        public void GetFileExtensionString_NoAcceptHeader_ReturnsEmptyString()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org");

            ResponseSnapshotHandlerBase.GetFileExtensionString(request).Should().BeEmpty();
        }

        /// <summary>
        /// Tests that a media type without a registered extension is rejected.
        /// </summary>
        [TestMethod]
        public void GetFileExtensionString_UnregisteredMediaType_Throws()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "https://services.odata.org");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/x-breakdance-unregistered"));

            Action act = () => ResponseSnapshotHandlerBase.GetFileExtensionString(request);

            act.Should().Throw<ArgumentException>().WithMessage("Requested mime type is not registered: application/x-breakdance-unregistered");
        }

        /// <summary>
        /// Tests that a null request is rejected.
        /// </summary>
        [TestMethod]
        public void GetFileExtensionString_NullRequest_Throws()
        {
            Action act = () => ResponseSnapshotHandlerBase.GetFileExtensionString(null);

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("request");
        }

        /// <summary>
        /// Tests that the media type of a snapshot comes from its file extension.
        /// </summary>
        [TestMethod]
        public void GetResponseMediaTypeString_ReturnsMediaTypeOfExtension()
        {
            ResponseSnapshotHandlerBase.GetResponseMediaTypeString(Path.Combine("services.odata.org", "metadata.xml")).Should().Be("text/xml");
            ResponseSnapshotHandlerBase.GetResponseMediaTypeString("root.json").Should().Be("application/json");
            ResponseSnapshotHandlerBase.GetResponseMediaTypeString("root").Should().Be("application/octet-stream");
        }

        /// <summary>
        /// Tests that the constructor keeps the snapshot folder it is given.
        /// </summary>
        [TestMethod]
        public void ResponseSnapshotHandlerBase_Constructor_SetsResponseSnapshotsPath()
        {
            using var handler = new ResponseSnapshotHandlerBase(LongPathRoot);

            handler.ResponseSnapshotsPath.Should().Be(LongPathRoot);
        }

        #endregion

    }

}

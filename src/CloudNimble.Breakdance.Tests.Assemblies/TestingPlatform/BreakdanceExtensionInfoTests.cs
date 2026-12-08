using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace CloudNimble.Breakdance.Tests.Assemblies.TestingPlatform
{

    /// <summary>
    /// Tests the functionality of the <see cref="BreakdanceExtensionInfo"/>.
    /// </summary>
    [TestClass]
    public class BreakdanceExtensionInfoTests
    {

        [TestMethod]
        public void BreakdanceExtensionInfo_Version_IsTheAssemblyVersion()
        {
            var assemblyVersion = typeof(BreakdanceExtensionInfo).Assembly.GetName().Version;

            BreakdanceExtensionInfo.Version.Should().Be(assemblyVersion.ToString());
            Version.Parse(BreakdanceExtensionInfo.Version).Should().Be(assemblyVersion);
        }

    }

}

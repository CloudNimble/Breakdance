using CloudNimble.Breakdance.Analyzers;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    [TestClass]
    public class DefaultTargetFrameworkResolverTests
    {

        #region Public Methods

        [TestMethod]
        [DataRow("net10.0", "net48;net10.0;net11.0", "net48", "net10.0")]
        [DataRow("NET10.0", "net48;net10.0;net11.0", "net48", "net10.0")]
        [DataRow("net12.0", "net48;net10.0;net11.0", "net48", "net11.0")]
        [DataRow("net11.0", "net10.0,net11.0", "net10.0", "net11.0")]
        [DataRow("net12.0", "net48,net10.0,net11.0", "net48", "net11.0")]
        [DataRow("net12.0", "net11.0;net48;net10.0", "net48", "net11.0")]
        [DataRow("net12.0", "net48;net472", "net48", "net48")]
        [DataRow("net12.0", "net472;netstandard2.0", "net472", "netstandard2.0")]
        [DataRow("net12.0", "net9.0;net10.0-windows", "net9.0", "net10.0-windows")]
        [DataRow("net12.0", "netcoreapp3.1;net48", "net48", "netcoreapp3.1")]
        [DataRow("net10.0", "", "net8.0", "net8.0")]
        [DataRow("", "net48; net10.0 ;", "net48", "net10.0")]
        [DataRow("net10.0", "", "", "")]
        public void DefaultTargetFrameworkResolver_Resolve(string preferred, string targetFrameworks, string targetFramework, string expected)
        {
            DefaultTargetFrameworkResolver.Resolve(preferred, targetFrameworks, targetFramework).Should().Be(expected);
        }

        #endregion

    }

}

using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies.Attributes
{

    /// <summary>
    /// Tests the functionality of the <see cref="BreakdancePublicApiAttribute"/>.
    /// </summary>
    /// <remarks>
    /// The attribute is created with its constructor. Applying it to a class would make Breakdance generate a baseline test
    /// for it.
    /// </remarks>
    [TestClass]
    public class BreakdancePublicApiAttributeTests
    {

        [TestMethod]
        public void BreakdancePublicApiAttribute_Constructor_SetsTypeAndDefaultFilter()
        {
            var attribute = new BreakdancePublicApiAttribute(typeof(BreakdanceTestBase));

            attribute.Type.Should().Be(typeof(BreakdanceTestBase));
            attribute.Filter.Should().Be("Assembly");
        }

        [TestMethod]
        public void BreakdancePublicApiAttribute_Filter_CanBeSet()
        {
            var attribute = new BreakdancePublicApiAttribute(typeof(BreakdanceTestBase))
            {
                Filter = "CloudNimble.Breakdance.Assemblies.Http.*"
            };

            attribute.Filter.Should().Be("CloudNimble.Breakdance.Assemblies.Http.*");
            attribute.Type.Should().Be(typeof(BreakdanceTestBase));
        }

        [TestMethod]
        public void BreakdancePublicApiAttribute_Usage_AllowsMultipleOnClasses()
        {
            var usage = typeof(BreakdancePublicApiAttribute).GetCustomAttribute<AttributeUsageAttribute>();

            usage.ValidOn.Should().Be(AttributeTargets.Class);
            usage.AllowMultiple.Should().BeTrue();
            usage.Inherited.Should().BeFalse();
        }

    }

}

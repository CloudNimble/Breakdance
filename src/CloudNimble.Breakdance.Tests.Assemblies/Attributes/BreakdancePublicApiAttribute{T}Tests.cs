using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies.Attributes
{

    /// <summary>
    /// Tests the functionality of the <see cref="BreakdancePublicApiAttribute{T}"/>.
    /// </summary>
    /// <remarks>
    /// The attribute is created with its constructor. Applying it to a class would make Breakdance generate a baseline test
    /// for it.
    /// </remarks>
    [TestClass]
    public class BreakdancePublicApiAttributeOfTTests
    {

        [TestMethod]
        public void BreakdancePublicApiAttributeOfT_Constructor_SetsDefaultFilter()
        {
            var attribute = new BreakdancePublicApiAttribute<BreakdanceTestBase>();

            attribute.Filter.Should().Be("Assembly");
        }

        [TestMethod]
        public void BreakdancePublicApiAttributeOfT_Filter_CanBeSet()
        {
            var attribute = new BreakdancePublicApiAttribute<BreakdanceTestBase>
            {
                Filter = "CloudNimble.Breakdance.Assemblies.Http.*"
            };

            attribute.Filter.Should().Be("CloudNimble.Breakdance.Assemblies.Http.*");
        }

        [TestMethod]
        public void BreakdancePublicApiAttributeOfT_Usage_AllowsMultipleOnClasses()
        {
            var usage = typeof(BreakdancePublicApiAttribute<>).GetCustomAttribute<AttributeUsageAttribute>();

            usage.ValidOn.Should().Be(AttributeTargets.Class);
            usage.AllowMultiple.Should().BeTrue();
            usage.Inherited.Should().BeFalse();
        }

    }

}

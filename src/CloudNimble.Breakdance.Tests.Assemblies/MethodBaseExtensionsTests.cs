using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.SampleApis;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Pins which fields <see cref="Breakdance_Assemblies_MethodBaseExtensions.IsProtected(FieldInfo, Type)"/> reports as visible to
    /// derived types.
    /// </summary>
    [TestClass]
    public class MethodBaseExtensionsTests
    {

        #region Public Methods

        [TestMethod]
        [DataRow("ProtectedValue", true, DisplayName = "protected")]
        [DataRow("ProtectedInternalValue", true, DisplayName = "protected internal")]
        [DataRow("PrivateProtectedValue", true, DisplayName = "private protected")]
        [DataRow("InstanceValue", false, DisplayName = "public")]
        [DataRow("InternalValue", false, DisplayName = "internal")]
        [DataRow("_privateValue", false, DisplayName = "private")]
        public void MethodBaseExtensions_IsProtected_Field_IsTrueForEachProtectedAccessibility(string fieldName, bool expected)
        {
            var field = typeof(SomeFieldClass).GetField(fieldName, PublicApiHelpers.VisibleMembers);

            field.IsProtected(typeof(SomeFieldClass)).Should().Be(expected);
        }

        [TestMethod]
        public void MethodBaseExtensions_IsProtected_ProtectedFieldOfASealedClass_IsFalse()
        {
            var field = typeof(SomeSealedFieldClass).GetField("ProtectedValue", PublicApiHelpers.VisibleMembers);

            field.IsFamily.Should().BeTrue();
            field.IsProtected(typeof(SomeSealedFieldClass)).Should().BeFalse("nothing can derive from a sealed class");
        }

        [TestMethod]
        public void MethodBaseExtensions_IsProtected_Field_NullArgument_Throws()
        {
            var field = typeof(SomeFieldClass).GetField(nameof(SomeFieldClass.InstanceValue));
            Action nullInfo = () => ((FieldInfo)null).IsProtected(typeof(SomeFieldClass));
            Action nullType = () => field.IsProtected(null);

            nullInfo.Should().Throw<ArgumentNullException>().WithParameterName("info");
            nullType.Should().Throw<ArgumentNullException>().WithParameterName("type");
        }

        #endregion

    }

}

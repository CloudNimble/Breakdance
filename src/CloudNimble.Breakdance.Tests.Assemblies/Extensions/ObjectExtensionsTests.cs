using CloudNimble.Breakdance.Tests.Assemblies.Fixtures;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace CloudNimble.Breakdance.Tests.Assemblies.Extensions
{

    /// <summary>
    /// Tests the functionality of the <see cref="Breakdance_Assemblies_ObjectExtensions"/>.
    /// </summary>
    [TestClass]
    public class ObjectExtensionsTests
    {

        #region Fields

        /// <summary>
        /// The full name of the type the missing-member messages report.
        /// </summary>
        private static readonly string DerivedTypeName = typeof(MemberAccessDerived).FullName;

        #endregion

        #region GetFieldValue

        [TestMethod]
        public void ObjectExtensions_GetFieldValue_FieldOnInstanceType_ReturnsValue()
        {
            new MemberAccessDerived().GetFieldValue("_ownField").Should().Be("own field");
        }

        [TestMethod]
        public void ObjectExtensions_GetFieldValue_PrivateFieldOnBaseType_ReturnsValue()
        {
            new MemberAccessDerived().GetFieldValue("_baseField").Should().Be("base field");
        }

        [TestMethod]
        public void ObjectExtensions_GetFieldValue_MissingField_Throws()
        {
            Action act = () => new MemberAccessDerived().GetFieldValue("_missing");

            act.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Couldn't find field _missing in type {DerivedTypeName}*")
                .Which.ParamName.Should().Be("fieldName");
        }

        [TestMethod]
        public void ObjectExtensions_GetFieldValue_MissingField_ThrowIfNullFalse_ReturnsNull()
        {
            new MemberAccessDerived().GetFieldValue("_missing", throwIfNull: false).Should().BeNull();
        }

        [TestMethod]
        public void ObjectExtensions_GetFieldValue_FieldFound_ThrowIfNullFalse_ReturnsValue()
        {
            new MemberAccessDerived().GetFieldValue("_ownField", throwIfNull: false).Should().Be("own field");
        }

        [TestMethod]
        public void ObjectExtensions_GetFieldValue_NullObject_Throws()
        {
            Action act = () => ((object)null).GetFieldValue("_ownField");

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("obj");
        }

        #endregion

        #region SetFieldValue

        [TestMethod]
        public void ObjectExtensions_SetFieldValue_FieldOnInstanceType_SetsValue()
        {
            var instance = new MemberAccessDerived();

            instance.SetFieldValue("_ownField", "changed");

            instance.ReadOwnField().Should().Be("changed");
            instance.ReadBaseField().Should().Be("base field");
        }

        [TestMethod]
        public void ObjectExtensions_SetFieldValue_PrivateFieldOnBaseType_SetsValue()
        {
            var instance = new MemberAccessDerived();

            instance.SetFieldValue("_baseField", "changed");

            instance.ReadBaseField().Should().Be("changed");
            instance.ReadOwnField().Should().Be("own field");
        }

        [TestMethod]
        public void ObjectExtensions_SetFieldValue_MissingField_Throws()
        {
            Action act = () => new MemberAccessDerived().SetFieldValue("_missing", "changed");

            act.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Couldn't find field _missing in type {DerivedTypeName}*")
                .Which.ParamName.Should().Be("fieldName");
        }

        [TestMethod]
        public void ObjectExtensions_SetFieldValue_NullObject_Throws()
        {
            Action act = () => ((object)null).SetFieldValue("_ownField", "changed");

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("obj");
        }

        #endregion

        #region GetPropertyValue

        [TestMethod]
        public void ObjectExtensions_GetPropertyValue_PropertyOnInstanceType_ReturnsValue()
        {
            new MemberAccessDerived().GetPropertyValue("OwnProperty").Should().Be("own property");
        }

        [TestMethod]
        public void ObjectExtensions_GetPropertyValue_PrivatePropertyOnBaseType_ReturnsValue()
        {
            new MemberAccessDerived().GetPropertyValue("BaseProperty").Should().Be("base property");
        }

        [TestMethod]
        public void ObjectExtensions_GetPropertyValue_MissingProperty_Throws()
        {
            Action act = () => new MemberAccessDerived().GetPropertyValue("Missing");

            act.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Couldn't find property Missing in type {DerivedTypeName}*")
                .Which.ParamName.Should().Be("propertyName");
        }

        [TestMethod]
        public void ObjectExtensions_GetPropertyValue_MissingProperty_ThrowIfNullFalse_ReturnsNull()
        {
            new MemberAccessDerived().GetPropertyValue("Missing", throwIfNull: false).Should().BeNull();
        }

        [TestMethod]
        public void ObjectExtensions_GetPropertyValue_PropertyFound_ThrowIfNullFalse_ReturnsValue()
        {
            new MemberAccessDerived().GetPropertyValue("OwnProperty", throwIfNull: false).Should().Be("own property");
        }

        [TestMethod]
        public void ObjectExtensions_GetPropertyValue_NullObject_Throws()
        {
            Action act = () => ((object)null).GetPropertyValue("OwnProperty");

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("obj");
        }

        #endregion

        #region SetPropertyValue

        [TestMethod]
        public void ObjectExtensions_SetPropertyValue_PropertyOnInstanceType_SetsValue()
        {
            var instance = new MemberAccessDerived();

            instance.SetPropertyValue("OwnProperty", "changed");

            instance.ReadOwnProperty().Should().Be("changed");
            instance.ReadBaseProperty().Should().Be("base property");
        }

        [TestMethod]
        public void ObjectExtensions_SetPropertyValue_PrivatePropertyOnBaseType_SetsValue()
        {
            var instance = new MemberAccessDerived();

            instance.SetPropertyValue("BaseProperty", "changed");

            instance.ReadBaseProperty().Should().Be("changed");
            instance.ReadOwnProperty().Should().Be("own property");
        }

        [TestMethod]
        public void ObjectExtensions_SetPropertyValue_MissingProperty_Throws()
        {
            Action act = () => new MemberAccessDerived().SetPropertyValue("Missing", "changed");

            act.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Couldn't find property Missing in type {DerivedTypeName}*")
                .Which.ParamName.Should().Be("propertyName");
        }

        [TestMethod]
        public void ObjectExtensions_SetPropertyValue_NullObject_Throws()
        {
            Action act = () => ((object)null).SetPropertyValue("OwnProperty", "changed");

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("obj");
        }

        #endregion

    }

}

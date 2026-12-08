using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Pins what <see cref="PrivateType"/> does for every public member, including the behavior it inherited from MSTest that a
    /// caller might not expect.
    /// </summary>
    /// <remarks>
    /// The tests change the static fields of <see cref="PrivateGadget"/>, so they do not run in parallel.
    /// </remarks>
    [TestClass]
    [DoNotParallelize]
    public class PrivateTypeTests
    {

        #region Fields

        private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly string TestAssemblyName = typeof(PrivateGadget).Assembly.GetName().Name;

        private PrivateType _privateType;

        #endregion

        #region Public Methods

        /// <summary>
        /// Puts the gadget's static fields back and wraps the type.
        /// </summary>
        [TestInitialize]
        public void Setup()
        {
            PrivateGadget.Restore();
            _privateType = new PrivateType(typeof(PrivateGadget));
        }

        /// <summary>
        /// Puts the gadget's static fields back for whatever runs next.
        /// </summary>
        [TestCleanup]
        public void Cleanup() => PrivateGadget.Restore();

        #endregion

        #region Constructors

        [TestMethod]
        public void PrivateType_Constructor_FromType_WrapsIt()
        {
            _privateType.ReferencedType.Should().Be(typeof(PrivateGadget));
        }

        [TestMethod]
        public void PrivateType_Constructor_FromNullType_Throws()
        {
            Action act = () => _ = new PrivateType(null);

            act.Should().Throw<ArgumentNullException>().WithParameterName("type");
        }

        [TestMethod]
        public void PrivateType_Constructor_FromAssemblyAndTypeName_LoadsTheType()
        {
            var privateType = new PrivateType(TestAssemblyName, typeof(PrivateGadget).FullName);

            privateType.ReferencedType.Should().Be(typeof(PrivateGadget));
        }

        [TestMethod]
        public void PrivateType_Constructor_FromAssemblyAndTypeName_WithAnUnknownType_Throws()
        {
            Action act = () => _ = new PrivateType(TestAssemblyName, "No.Such.Type");

            act.Should().Throw<TypeLoadException>();
        }

        [TestMethod]
        public void PrivateType_Constructor_FromAssemblyAndTypeName_WithAnUnknownAssembly_Throws()
        {
            Action act = () => _ = new PrivateType("No.Such.Assembly", typeof(PrivateGadget).FullName);

            act.Should().Throw<FileNotFoundException>();
        }

        #endregion

        #region InvokeStatic, selected by arguments

        [TestMethod]
        public void PrivateType_InvokeStatic_ByArguments_CallsThePrivateMethod()
        {
            _privateType.InvokeStatic("Sum", 2, 3).Should().Be(5);
            _privateType.InvokeStatic("Pick", 4).Should().Be("int:4");
            _privateType.InvokeStatic("Pick", "four").Should().Be("string:four");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByArguments_ReachesAnInheritedStaticMethod()
        {
            _privateType.InvokeStatic("BaseName").Should().Be("base");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByArguments_UnwrapsWhatTheMethodThrows()
        {
            Action act = () => _privateType.InvokeStatic("Fail");

            act.Should().Throw<InvalidOperationException>().WithMessage("method failed");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByArguments_WithAnUnknownMethod_Throws()
        {
            Action act = () => _privateType.InvokeStatic("Missing", 1);

            act.Should().Throw<MissingMethodException>();
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByArguments_WithACulture_CallsThePrivateMethod()
        {
            _privateType.InvokeStatic("Sum", [2, 3], CultureInfo.GetCultureInfo("fr-FR")).Should().Be(5);
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByArguments_WithBindingFlags_CallsThePrivateMethod()
        {
            _privateType.InvokeStatic("Sum", StaticMembers, 2, 3).Should().Be(5);
            _privateType.InvokeStatic("Sum", StaticMembers, [2, 3], CultureInfo.InvariantCulture).Should().Be(5);
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByArguments_AddsNonPublicToTheBindingFlags()
        {
            _privateType.InvokeStatic("Sum", BindingFlags.Public, 2, 3).Should().Be(5);
        }

        #endregion

        #region InvokeStatic, selected by parameter types

        [TestMethod]
        public void PrivateType_InvokeStatic_ByParameterTypes_PicksTheOverload()
        {
            _privateType.InvokeStatic("Pick", [typeof(int)], [4]).Should().Be("int:4");
            _privateType.InvokeStatic("Pick", [typeof(string)], ["four"]).Should().Be("string:four");
            _privateType.InvokeStatic("Pick", [typeof(string)], ["four"], CultureInfo.InvariantCulture).Should().Be("string:four");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByParameterTypes_WithBindingFlags_PicksTheOverload()
        {
            _privateType.InvokeStatic("Pick", StaticMembers, [typeof(string)], ["four"]).Should().Be("string:four");
            _privateType.InvokeStatic("Pick", StaticMembers, [typeof(int)], [4], CultureInfo.InvariantCulture).Should().Be("int:4");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByParameterTypes_ReachesAnInheritedStaticMethod()
        {
            _privateType.InvokeStatic("BaseName", Type.EmptyTypes, null).Should().Be("base");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByParameterTypes_UnwrapsWhatTheMethodThrows()
        {
            Action act = () => _privateType.InvokeStatic("Fail", Type.EmptyTypes, null);

            act.Should().Throw<InvalidOperationException>().WithMessage("method failed");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_ByParameterTypes_WithAnUnknownMethod_Throws()
        {
            Action act = () => _privateType.InvokeStatic("Pick", [typeof(double)], [4d]);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Pick) could not be found.*");
        }

        /// <summary>
        /// With <see cref="BindingFlags.DoNotWrapExceptions"/>, reflection throws what the method throws as it is, and an
        /// invocation exception without an inner exception is passed on unchanged.
        /// </summary>
        [TestMethod]
        public void PrivateType_InvokeStatic_WithDoNotWrapExceptions_PassesOnWhatTheMethodThrows()
        {
            var flags = StaticMembers | BindingFlags.DoNotWrapExceptions;
            Action byArguments = () => _privateType.InvokeStatic("Fail", flags);
            Action byParameterTypes = () => _privateType.InvokeStatic("Fail", flags, Type.EmptyTypes, null);
            Action bareByArguments = () => _privateType.InvokeStatic("FailBare", flags);
            Action bareByParameterTypes = () => _privateType.InvokeStatic("FailBare", flags, Type.EmptyTypes, null);

            byArguments.Should().Throw<InvalidOperationException>().WithMessage("method failed");
            byParameterTypes.Should().Throw<InvalidOperationException>().WithMessage("method failed");
            bareByArguments.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeNull();
            bareByParameterTypes.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeNull();
        }

        #endregion

        #region InvokeStatic, generic methods

        [TestMethod]
        public void PrivateType_InvokeStatic_Generic_WithoutAGenericParameter_ConstructsAndCallsIt()
        {
            _privateType.InvokeStatic("Typed", [typeof(int)], [3], [typeof(string)]).Should().Be("String:3");
            _privateType.InvokeStatic("Typed", StaticMembers, [typeof(int)], [3], CultureInfo.InvariantCulture, [typeof(Version)]).Should().Be("Version:3");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_Generic_WithAGenericParameter_ConstructsAndCallsIt()
        {
            _privateType.InvokeStatic("Identity", [typeof(int)], [5], [typeof(int)]).Should().Be(5);
            _privateType.InvokeStatic("Identity", [typeof(string)], ["five"], [typeof(string)]).Should().Be("five");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_Generic_WithAnUnknownMethod_Throws()
        {
            Action missing = () => _privateType.InvokeStatic("Missing", [typeof(int)], [5], [typeof(int)]);
            Action withoutTypeArguments = () => _privateType.InvokeStatic("Identity", [typeof(int)], [5]);

            missing.Should().Throw<ArgumentException>().WithMessage("The member specified (Missing) could not be found.*");
            withoutTypeArguments.Should().Throw<ArgumentException>().WithMessage("The member specified (Identity) could not be found.*");
        }

        [TestMethod]
        public void PrivateType_InvokeStatic_Generic_WithoutTypeArguments_Throws()
        {
            Action act = () => _privateType.InvokeStatic("Typed", [typeof(int)], [3]);

            act.Should().Throw<ArgumentNullException>();
        }

        #endregion

        #region Array elements

        [TestMethod]
        public void PrivateType_GetStaticArrayElement_ReadsAnArrayFieldOrProperty()
        {
            _privateType.GetStaticArrayElement("_slots", 1).Should().Be(20);
            _privateType.GetStaticArrayElement("Slots", 2).Should().Be(30);
            _privateType.GetStaticArrayElement("_matrix", 1, 0).Should().Be(3);
            _privateType.GetStaticArrayElement("_slots", StaticMembers, 0).Should().Be(10);
        }

        [TestMethod]
        public void PrivateType_SetStaticArrayElement_WritesAnArrayFieldOrProperty()
        {
            _privateType.SetStaticArrayElement("_slots", 99, 1);
            _privateType.SetStaticArrayElement("Slots", 77, 0);
            _privateType.SetStaticArrayElement("_matrix", StaticMembers, (object)8, 1, 1);

            PrivateGadget.State.Should().Be("3|gadget|77,99,30|8|gadgets");
        }

        #endregion

        #region Fields

        [TestMethod]
        public void PrivateType_GetStaticField_ReadsAPrivateStaticField()
        {
            _privateType.GetStaticField("_label").Should().Be("gadget");
            _privateType.GetStaticField("_total", StaticMembers).Should().Be(3);
        }

        [TestMethod]
        public void PrivateType_GetStaticField_ReadsAnInheritedStaticField()
        {
            _privateType.GetStaticField("_family").Should().Be("gadgets");
        }

        [TestMethod]
        public void PrivateType_SetStaticField_WritesAPrivateStaticField()
        {
            _privateType.SetStaticField("_total", 4);
            _privateType.SetStaticField("_label", StaticMembers, "renamed");

            PrivateGadget.State.Should().StartWith("4|renamed|");
        }

        [TestMethod]
        public void PrivateType_GetStaticField_WithAnUnknownField_Throws()
        {
            Action missing = () => _privateType.GetStaticField("_missing");
            Action property = () => _privateType.GetStaticField("Total");

            missing.Should().Throw<MissingFieldException>();
            property.Should().Throw<MissingFieldException>();
        }

        [TestMethod]
        public void PrivateType_GetStaticFieldOrProperty_ReadsEither()
        {
            _privateType.GetStaticFieldOrProperty("_total").Should().Be(3);
            _privateType.GetStaticFieldOrProperty("Total").Should().Be(3);
            _privateType.GetStaticFieldOrProperty("Total", StaticMembers).Should().Be(3);
        }

        [TestMethod]
        public void PrivateType_SetStaticFieldOrProperty_WritesEither()
        {
            _privateType.SetStaticFieldOrProperty("Total", 4);
            _privateType.SetStaticFieldOrProperty("_label", StaticMembers, "renamed");

            PrivateGadget.State.Should().StartWith("4|renamed|");
        }

        #endregion

        #region Properties

        [TestMethod]
        public void PrivateType_GetStaticProperty_ReadsAPrivateStaticProperty()
        {
            _privateType.GetStaticProperty("Total").Should().Be(3);
            _privateType.GetStaticProperty("Total", StaticMembers).Should().Be(3);
            _privateType.GetStaticProperty("Total", StaticMembers, (Type[])null, null).Should().Be(3);
        }

        [TestMethod]
        public void PrivateType_GetStaticProperty_ByParameterTypes_ReadsTheProperty()
        {
            _privateType.GetStaticProperty("Total", StaticMembers, Type.EmptyTypes, null).Should().Be(3);
        }

        [TestMethod]
        public void PrivateType_GetStaticProperty_ByParameterTypes_WithAnUnknownProperty_Throws()
        {
            Action act = () => _privateType.GetStaticProperty("Missing", StaticMembers, Type.EmptyTypes, null);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Missing) could not be found.*");
        }

        /// <summary>
        /// Every search adds the flags that find public and non-public static members, so no flags are needed to find a property.
        /// </summary>
        [TestMethod]
        public void PrivateType_GetStaticProperty_ByParameterTypes_WithoutVisibilityFlags_ReadsTheProperty()
        {
            _privateType.GetStaticProperty("Total", BindingFlags.Default, Type.EmptyTypes, null).Should().Be(3);
        }

        [TestMethod]
        public void PrivateType_GetStaticProperty_ByArguments_UnwrapsWhatTheGetterThrows()
        {
            Action act = () => _privateType.GetStaticProperty("Broken");

            act.Should().Throw<InvalidOperationException>().WithMessage("getter failed");
        }

        [TestMethod]
        public void PrivateType_GetStaticProperty_ByParameterTypes_UnwrapsWhatTheGetterThrows()
        {
            Action act = () => _privateType.GetStaticProperty("Broken", StaticMembers, Type.EmptyTypes, null);

            act.Should().Throw<InvalidOperationException>().WithMessage("getter failed");
        }

        [TestMethod]
        public void PrivateType_SetStaticProperty_WritesAPrivateStaticProperty()
        {
            _privateType.SetStaticProperty("Total", 4);
            PrivateGadget.State.Should().StartWith("4|");

            _privateType.SetStaticProperty("Total", StaticMembers, 5);
            PrivateGadget.State.Should().StartWith("5|");

            _privateType.SetStaticProperty("Total", StaticMembers, 6, (Type[])null, null);
            PrivateGadget.State.Should().StartWith("6|");

            _privateType.SetStaticProperty("Total", 7, (Type[])null, null);
            PrivateGadget.State.Should().StartWith("7|");
        }

        [TestMethod]
        public void PrivateType_SetStaticProperty_ByParameterTypes_WritesTheProperty()
        {
            _privateType.SetStaticProperty("Total", StaticMembers, 4, Type.EmptyTypes, null);

            PrivateGadget.State.Should().StartWith("4|");
        }

        [TestMethod]
        public void PrivateType_SetStaticProperty_ByParameterTypes_WithoutBindingFlags_WritesTheProperty()
        {
            _privateType.SetStaticProperty("Total", 4, Type.EmptyTypes, null);

            PrivateGadget.State.Should().StartWith("4|");
        }

        [TestMethod]
        public void PrivateType_SetStaticProperty_ByParameterTypes_WithAnUnknownProperty_Throws()
        {
            Action act = () => _privateType.SetStaticProperty("Missing", 4, Type.EmptyTypes, null);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Missing) could not be found.*");
        }

        [TestMethod]
        public void PrivateType_SetStaticProperty_ByArguments_UnwrapsWhatTheSetterThrows()
        {
            Action act = () => _privateType.SetStaticProperty("Broken", 1);

            act.Should().Throw<InvalidOperationException>().WithMessage("setter failed");
        }

        [TestMethod]
        public void PrivateType_SetStaticProperty_ByParameterTypes_UnwrapsWhatTheSetterThrows()
        {
            Action act = () => _privateType.SetStaticProperty("Broken", StaticMembers, 1, Type.EmptyTypes, null);

            act.Should().Throw<InvalidOperationException>().WithMessage("setter failed");
        }

        #endregion

    }

}

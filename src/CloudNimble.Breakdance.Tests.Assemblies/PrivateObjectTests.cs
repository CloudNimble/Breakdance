using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Globalization;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Pins what <see cref="PrivateObject"/> does for every public member, including the behavior it inherited from MSTest that
    /// a caller might not expect.
    /// </summary>
    [TestClass]
    public class PrivateObjectTests
    {

        #region Fields

        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private const string StartingState = "0|widget|10,20,30|4|7";

        private static readonly string TestAssemblyName = typeof(PrivateWidget).Assembly.GetName().Name;

        private PrivateObject _privateObject;

        private PrivateWidget _widget;

        #endregion

        #region Public Methods

        /// <summary>
        /// Creates a widget through its private parameterless constructor and wraps it.
        /// </summary>
        [TestInitialize]
        public void Setup()
        {
            _privateObject = new PrivateObject(typeof(PrivateWidget));
            _widget = (PrivateWidget)_privateObject.Target;
        }

        #endregion

        #region Constructors

        [TestMethod]
        public void PrivateObject_Constructor_FromType_UsesThePrivateParameterlessConstructor()
        {
            _widget.State.Should().Be(StartingState);
            _privateObject.RealType.Should().Be(typeof(PrivateWidget));
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromTypeAndArguments_PicksTheConstructorByItsArguments()
        {
            ((PrivateWidget)new PrivateObject(typeof(PrivateWidget), 4).Target).State.Should().StartWith("4|widget|");
            ((PrivateWidget)new PrivateObject(typeof(PrivateWidget), new object[] { "named" }).Target).State.Should().StartWith("0|named|");
            ((PrivateWidget)new PrivateObject(typeof(PrivateWidget), 4, "named").Target).State.Should().StartWith("4|named|");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromTypeAndArguments_UnwrapsAConstructorFailure()
        {
            Action act = () => _ = new PrivateObject(typeof(PrivateWidget), true);

            act.Should().Throw<InvalidOperationException>().WithMessage("constructor failed: True");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromTypeAndParameterTypes_PicksTheConstructorByItsParameterTypes()
        {
            var privateObject = new PrivateObject(typeof(PrivateWidget), [typeof(int), typeof(string)], [4, "named"]);

            ((PrivateWidget)privateObject.Target).State.Should().StartWith("4|named|");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromTypeAndParameterTypes_WithoutAMatchingConstructor_Throws()
        {
            Action act = () => _ = new PrivateObject(typeof(PrivateWidget), [typeof(double)], [4d]);

            act.Should().Throw<ArgumentException>().WithMessage("The constructor with the specified signature could not be found.*");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromTypeAndParameterTypes_UnwrapsAConstructorFailure()
        {
            Action act = () => _ = new PrivateObject(typeof(PrivateWidget), [typeof(bool)], [true]);

            act.Should().Throw<InvalidOperationException>().WithMessage("constructor failed: True");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromNullType_Throws()
        {
            Action act = () => _ = new PrivateObject((Type)null, [typeof(int)], [4]);

            act.Should().Throw<ArgumentNullException>().WithParameterName("type");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromAssemblyAndTypeName_CreatesTheType()
        {
            var byArguments = new PrivateObject(TestAssemblyName, typeof(PrivateWidget).FullName, 4);
            var byParameterTypes = new PrivateObject(TestAssemblyName, typeof(PrivateWidget).FullName, [typeof(string)], ["named"]);

            ((PrivateWidget)byArguments.Target).State.Should().StartWith("4|widget|");
            ((PrivateWidget)byParameterTypes.Target).State.Should().StartWith("0|named|");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromAssemblyAndTypeName_WithAnUnknownType_ThrowsForANullType()
        {
            Action act = () => _ = new PrivateObject(TestAssemblyName, "No.Such.Type", 4);

            act.Should().Throw<ArgumentNullException>().WithParameterName("type");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromObject_WrapsIt()
        {
            var privateObject = new PrivateObject(_widget);

            privateObject.Target.Should().BeSameAs(_widget);
            privateObject.RealType.Should().Be(typeof(PrivateWidget));
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromNullObject_Throws()
        {
            Action act = () => _ = new PrivateObject((object)null);

            act.Should().Throw<ArgumentNullException>().WithParameterName("obj");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromObjectAndPrivateType_ReachesThatTypesPrivateMembers()
        {
            var privateObject = new PrivateObject(_widget, new PrivateType(typeof(PrivateWidgetBase)));

            privateObject.Target.Should().BeSameAs(_widget);
            privateObject.RealType.Should().Be(typeof(PrivateWidgetBase));
            privateObject.GetField("_baseCount").Should().Be(5);
            privateObject.Invoke("BaseOnly").Should().Be(6);
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromObjectAndNullPrivateType_Throws()
        {
            Action act = () => _ = new PrivateObject(_widget, (PrivateType)null);

            act.Should().Throw<ArgumentNullException>().WithParameterName("type");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromMemberPath_FollowsFieldsAndProperties()
        {
            new PrivateObject(_widget, "_part").Target.Should().BeOfType<PrivateWidgetPart>();
            new PrivateObject(_widget, "_part._size").Target.Should().Be(7);
            new PrivateObject(_widget, "Part.Label").Target.Should().Be("part");
            new PrivateObject(_widget, "Part.Label").RealType.Should().Be(typeof(string));
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromMemberPath_StartsFromAPrivateObject()
        {
            var privateObject = new PrivateObject(_privateObject, "_part._size");

            privateObject.Target.Should().Be(7);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("_part.")]
        [DataRow("._part")]
        [DataRow("_part..Label")]
        [DataRow("_part. Label")]
        [DataRow("_part.\tLabel")]
        [DataRow("_part.\nLabel")]
        public void PrivateObject_Constructor_FromMemberPath_WithInvalidSyntax_Throws(string memberToAccess)
        {
            Action act = () => _ = new PrivateObject(_widget, memberToAccess);

            act.Should().Throw<ArgumentException>().WithMessage("Access string has invalid syntax.");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromNullMemberPath_Throws()
        {
            Action act = () => _ = new PrivateObject(_widget, (string)null);

            act.Should().Throw<ArgumentNullException>().WithParameterName("memberToAccess");
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromMemberPath_WithAnUnknownMember_Throws()
        {
            Action act = () => _ = new PrivateObject(_widget, "_part._missing");

            act.Should().Throw<MissingMemberException>();
        }

        [TestMethod]
        public void PrivateObject_Constructor_FromMemberPath_ThroughANullValue_Throws()
        {
            Action endsInNull = () => _ = new PrivateObject(_widget, "Spare");
            Action passesThroughNull = () => _ = new PrivateObject(_widget, "Spare._size");

            endsInNull.Should().Throw<ArgumentNullException>().WithParameterName("obj");
            passesThroughNull.Should().Throw<ArgumentNullException>().WithParameterName("obj");
        }

        #endregion

        #region Target, RealType, Equals, GetHashCode

        /// <summary>
        /// The constructor that takes a <see cref="PrivateType"/> accepts a null object, and the wrapper then has nothing to
        /// compare or hash.
        /// </summary>
        [TestMethod]
        public void PrivateObject_EqualsAndGetHashCode_WithANullTarget_ThrowNullReference()
        {
            var empty = new PrivateObject((object)null, new PrivateType(typeof(PrivateWidget)));
            Action hash = () => empty.GetHashCode();
            Action equals = () => empty.Equals(new PrivateObject(_widget));

            empty.Target.Should().BeNull();
            empty.Equals(empty).Should().BeTrue("it is the same instance");
            empty.Equals(_widget).Should().BeFalse("the other object is not a PrivateObject");
            hash.Should().Throw<NullReferenceException>();
            equals.Should().Throw<NullReferenceException>();
        }

        [TestMethod]
        public void PrivateObject_Target_Set_ChangesTheTargetAndItsType()
        {
            var part = new PrivateWidgetPart();

            _privateObject.Target = part;

            _privateObject.Target.Should().BeSameAs(part);
            _privateObject.RealType.Should().Be(typeof(PrivateWidgetPart));
            _privateObject.GetField("_size").Should().Be(7);
        }

        [TestMethod]
        public void PrivateObject_Target_SetNull_Throws()
        {
            Action act = () => _privateObject.Target = null;

            act.Should().Throw<ArgumentNullException>().WithParameterName("value");
        }

        [TestMethod]
        public void PrivateObject_GetHashCode_IsTheTargets()
        {
            _privateObject.GetHashCode().Should().Be(_widget.GetHashCode());
        }

        [TestMethod]
        public void PrivateObject_Equals_ComparesTheTargetsOfExactPrivateObjects()
        {
            _privateObject.Equals(_privateObject).Should().BeTrue("it is the same instance");
            _privateObject.Equals(new PrivateObject(_widget)).Should().BeTrue("both wrap the same object");
            new PrivateObject("text").Equals(new PrivateObject(string.Concat("te", "xt"))).Should().BeTrue("the wrapped objects are equal");
            _privateObject.Equals(new PrivateObject(new PrivateWidgetPart())).Should().BeFalse("the wrapped objects differ");
            _privateObject.Equals(_widget).Should().BeFalse("the other object is not a PrivateObject");
            _privateObject.Equals(null).Should().BeFalse();
            _privateObject.Equals(new PrivateObjectSubclass(_widget)).Should().BeFalse("only the exact PrivateObject type is compared");
        }

        #endregion

        #region Invoke, selected by arguments

        [TestMethod]
        public void PrivateObject_Invoke_ByArguments_CallsThePrivateMethod()
        {
            _privateObject.Invoke("Add", 2, 3).Should().Be(5);
            _privateObject.Invoke("Pick", 4).Should().Be("int:4");
            _privateObject.Invoke("Pick", "four").Should().Be("string:four");
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByArguments_ReturnsNullForAVoidMethod()
        {
            _privateObject.SetField("_count", 9);

            _privateObject.Invoke("Reset").Should().BeNull();

            _widget.State.Should().StartWith("0|reset|");
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByArguments_UnwrapsWhatTheMethodThrows()
        {
            Action act = () => _privateObject.Invoke("Fail");

            act.Should().Throw<InvalidOperationException>().WithMessage("method failed");
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByArguments_WithAnUnknownMethod_Throws()
        {
            Action act = () => _privateObject.Invoke("Missing", 1);

            act.Should().Throw<MissingMethodException>();
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByArguments_DoesNotReachAPrivateMethodOfTheBaseType()
        {
            Action act = () => _privateObject.Invoke("BaseOnly");

            act.Should().Throw<MissingMethodException>();
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByArguments_WithACulture_CallsThePrivateMethod()
        {
            _privateObject.Invoke("Add", [2, 3], CultureInfo.GetCultureInfo("fr-FR")).Should().Be(5);
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByArguments_WithBindingFlags_CallsThePrivateMethod()
        {
            _privateObject.Invoke("Add", InstanceMembers, 2, 3).Should().Be(5);
            _privateObject.Invoke("Add", InstanceMembers, [2, 3], CultureInfo.InvariantCulture).Should().Be(5);
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByArguments_WithOnlyPublicBindingFlags_DoesNotFindAPrivateMethod()
        {
            Action act = () => _privateObject.Invoke("Add", BindingFlags.Instance | BindingFlags.Public, 2, 3);

            act.Should().Throw<MissingMethodException>();
        }

        #endregion

        #region Invoke, selected by parameter types

        [TestMethod]
        public void PrivateObject_Invoke_ByParameterTypes_PicksTheOverload()
        {
            _privateObject.Invoke("Pick", [typeof(int)], [4]).Should().Be("int:4");
            _privateObject.Invoke("Pick", [typeof(string)], ["four"]).Should().Be("string:four");
            _privateObject.Invoke("Pick", [typeof(string)], ["four"], CultureInfo.InvariantCulture).Should().Be("string:four");
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByParameterTypes_WithBindingFlags_PicksTheOverload()
        {
            _privateObject.Invoke("Pick", InstanceMembers, [typeof(string)], ["four"]).Should().Be("string:four");
            _privateObject.Invoke("Pick", InstanceMembers, [typeof(int)], [4], CultureInfo.InvariantCulture).Should().Be("int:4");
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByParameterTypes_AddsNonPublicToTheBindingFlags()
        {
            _privateObject.Invoke("Pick", BindingFlags.Public, [typeof(int)], [4]).Should().Be("int:4");
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByParameterTypes_UnwrapsWhatTheMethodThrows()
        {
            Action act = () => _privateObject.Invoke("Fail", Type.EmptyTypes, null);

            act.Should().Throw<InvalidOperationException>().WithMessage("method failed");
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByParameterTypes_WithAnUnknownMethod_Throws()
        {
            Action act = () => _privateObject.Invoke("Pick", [typeof(double)], [4d]);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Pick) could not be found.*");
        }

        [TestMethod]
        public void PrivateObject_Invoke_ByParameterTypes_DoesNotReachAPrivateMethodOfTheBaseType()
        {
            Action act = () => _privateObject.Invoke("BaseOnly", Type.EmptyTypes, null);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (BaseOnly) could not be found.*");
        }

        /// <summary>
        /// With <see cref="BindingFlags.DoNotWrapExceptions"/>, reflection throws what the method throws as it is, and an
        /// invocation exception without an inner exception is passed on unchanged.
        /// </summary>
        [TestMethod]
        public void PrivateObject_Invoke_WithDoNotWrapExceptions_PassesOnWhatTheMethodThrows()
        {
            var flags = InstanceMembers | BindingFlags.DoNotWrapExceptions;
            Action byArguments = () => _privateObject.Invoke("Fail", flags);
            Action byParameterTypes = () => _privateObject.Invoke("Fail", flags, Type.EmptyTypes, null);
            Action bareByArguments = () => _privateObject.Invoke("FailBare", flags);
            Action bareByParameterTypes = () => _privateObject.Invoke("FailBare", flags, Type.EmptyTypes, null);

            byArguments.Should().Throw<InvalidOperationException>().WithMessage("method failed");
            byParameterTypes.Should().Throw<InvalidOperationException>().WithMessage("method failed");
            bareByArguments.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeNull();
            bareByParameterTypes.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeNull();
        }

        [TestMethod]
        public void PrivateObject_Invoke_UnwrapsAnInvocationExceptionTheMethodThrows()
        {
            Action act = () => _privateObject.Invoke("FailBare");

            act.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeNull("the method's own exception is what comes out");
        }

        #endregion

        #region Invoke, generic methods

        /// <summary>
        /// The generic methods are listed for the type wrapped at the time, so setting <see cref="PrivateObject.Target"/> lists
        /// them again for the new object's type.
        /// </summary>
        [TestMethod]
        public void PrivateObject_Invoke_Generic_AfterTheTargetChanges_SearchesTheNewTargetsType()
        {
            _privateObject.Invoke("Identity", [typeof(int)], [5], [typeof(int)]).Should().Be(5);

            _privateObject.Target = new PrivateWidgetPart();
            Action onAPart = () => _privateObject.Invoke("Identity", [typeof(int)], [5], [typeof(int)]);
            onAPart.Should().Throw<ArgumentException>().WithMessage("The member specified (Identity) could not be found.*");

            _privateObject.Target = _widget;
            _privateObject.Invoke("Identity", [typeof(int)], [6], [typeof(int)]).Should().Be(6);
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithAGenericParameter_ConstructsAndCallsIt()
        {
            _privateObject.Invoke("Identity", [typeof(int)], [5], [typeof(int)]).Should().Be(5);
            _privateObject.Invoke("Identity", [typeof(string)], ["five"], [typeof(string)]).Should().Be("five");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithoutAGenericParameter_ConstructsAndCallsIt()
        {
            _privateObject.Invoke("Typed", [typeof(int)], [3], [typeof(string)]).Should().Be("String:3");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithoutParameters_CallsTheMostDerivedMethod()
        {
            _privateObject.Invoke("Make", Type.EmptyTypes, null, [typeof(int)]).Should().Be("derived:Int32");
        }

        /// <summary>
        /// <see cref="BindingFlags.DeclaredOnly"/> hides the inherited method from reflection, so the search of the type's generic
        /// methods, which ignores that flag, is what finds it.
        /// </summary>
        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithoutParameters_FindsAnInheritedMethodThatDeclaredOnlyHides()
        {
            var flags = InstanceMembers | BindingFlags.DeclaredOnly;

            _privateObject.Invoke("Tag", flags, Type.EmptyTypes, null, CultureInfo.InvariantCulture, [typeof(int)]).Should().Be("tag:Int32");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithoutTypeArguments_OnAMethodWithoutAGenericParameter_Throws()
        {
            Action act = () => _privateObject.Invoke("Typed", [typeof(int)], [3]);

            act.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_PicksTheOverloadByParameterCountAndArrayRank()
        {
            _privateObject.Invoke("Describe", [typeof(int)], [5], [typeof(int)]).Should().Be("one:5");
            _privateObject.Invoke("Describe", [typeof(int[])], [new[] { 5, 6 }], [typeof(int)]).Should().Be("array:2");
            _privateObject.Invoke("Describe", [typeof(int), typeof(string)], [5, "x"], [typeof(int)]).Should().Be("two:5x");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_PicksTheMostSpecificOverload()
        {
            _privateObject.Invoke("Shape", [typeof(int), typeof(string)], [1, "s"], [typeof(int)]).Should().Be("string:1:s");
            _privateObject.Invoke("Shape", [typeof(int), typeof(Version)], [1, new Version(2, 0)], [typeof(int)]).Should().Be("object:1:2.0");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithOverloadsThatMatchEquallyWell_ThrowsAmbiguousMatch()
        {
            Action act = () => _privateObject.Invoke("Clash", [typeof(int), typeof(int)], [1, 2], [typeof(int)]);

            act.Should().Throw<AmbiguousMatchException>();
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithExactBinding_MatchesParameterTypesExactly()
        {
            var flags = InstanceMembers | BindingFlags.ExactBinding;

            _privateObject.Invoke("Exact", flags, [typeof(int), typeof(string)], [1, "s"], CultureInfo.InvariantCulture, [typeof(int)])
                .Should().Be("string:1:s");
            _privateObject.Invoke("Exact", flags, [typeof(int), typeof(int)], [1, 2], CultureInfo.InvariantCulture, [typeof(int)])
                .Should().Be("int:1:2");
            _privateObject.Invoke("Describe", flags, [typeof(int[])], [new[] { 5, 6 }], CultureInfo.InvariantCulture, [typeof(int)])
                .Should().Be("array:2");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithExactBinding_AndNoExactMatch_Throws()
        {
            var flags = InstanceMembers | BindingFlags.ExactBinding;

            Action act = () => _privateObject.Invoke("Exact", flags, [typeof(int), typeof(double)], [1, 2d], CultureInfo.InvariantCulture, [typeof(int)]);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Exact) could not be found.*");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithAnUnknownMethod_Throws()
        {
            Action act = () => _privateObject.Invoke("Missing", [typeof(int)], [1], [typeof(int)]);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Missing) could not be found.*");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithTheWrongNumberOfParameters_Throws()
        {
            Action noParameters = () => _privateObject.Invoke("Identity", Type.EmptyTypes, null, [typeof(int)]);
            Action tooMany = () => _privateObject.Invoke("Identity", [typeof(int), typeof(int)], [1, 2], [typeof(int)]);

            noParameters.Should().Throw<ArgumentException>().WithMessage("The member specified (Identity) could not be found.*");
            tooMany.Should().Throw<ArgumentException>().WithMessage("The member specified (Identity) could not be found.*");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithTheWrongNumberOfTypeArguments_Throws()
        {
            Action act = () => _privateObject.Invoke("Identity", [typeof(int)], [1], [typeof(int), typeof(int)]);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Identity) could not be found.*");
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithoutTypeArguments_DoesNotFindAMethodWithAGenericParameter()
        {
            Action act = () => _privateObject.Invoke("Identity", [typeof(int)], [1]);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Identity) could not be found.*");
        }

        /// <summary>
        /// The type arguments are used only together with parameter types. Without them the method is searched for by its
        /// arguments, and that search does not find a method whose parameter is a type parameter.
        /// </summary>
        [TestMethod]
        public void PrivateObject_Invoke_Generic_WithoutParameterTypes_IgnoresTheTypeArguments()
        {
            Action act = () => _privateObject.Invoke("Identity", InstanceMembers, null, [5], CultureInfo.InvariantCulture, [typeof(int)]);

            act.Should().Throw<MissingMethodException>();
        }

        [TestMethod]
        public void PrivateObject_Invoke_Generic_UnwrapsWhatTheMethodThrows()
        {
            Action act = () => _privateObject.Invoke("FailGeneric", [typeof(int)], [1], [typeof(int)]);

            act.Should().Throw<InvalidOperationException>().WithMessage("generic method failed: 1");
        }

        #endregion

        #region Array elements

        [TestMethod]
        public void PrivateObject_GetArrayElement_ReadsAnArrayField()
        {
            _privateObject.GetArrayElement("_numbers", 1).Should().Be(20);
            _privateObject.GetArrayElement("_grid", 1, 0).Should().Be(3);
            _privateObject.GetArrayElement("_numbers", InstanceMembers, 2).Should().Be(30);
        }

        [TestMethod]
        public void PrivateObject_SetArrayElement_WritesAnArrayField()
        {
            _privateObject.SetArrayElement("_numbers", 99, 1);
            _privateObject.SetArrayElement("_grid", InstanceMembers, (object)8, 1, 1);

            _widget.State.Should().Be("0|widget|10,99,30|8|7");
        }

        [TestMethod]
        public void PrivateObject_ArrayElements_ReadAndWriteAnArrayProperty()
        {
            _privateObject.GetArrayElement("Numbers", 1).Should().Be(20);

            _privateObject.SetArrayElement("Numbers", 99, 1);

            _widget.State.Should().Be("0|widget|10,99,30|4|7");
        }

        [TestMethod]
        public void PrivateObject_GetArrayElement_WithAnUnknownMember_Throws()
        {
            Action act = () => _privateObject.GetArrayElement("_missing", 1);

            act.Should().Throw<MissingMemberException>();
        }

        #endregion

        #region Fields

        [TestMethod]
        public void PrivateObject_GetField_ReadsAPrivateField()
        {
            _privateObject.GetField("_name").Should().Be("widget");
            _privateObject.GetField("_count", InstanceMembers).Should().Be(0);
        }

        [TestMethod]
        public void PrivateObject_SetField_WritesAPrivateField()
        {
            _privateObject.SetField("_count", 4);
            _privateObject.SetField("_name", InstanceMembers, "renamed");

            _widget.State.Should().StartWith("4|renamed|");
        }

        [TestMethod]
        public void PrivateObject_GetField_WithAnUnknownField_Throws()
        {
            Action missing = () => _privateObject.GetField("_missing");
            Action onBase = () => _privateObject.GetField("_baseCount");
            Action property = () => _privateObject.GetField("Count");

            missing.Should().Throw<MissingFieldException>();
            onBase.Should().Throw<MissingFieldException>("a private field of the base type is not a member of the derived type");
            property.Should().Throw<MissingFieldException>();
        }

        [TestMethod]
        public void PrivateObject_GetFieldOrProperty_ReadsEither()
        {
            _privateObject.SetField("_count", 4);

            _privateObject.GetFieldOrProperty("_count").Should().Be(4);
            _privateObject.GetFieldOrProperty("Count").Should().Be(4);
            _privateObject.GetFieldOrProperty("Count", InstanceMembers).Should().Be(4);
        }

        [TestMethod]
        public void PrivateObject_SetFieldOrProperty_WritesEither()
        {
            _privateObject.SetFieldOrProperty("Count", 4);
            _privateObject.SetFieldOrProperty("_name", InstanceMembers, "renamed");

            _widget.State.Should().StartWith("4|renamed|");
        }

        #endregion

        #region Properties

        [TestMethod]
        public void PrivateObject_GetProperty_ReadsAPrivateProperty()
        {
            _privateObject.SetField("_count", 4);

            _privateObject.GetProperty("Count").Should().Be(4);
            _privateObject.GetProperty("Count", InstanceMembers).Should().Be(4);
        }

        [TestMethod]
        public void PrivateObject_GetProperty_ReadsAnIndexerByItsArguments()
        {
            _privateObject.GetProperty("Item", 1).Should().Be(20);
            _privateObject.GetProperty("Item", "key").Should().Be("widget:key");
            _privateObject.GetProperty("Item", InstanceMembers, 2).Should().Be(30);
        }

        [TestMethod]
        public void PrivateObject_GetProperty_ReadsAnIndexerByItsParameterTypes()
        {
            _privateObject.GetProperty("Item", [typeof(int)], [1]).Should().Be(20);
            _privateObject.GetProperty("Item", InstanceMembers, [typeof(string)], ["key"]).Should().Be("widget:key");
        }

        [TestMethod]
        public void PrivateObject_GetProperty_ByParameterTypes_WithAnUnknownProperty_Throws()
        {
            Action act = () => _privateObject.GetProperty("Item", [typeof(double)], [1d]);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Item) could not be found.*");
        }

        [TestMethod]
        public void PrivateObject_GetProperty_ByArguments_UnwrapsWhatTheGetterThrows()
        {
            Action act = () => _privateObject.GetProperty("Broken");

            act.Should().Throw<InvalidOperationException>().WithMessage("getter failed");
        }

        [TestMethod]
        public void PrivateObject_GetProperty_ByParameterTypes_UnwrapsWhatTheGetterThrows()
        {
            Action act = () => _privateObject.GetProperty("Broken", Type.EmptyTypes, null);

            act.Should().Throw<InvalidOperationException>().WithMessage("getter failed");
        }

        [TestMethod]
        public void PrivateObject_SetProperty_WritesAPrivateProperty()
        {
            _privateObject.SetProperty("Count", 4);
            _widget.State.Should().StartWith("4|");

            _privateObject.SetProperty("Count", InstanceMembers, 5);
            _widget.State.Should().StartWith("5|");

            _privateObject.SetProperty("Count", InstanceMembers, 6, (Type[])null, null);
            _widget.State.Should().StartWith("6|");
        }

        [TestMethod]
        public void PrivateObject_SetProperty_WritesAnIndexerByItsParameterTypes()
        {
            _privateObject.SetProperty("Item", [typeof(int)], 99, [1]);
            _privateObject.SetProperty("Item", InstanceMembers, "renamed", [typeof(string)], ["key"]);

            _widget.State.Should().StartWith("0|renamed:key|10,99,30|");
        }

        [TestMethod]
        public void PrivateObject_SetProperty_WritesAnIndexerByItsArguments()
        {
            _privateObject.SetProperty("Item", 99, 2);
            _privateObject.SetProperty("Item", InstanceMembers, "renamed", "key");

            _widget.State.Should().StartWith("0|renamed:key|10,20,99|");
        }

        [TestMethod]
        public void PrivateObject_SetProperty_ByParameterTypes_WithAnUnknownProperty_Throws()
        {
            Action act = () => _privateObject.SetProperty("Item", [typeof(double)], 99, [1d]);

            act.Should().Throw<ArgumentException>().WithMessage("The member specified (Item) could not be found.*");
        }

        [TestMethod]
        public void PrivateObject_SetProperty_ByArguments_UnwrapsWhatTheSetterThrows()
        {
            Action act = () => _privateObject.SetProperty("Broken", 1);

            act.Should().Throw<InvalidOperationException>().WithMessage("setter failed");
        }

        [TestMethod]
        public void PrivateObject_SetProperty_ByParameterTypes_UnwrapsWhatTheSetterThrows()
        {
            Action act = () => _privateObject.SetProperty("Broken", Type.EmptyTypes, 1, null);

            act.Should().Throw<InvalidOperationException>().WithMessage("setter failed");
        }

        #endregion

    }

}

using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Pins how the internal <c>RuntimeTypeHelper</c> picks an overload. <see cref="PrivateObject"/> reaches only part of it, so
    /// these tests call it directly, through <see cref="PrivateType"/>.
    /// </summary>
    [TestClass]
    public class RuntimeTypeHelperTests
    {

        #region Fields

        private static readonly PrivateType Helper = new(typeof(PrivateObject).Assembly.GetType("CloudNimble.Breakdance.Assemblies.RuntimeTypeHelper", true));

        private static readonly Type[] SpecificParameterTypes =
        [
            typeof(ParameterInfo[]), typeof(int[]), typeof(Type), typeof(ParameterInfo[]), typeof(int[]), typeof(Type), typeof(Type[]), typeof(object[])
        ];

        private static readonly Type[] SpecificMethodParameterTypes =
        [
            typeof(MethodBase), typeof(int[]), typeof(Type), typeof(MethodBase), typeof(int[]), typeof(Type), typeof(Type[]), typeof(object[])
        ];

        #endregion

        #region CompareMethodSigAndName

        [TestMethod]
        public void RuntimeTypeHelper_CompareMethodSigAndName_ComparesParameterTypesInOrder()
        {
            CompareMethodSigAndName(Method("TakesInt"), BaseSame()).Should().BeTrue("both take one int");
            CompareMethodSigAndName(Method("TakesInt"), Method("TakesIntInt")).Should().BeFalse("the parameter counts differ");
            CompareMethodSigAndName(Method("TakesInt"), Method("TakesString")).Should().BeFalse("the parameter types differ");
            CompareMethodSigAndName(Method("TakesObjectString"), Method("TakesStringObject")).Should().BeFalse("the order differs");
        }

        #endregion

        #region GetHierarchyDepth

        [TestMethod]
        public void RuntimeTypeHelper_GetHierarchyDepth_CountsTheTypeAndItsBases()
        {
            GetHierarchyDepth(typeof(object)).Should().Be(1);
            GetHierarchyDepth(typeof(OverloadSamplesBase)).Should().Be(2);
            GetHierarchyDepth(typeof(OverloadSamples)).Should().Be(3);
        }

        #endregion

        #region FindMostDerivedNewSlotMeth

        [TestMethod]
        public void RuntimeTypeHelper_FindMostDerivedNewSlotMeth_ReturnsTheMethodOnTheMostDerivedType()
        {
            FindMostDerivedNewSlotMeth([BaseSame(), Method("Same")], 2).Should().BeSameAs(Method("Same"));
            FindMostDerivedNewSlotMeth([Method("Same"), BaseSame()], 2).Should().BeSameAs(Method("Same"));
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostDerivedNewSlotMeth_ConsidersOnlyTheFirstCandidates()
        {
            FindMostDerivedNewSlotMeth([BaseSame(), Method("Same")], 1).Should().BeSameAs(BaseSame());
            FindMostDerivedNewSlotMeth([BaseSame(), Method("Same")], 0).Should().BeNull();
            FindMostDerivedNewSlotMeth([], 0).Should().BeNull();
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostDerivedNewSlotMeth_WithTwoCandidatesAtTheSameDepth_ThrowsAmbiguousMatch()
        {
            Action act = () => FindMostDerivedNewSlotMeth([Method("Same"), Method("TakesInt")], 2);

            act.Should().Throw<AmbiguousMatchException>();
        }

        #endregion

        #region SelectMethod

        [TestMethod]
        public void RuntimeTypeHelper_SelectMethod_WithNullCandidates_Throws()
        {
            Action act = () => SelectMethod(null, [typeof(int)]);

            act.Should().Throw<ArgumentNullException>().WithParameterName("match");
        }

        [TestMethod]
        public void RuntimeTypeHelper_SelectMethod_WithoutAMatch_ReturnsNull()
        {
            SelectMethod([], [typeof(int)]).Should().BeNull("there are no candidates");
            SelectMethod([Method("TakesIntInt")], [typeof(int)]).Should().BeNull("the parameter count differs");
            SelectMethod([Method("TakesInt")], [typeof(string)]).Should().BeNull("an int parameter cannot take a string");
            SelectMethod([Method("Generic")], [typeof(int[])]).Should().BeNull("a generic parameter that is not an array does not take an array");
        }

        [TestMethod]
        public void RuntimeTypeHelper_SelectMethod_WithOneMatch_ReturnsIt()
        {
            SelectMethod([Method("TakesInt"), Method("TakesString")], [typeof(string)]).Should().BeSameAs(Method("TakesString"));
            SelectMethod([Method("TakesObject")], [typeof(string)]).Should().BeSameAs(Method("TakesObject"));
            SelectMethod([Method("TakesComparable")], [typeof(int)]).Should().BeSameAs(Method("TakesComparable"));
            SelectMethod([Method("Generic"), Method("GenericArray")], [typeof(int)]).Should().BeSameAs(Method("Generic"));
            SelectMethod([Method("Generic"), Method("GenericArray")], [typeof(int[])]).Should().BeSameAs(Method("GenericArray"));
            SelectMethod([Method("None")], Type.EmptyTypes).Should().BeSameAs(Method("None"));
        }

        [TestMethod]
        public void RuntimeTypeHelper_SelectMethod_WithSeveralMatches_ReturnsTheMostSpecific()
        {
            SelectMethod([Method("TakesObject"), Method("TakesString")], [typeof(string)]).Should().BeSameAs(Method("TakesString"));
            SelectMethod([Method("TakesString"), Method("TakesObject")], [typeof(string)]).Should().BeSameAs(Method("TakesString"));
            SelectMethod([BaseSame(), Method("Same")], [typeof(int)]).Should().BeSameAs(Method("Same"), "the same parameters on a more derived type win");
            SelectMethod([Method("Same"), BaseSame()], [typeof(int)]).Should().BeSameAs(Method("Same"));
        }

        [TestMethod]
        public void RuntimeTypeHelper_SelectMethod_WithMatchesThatAreEquallySpecific_ThrowsAmbiguousMatch()
        {
            Action act = () => SelectMethod([Method("TakesComparable"), Method("TakesFormattable")], [typeof(int)]);

            act.Should().Throw<AmbiguousMatchException>();
        }

        [TestMethod]
        public void RuntimeTypeHelper_SelectMethod_WithALaterMoreSpecificMatch_IsNotAmbiguous()
        {
            var selected = SelectMethod([Method("TakesComparable"), Method("TakesFormattable"), Method("TakesInt")], [typeof(int)]);

            selected.Should().BeSameAs(Method("TakesInt"));
        }

        #endregion

        #region FindMostSpecificMethod

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificMethod_PrefersTheMoreSpecificParameters()
        {
            FindMostSpecificMethod(Method("TakesString"), Method("TakesObject"), typeof(string)).Should().Be(1);
            FindMostSpecificMethod(Method("TakesObject"), Method("TakesString"), typeof(string)).Should().Be(2);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificMethod_WithTheSameParameters_PrefersTheMoreDerivedType()
        {
            FindMostSpecificMethod(Method("Same"), BaseSame(), typeof(int)).Should().Be(1);
            FindMostSpecificMethod(BaseSame(), Method("Same"), typeof(int)).Should().Be(2);
            FindMostSpecificMethod(Method("Same"), Method("TakesInt"), typeof(int)).Should().Be(0, "both are declared at the same depth");
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificMethod_WithDifferentParametersThatAreEquallySpecific_ReturnsZero()
        {
            FindMostSpecificMethod(Method("TakesComparable"), Method("TakesFormattable"), typeof(int)).Should().Be(0);
        }

        #endregion

        #region FindMostSpecific

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecific_TreatsAParamsArrayAsLessSpecific()
        {
            var withParams = Parameters("Params");
            var withoutParams = Parameters("TakesInt");

            FindMostSpecific(withParams, [0], typeof(int), withoutParams, [0], null, [typeof(int)], null).Should().Be(2);
            FindMostSpecific(withoutParams, [0], null, withParams, [0], typeof(int), [typeof(int)], null).Should().Be(1);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecific_WithTwoParamsArrays_ComparesTheirElementTypes()
        {
            var parameters = Parameters("Params");

            FindMostSpecific(parameters, [0], typeof(int), parameters, [0], typeof(long), [typeof(int)], null).Should().Be(1);
            FindMostSpecific(parameters, [0], typeof(long), parameters, [0], typeof(int), [typeof(int)], null).Should().Be(2);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecific_WithAParameterBeforeTheParamsArray_ComparesThatParameter()
        {
            var parameters = Parameters("IntThenParams");

            FindMostSpecific(parameters, [0], typeof(int), parameters, [0], typeof(long), [typeof(int)], null).Should().Be(0);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecific_ComparesEachArgument()
        {
            FindMostSpecific(Parameters("TakesString"), [0], null, Parameters("TakesObject"), [0], null, [typeof(string)], null).Should().Be(1);
            FindMostSpecific(Parameters("TakesObject"), [0], null, Parameters("TakesString"), [0], null, [typeof(string)], null).Should().Be(2);
            FindMostSpecific(Parameters("TakesComparable"), [0], null, Parameters("TakesFormattable"), [0], null, [typeof(int)], null)
                .Should().Be(0, "neither interface is more specific");
            FindMostSpecific(Parameters("TakesInt"), [0], null, Parameters("TakesInt"), [0], null, [typeof(int)], null)
                .Should().Be(0, "the parameters are the same");
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecific_WhenEachIsMoreSpecificForOneArgument_ReturnsZero()
        {
            FindMostSpecific(
                Parameters("TakesObjectString"), [0, 1], null, Parameters("TakesStringObject"), [0, 1], null, [typeof(string), typeof(string)], null)
                .Should().Be(0);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecific_SkipsGenericParameters()
        {
            FindMostSpecific(Parameters("Generic"), [0], null, Parameters("TakesInt"), [0], null, [typeof(int)], null).Should().Be(0);
            FindMostSpecific(Parameters("TakesInt"), [0], null, Parameters("Generic"), [0], null, [typeof(int)], null).Should().Be(0);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecific_SkipsMissingArguments()
        {
            FindMostSpecific(Parameters("TakesString"), [0], null, Parameters("TakesObject"), [0], null, [typeof(string)], [Type.Missing])
                .Should().Be(0);
            FindMostSpecific(Parameters("TakesString"), [0], null, Parameters("TakesObject"), [0], null, [typeof(string)], ["text"])
                .Should().Be(1);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecific_WithTheSameLeadingParameters_PrefersTheListAsLongAsTheArguments()
        {
            var one = Parameters("TakesInt");
            var two = Parameters("TakesIntInt");

            FindMostSpecific(one, [0], null, two, [0], null, [typeof(int)], [5]).Should().Be(1);
            FindMostSpecific(two, [0], null, one, [0], null, [typeof(int)], [5]).Should().Be(2);
            FindMostSpecific(one, [0], null, two, [0], null, [typeof(int)], [5, 6, 7]).Should().Be(0, "neither list is as long as the arguments");
            FindMostSpecific(one, [0], null, two, [0], null, [typeof(int)], null).Should().Be(0, "there are no arguments to count");
        }

        #endregion

        #region FindMostSpecificType

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificType_PrefersTheArgumentsOwnType()
        {
            FindMostSpecificType(typeof(int), typeof(int), typeof(int)).Should().Be(0, "the types are the same");
            FindMostSpecificType(typeof(string), typeof(object), typeof(string)).Should().Be(1);
            FindMostSpecificType(typeof(object), typeof(string), typeof(string)).Should().Be(2);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificType_PrefersTheTypeTheOtherCanBeAssignedFrom()
        {
            FindMostSpecificType(typeof(string), typeof(object), typeof(Version)).Should().Be(1);
            FindMostSpecificType(typeof(object), typeof(string), typeof(Version)).Should().Be(2);
            FindMostSpecificType(typeof(IComparable), typeof(IFormattable), typeof(int)).Should().Be(0, "neither can be assigned from the other");
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificType_TreatsTwoPrimitivesAsEquallySpecific()
        {
            FindMostSpecificType(typeof(int), typeof(long), typeof(short)).Should().Be(0);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificType_ComparesTheElementTypesOfByRefTypes()
        {
            var refInt = typeof(int).MakeByRefType();
            var refLong = typeof(long).MakeByRefType();
            var refString = typeof(string).MakeByRefType();
            var refObject = typeof(object).MakeByRefType();

            FindMostSpecificType(refInt, refLong, typeof(short)).Should().Be(0, "both are references to primitives");
            FindMostSpecificType(refString, refObject, typeof(Version)).Should().Be(1);
            FindMostSpecificType(refObject, refString, typeof(Version)).Should().Be(2);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificType_PrefersAValueOverAReferenceToTheSameType()
        {
            var refInt = typeof(int).MakeByRefType();

            FindMostSpecificType(refInt, typeof(int), typeof(long)).Should().Be(2);
            FindMostSpecificType(typeof(int), refInt, typeof(long)).Should().Be(1);
        }

        [TestMethod]
        public void RuntimeTypeHelper_FindMostSpecificType_WithOneByRefType_ComparesItsElementType()
        {
            var refString = typeof(string).MakeByRefType();

            FindMostSpecificType(refString, typeof(object), typeof(int)).Should().Be(1);
            FindMostSpecificType(typeof(object), refString, typeof(int)).Should().Be(2);
        }

        #endregion

        #region Private Methods

        private static MethodInfo BaseSame() => typeof(OverloadSamplesBase).GetMethod("Same");

        private static bool CompareMethodSigAndName(MethodBase first, MethodBase second) =>
            (bool)Helper.InvokeStatic("CompareMethodSigAndName", [typeof(MethodBase), typeof(MethodBase)], [first, second]);

        private static MethodBase FindMostDerivedNewSlotMeth(MethodBase[] match, int count) =>
            (MethodBase)Helper.InvokeStatic("FindMostDerivedNewSlotMeth", [typeof(MethodBase[]), typeof(int)], [match, count]);

        private static int FindMostSpecific(
            ParameterInfo[] first, int[] firstOrder, Type firstParamsType, ParameterInfo[] second, int[] secondOrder, Type secondParamsType, Type[] types, object[] args) =>
            (int)Helper.InvokeStatic("FindMostSpecific", SpecificParameterTypes, [first, firstOrder, firstParamsType, second, secondOrder, secondParamsType, types, args]);

        private static int FindMostSpecificMethod(MethodBase first, MethodBase second, Type argumentType) =>
            (int)Helper.InvokeStatic("FindMostSpecificMethod", SpecificMethodParameterTypes, [first, new[] { 0 }, null, second, new[] { 0 }, null, new[] { argumentType }, null]);

        private static int FindMostSpecificType(Type first, Type second, Type argumentType) =>
            (int)Helper.InvokeStatic("FindMostSpecificType", [typeof(Type), typeof(Type), typeof(Type)], [first, second, argumentType]);

        private static int GetHierarchyDepth(Type type) => (int)Helper.InvokeStatic("GetHierarchyDepth", [typeof(Type)], [type]);

        private static MethodInfo Method(string name) =>
            typeof(OverloadSamples).GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

        private static ParameterInfo[] Parameters(string name) => Method(name).GetParameters();

        private static MethodBase SelectMethod(MethodBase[] match, Type[] types) =>
            (MethodBase)Helper.InvokeStatic("SelectMethod", [typeof(MethodBase[]), typeof(Type[])], [match, types]);

        #endregion

    }

}

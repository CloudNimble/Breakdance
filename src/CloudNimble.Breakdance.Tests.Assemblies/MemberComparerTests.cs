using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.SampleApis;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Pins the order <see cref="MemberComparer"/> gives the members of a type in a Public API report.
    /// </summary>
    [TestClass]
    public class MemberComparerTests
    {

        #region Public Methods

        [TestMethod]
        public void MemberComparer_Compare_MembersOfABaseType_SortBeforeMembersOfTheDerivedType()
        {
            var comparer = new MemberComparer(typeof(SomeStringList));
            MemberInfo declared = typeof(SomeStringList).GetProperty(nameof(SomeStringList.Name));
            MemberInfo inherited = typeof(SomeStringList).GetProperty(nameof(SomeStringList.Count));

            inherited.DeclaringType.Should().Be(typeof(System.Collections.Generic.List<string>));
            comparer.Compare(inherited, declared).Should().Be(-1, "List<string> is one level above SomeStringList");
            comparer.Compare(declared, inherited).Should().Be(1);
        }

        [TestMethod]
        public void MemberComparer_Compare_MembersOfTheRootType_SortByTheNumberOfLevelsBetweenThem()
        {
            var comparer = new MemberComparer(typeof(SomeStringList));
            MemberInfo declared = typeof(SomeStringList).GetProperty(nameof(SomeStringList.Name));
            MemberInfo fromObject = typeof(object).GetMethod(nameof(ToString));
            MemberInfo fromList = typeof(SomeStringList).GetMethod(nameof(SomeStringList.Clear));

            comparer.Compare(fromObject, fromList).Should().Be(-1, "object is one level above List<string>");
            comparer.Compare(fromList, fromObject).Should().Be(1);
            comparer.Compare(declared, fromObject).Should().Be(-2, "a property sorts two kinds before a method, whatever declares them");
        }

        [TestMethod]
        public void MemberComparer_Compare_AFieldWithItself_IsZero()
        {
            var comparer = new MemberComparer(typeof(SomeFieldClass));
            MemberInfo field = typeof(SomeFieldClass).GetField(nameof(SomeFieldClass.IntValue));

            comparer.Compare(field, field).Should().Be(0);
            ((IComparer)comparer).Compare(field, field).Should().Be(0);
        }

        [TestMethod]
        public void MemberComparer_Compare_FieldsOfTheSameType_SortByName()
        {
            var comparer = new MemberComparer(typeof(SomeFieldClass));
            MemberInfo first = typeof(SomeFieldClass).GetField(nameof(SomeFieldClass.BoolValue));
            MemberInfo second = typeof(SomeFieldClass).GetField(nameof(SomeFieldClass.ByteValue));

            Math.Sign(comparer.Compare(first, second)).Should().Be(-1);
            Math.Sign(comparer.Compare(second, first)).Should().Be(1);
        }

        [TestMethod]
        public void MemberComparer_Compare_IndexerOverloads_SortByParameterCountThenParameterTypes()
        {
            var type = typeof(SomeIndexerClass);
            var comparer = new MemberComparer(type);
            MemberInfo byIndex = type.GetProperty("Item", [typeof(int)]);
            MemberInfo byKey = type.GetProperty("Item", [typeof(string)]);
            MemberInfo byKeyAndIndex = type.GetProperty("Item", [typeof(string), typeof(int)]);

            comparer.Compare(byKey, byKeyAndIndex).Should().Be(-1, "one parameter sorts before two");
            comparer.Compare(byKeyAndIndex, byIndex).Should().Be(1);
            Math.Sign(comparer.Compare(byIndex, byKey)).Should().Be(-1, "System.Int32 sorts before System.String");
            Math.Sign(comparer.Compare(byKey, byIndex)).Should().Be(1);
            comparer.Compare(byKey, byKey).Should().Be(0);
        }

        [TestMethod]
        public void MemberComparer_Compare_NullArgument_Throws()
        {
            var comparer = new MemberComparer(typeof(SomeFieldClass));
            MemberInfo field = typeof(SomeFieldClass).GetField(nameof(SomeFieldClass.IntValue));
            Action nullX = () => comparer.Compare(null, field);
            Action nullY = () => comparer.Compare(field, null);

            nullX.Should().Throw<ArgumentNullException>().WithParameterName("x");
            nullY.Should().Throw<ArgumentNullException>().WithParameterName("y");
        }

        #endregion

    }

}

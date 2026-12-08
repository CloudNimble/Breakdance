using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Pins the order <see cref="TypeComparer"/> gives the types of a Public API report.
    /// </summary>
    [TestClass]
    public class TypeComparerTests
    {

        #region Public Methods

        [TestMethod]
        [DataRow(typeof(DayOfWeek), typeof(int), -1, DisplayName = "An enum sorts before a struct")]
        [DataRow(typeof(DayOfWeek), typeof(string), -1, DisplayName = "An enum sorts before a class")]
        [DataRow(typeof(int), typeof(DayOfWeek), 1, DisplayName = "A struct sorts after an enum")]
        [DataRow(typeof(int), typeof(string), -1, DisplayName = "A struct sorts before a class")]
        [DataRow(typeof(string), typeof(DayOfWeek), 1, DisplayName = "A class sorts after an enum")]
        [DataRow(typeof(string), typeof(int), 1, DisplayName = "A class sorts after a struct")]
        [DataRow(typeof(IDisposable), typeof(object), -1, DisplayName = "An interface sorts before a class")]
        [DataRow(typeof(object), typeof(IDisposable), 1, DisplayName = "A class sorts after an interface")]
        [DataRow(typeof(Array), typeof(object), -1, DisplayName = "An abstract class sorts before a concrete class")]
        [DataRow(typeof(object), typeof(Array), 1, DisplayName = "A concrete class sorts after an abstract class")]
        [DataRow(typeof(string), typeof(object), 1, DisplayName = "A sealed class sorts after an unsealed class")]
        [DataRow(typeof(object), typeof(string), -1, DisplayName = "An unsealed class sorts before a sealed class")]
        [DataRow(typeof(object), typeof(List<>), -2, DisplayName = "A shallower namespace sorts first, by the difference in depth")]
        [DataRow(typeof(List<>), typeof(object), 2, DisplayName = "A deeper namespace sorts last, by the difference in depth")]
        [DataRow(typeof(object), typeof(object), 0, DisplayName = "A type sorts with itself")]
        public void TypeComparer_Compare_TypesOfDifferentKinds_SortByKind(Type x, Type y, int expected)
        {
            TypeComparer.Default.Compare(x, y).Should().Be(expected);
        }

        [TestMethod]
        [DataRow(typeof(DayOfWeek), typeof(DateTimeKind), 1, DisplayName = "Two enums")]
        [DataRow(typeof(DateTimeKind), typeof(DayOfWeek), -1, DisplayName = "Two enums, reversed")]
        [DataRow(typeof(int), typeof(Guid), 1, DisplayName = "Two structs")]
        [DataRow(typeof(Guid), typeof(int), -1, DisplayName = "Two structs, reversed")]
        [DataRow(typeof(object), typeof(Exception), 1, DisplayName = "Two unsealed classes")]
        [DataRow(typeof(Exception), typeof(object), -1, DisplayName = "Two unsealed classes, reversed")]
        [DataRow(typeof(IDisposable), typeof(ICloneable), 1, DisplayName = "Two interfaces")]
        [DataRow(typeof(object), typeof(FluentAssertions.AssertionExtensions), 1, DisplayName = "Two namespaces of the same depth")]
        public void TypeComparer_Compare_TypesOfTheSameKind_SortByFullName(Type x, Type y, int expectedSign)
        {
            Math.Sign(TypeComparer.Default.Compare(x, y)).Should().Be(expectedSign);
        }

        [TestMethod]
        public void TypeComparer_Compare_GenericTypeParameters_SortByName()
        {
            var typeParameters = typeof(Dictionary<,>).GetGenericArguments();
            var key = typeParameters[0];
            var value = typeParameters[1];

            key.FullName.Should().BeNull("a type parameter has only a name");
            Math.Sign(TypeComparer.Default.Compare(key, value)).Should().Be(-1, "TKey sorts before TValue");
            Math.Sign(TypeComparer.Default.Compare(value, key)).Should().Be(1);
            TypeComparer.Default.Compare(key, key).Should().Be(0);
        }

        [TestMethod]
        public void TypeComparer_Compare_GenericTypeParameterAndNamespacedType_SortsTheTypeParameterFirst()
        {
            var typeParameter = typeof(List<>).GetGenericArguments()[0];

            TypeComparer.Default.Compare(typeParameter, typeof(object)).Should().Be(-1, "a name without a namespace is the shallowest");
            TypeComparer.Default.Compare(typeof(object), typeParameter).Should().Be(1);
        }

        [TestMethod]
        public void TypeComparer_Compare_NullArgument_Throws()
        {
            Action nullX = () => TypeComparer.Default.Compare(null, typeof(object));
            Action nullY = () => TypeComparer.Default.Compare(typeof(object), null);

            nullX.Should().Throw<ArgumentNullException>().WithParameterName("x");
            nullY.Should().Throw<ArgumentNullException>().WithParameterName("y");
        }

        [TestMethod]
        public void TypeComparer_Sort_OrdersANamespaceByKindThenName()
        {
            var types = new[] { typeof(string), typeof(object), typeof(Guid), typeof(Array), typeof(int), typeof(IDisposable), typeof(DayOfWeek), typeof(Exception), typeof(DateTimeKind) };

            Array.Sort(types, TypeComparer.Default);

            types.Should().Equal(typeof(DateTimeKind), typeof(DayOfWeek), typeof(Guid), typeof(int), typeof(IDisposable), typeof(Array), typeof(Exception), typeof(object), typeof(string));
        }

        #endregion

    }

}

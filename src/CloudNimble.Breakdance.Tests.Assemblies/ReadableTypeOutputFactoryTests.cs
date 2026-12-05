using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.SampleApis;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies
{
    [TestClass]
    public class ReadableTypeOutputFactoryTests
    {

        #region GetConstructorInfo

        [TestMethod]
        public void ReadableTypeOutputFactory_GetConstructorInfo_SomeStaticClass()
        {
            var type = typeof(SomeStaticClass);
            var members = type.GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var constructorInfo = members.OfType<ConstructorInfo>().FirstOrDefault();
            var constructorString = ReadableTypeOutputFactory.GetConstructorInfoString(type, constructorInfo);

            constructorString.Should().BeNullOrWhiteSpace("Static constructors cannot have parameters, so the API surface never changes.");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetConstructorInfo_SomeGenericClass()
        {
            var type = typeof(SomeGenericClass<string>);
            var members = type.GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var constructorInfo = members.OfType<ConstructorInfo>().FirstOrDefault();
            var constructorString = ReadableTypeOutputFactory.GetConstructorInfoString(type, constructorInfo);

            constructorString.Should().Be("public SomeGenericClass()");
        }

        #endregion

        #region GetCustomAttributes

        [TestMethod]
        public void ReadableTypeOutputFactory_GetCustomAttributes_ExtensionMethod()
        {
            var members = typeof(SomeExtensionMethod).GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var attributes = ReadableTypeOutputFactory.GetCustomAttributesList(members[0].GetCustomAttributes(true));
            attributes.Should().NotBeEmpty();
            attributes[0].Should().BeEquivalentTo("[System.Runtime.CompilerServices.ExtensionAttribute]");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetCustomAttributes_RegularMethod_NoAttributes()
        {
            var type = typeof(SomeGenericClass<string>);
            var members = type.GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var methodInfo = members.OfType<MethodInfo>().Where(c => !c.Name.Contains("_")).FirstOrDefault();

            var attributes = ReadableTypeOutputFactory.GetCustomAttributesList(methodInfo.GetCustomAttributes(true));
            attributes.Should().BeEmpty("We have not added any custom attributes to our ToString override.");
        }

        #endregion

        #region GetEventInfo

        [TestMethod]
        public void ReadableTypeOutputFactory_GetEventInfo_SomeStaticClass()
        {
            var type = typeof(SomeStaticClass);
            var members = type.GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var eventInfo = members.OfType<EventInfo>().FirstOrDefault();
            var eventString = ReadableTypeOutputFactory.GetEventInfoString(type, eventInfo);

            eventString.Should().BeEquivalentTo("CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeStaticClass+SomeEventHandler SomeEvent { public static add; public static remove; }");
        }

        #endregion

        #region GetFieldInfoString

        [TestMethod]
        public void ReadableTypeOutputFactory_GetFieldInfo_SomeStaticClass()
        {
            var type = typeof(SomeStaticClass);
            var members = type.GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var fieldInfo = members.OfType<FieldInfo>().Where(c => !c.Name.Contains("_")).FirstOrDefault();
            var eventString = ReadableTypeOutputFactory.GetFieldInfoString(type, fieldInfo);

            eventString.Should().BeNullOrWhiteSpace("SomeStaticClass only has private backing fields.");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetFieldInfo_SomeGenericClass()
        {
            var type = typeof(SomeGenericClass<string>);
            var members = type.GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var fieldInfo = members.OfType<FieldInfo>().Where(c => !c.Name.Contains("_")).FirstOrDefault();
            var eventString = ReadableTypeOutputFactory.GetFieldInfoString(type, fieldInfo);

            eventString.Should().BeEquivalentTo("public static string YoMama = \"Yo Mama!\";");
        }

        #endregion

        #region GetMethodInfoString

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_SomeStaticClass()
        {
            var type = typeof(SomeStaticClass);
            var members = type.GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var methodInfo = members.OfType<MethodInfo>().Where(c => !c.Name.Contains("_")).FirstOrDefault();
            var eventString = ReadableTypeOutputFactory.GetMethodInfoString(type, methodInfo);

            eventString.Should().BeNullOrWhiteSpace("SomeStaticClass only has private backing fields.");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_SomeGenericClass()
        {
            var type = typeof(SomeGenericClass<string>);
            var members = type.GetMembers(PublicApiHelpers.VisibleMembers).ToList();
            members.Should().NotBeEmpty();

            var methodInfo = members.OfType<MethodInfo>().Where(c => !c.Name.Contains("_")).FirstOrDefault();
            var eventString = ReadableTypeOutputFactory.GetMethodInfoString(type, methodInfo);

            eventString.Should().BeEquivalentTo("public virtual string ToString()");
        }

        #endregion

        #region GetTypeDeclaration

        [TestMethod]
        public void ReadableTypeOutputFactory_GetTypeDeclaration_StaticClass()
        {
            ReadableTypeOutputFactory.GetTypeDeclarationString(typeof(SomeStaticClass))
                .Should().NotBeNullOrWhiteSpace()
                .And.BeEquivalentTo("public sealed class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeStaticClass");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetTypeDeclaration_InheritedGenericClass()
        {
            ReadableTypeOutputFactory.GetTypeDeclarationString(typeof(SomeStringList))
                .Should().NotBeNullOrWhiteSpace()
                .And.Be("public class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeStringList : System.Collections.Generic.List<string>, ICollection, IEnumerable, " +
                "IList, ICollection<string>, IEnumerable<string>, IList<string>, IReadOnlyCollection<string>, IReadOnlyList<string>");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetTypeDeclaration_GenericClass()
        {
            ReadableTypeOutputFactory.GetTypeDeclarationString(typeof(SomeGenericClass<string>))
                .Should().Be("public class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeGenericClass<string>");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetTypeDeclaration_InterfacesWithoutABaseClass_FollowAColon()
        {
            ReadableTypeOutputFactory.GetTypeDeclarationString(typeof(TypeComparer))
                .Should().Be("public sealed class CloudNimble.Breakdance.Assemblies.TypeComparer : IComparer");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetTypeDeclaration_Enum_ShowsItsUnderlyingType()
        {
            ReadableTypeOutputFactory.GetTypeDeclarationString(typeof(DayOfWeek))
                .Should().Be("public enum System.DayOfWeek : int");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetTypeDeclaration_GenericTypeDefinition_ShowsItsTypeParameters()
        {
            ReadableTypeOutputFactory.GetTypeDeclarationString(typeof(SomeGenericClass<>))
                .Should().Be("public class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeGenericClass<T>");
        }

        #endregion

        #region Parameters

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_GenericMethod_ShowsItsTypeParameters()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeParameterClass), typeof(SomeParameterClass).GetMethod(nameof(SomeParameterClass.Pick)))
                .Should().Be("public T Pick<T, TKey>(System.Collections.Generic.IEnumerable<T> items, TKey key)");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_ArraysOfGenericTypes_HaveNoAritySuffix()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeParameterClass), typeof(SomeParameterClass).GetMethod(nameof(SomeParameterClass.Arrays)))
                .Should().Be("public System.Collections.Generic.List<T>[] Arrays<T>(System.Collections.Generic.List<T>[] lists, System.Collections.Generic.List<T>[,] grid)");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_OptionalParameters_ShowTheirDefaults_AndOnlyParamsIsParams()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeParameterClass), typeof(SomeParameterClass).GetMethod(nameof(SomeParameterClass.Defaults)))
                .Should().Be("public void Defaults(int count = 3, string label = null, string text = \"hi\", bool flag = true, char letter = 'x', " +
                    "System.DayOfWeek day = System.DayOfWeek.Monday, System.Threading.CancellationToken token = default, System.Nullable<int> maybe = null, params int[] values)");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_ParamsCollection_IsParams()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeParameterClass), typeof(SomeParameterClass).GetMethod(nameof(SomeParameterClass.Span)))
                .Should().Be("public void Span(params System.ReadOnlySpan<int> values)");
        }


#endregion

        #region GenericTypeName

        [TestMethod]
        public void ReadableTypeOutputFactory_GetGenericTypeName_List_OfString()
        {
            ReadableTypeOutputFactory.GetGenericTypeName(typeof(List<string>))
                .Should().NotBeNullOrWhiteSpace()
                .And.Be("System.Collections.Generic.List<string>");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetGenericTypeName_KeyValuePair_OfStringAndGuid()
        {
            ReadableTypeOutputFactory.GetGenericTypeName(typeof(KeyValuePair<string, Guid>))
                .Should().NotBeNullOrWhiteSpace()
                .And.Be("System.Collections.Generic.KeyValuePair<string, System.Guid>");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetGenericTypeName_KeyValuePair_OfStringAndStringList()
        {
            ReadableTypeOutputFactory.GetGenericTypeName(typeof(KeyValuePair<string, List<string>>))
                .Should().NotBeNullOrWhiteSpace()
                .And.Be("System.Collections.Generic.KeyValuePair<string, System.Collections.Generic.List<string>>");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetGenericTypeName_NotGeneric()
        {
            ReadableTypeOutputFactory.GetGenericTypeName(typeof(string))
                .Should().NotBeNullOrWhiteSpace()
                .And.BeEquivalentTo("string");
        }

        #endregion

    }

}
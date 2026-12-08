using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.SampleApis;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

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

            eventString.Should().BeEquivalentTo("public const string YoMama = \"Yo Mama!\";");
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

        #region Events

        [TestMethod]
        public void ReadableTypeOutputFactory_GetEventInfo_Null_IsEmpty()
        {
            ReadableTypeOutputFactory.GetEventInfoString(typeof(SomeEventClass), null).Should().BeEmpty();
        }

        [TestMethod]
        [DataRow("Changed", "System.EventHandler Changed { public add; public remove; }", DisplayName = "public")]
        [DataRow("Replaced", "System.EventHandler Replaced { public virtual add; public virtual remove; }", DisplayName = "public virtual")]
        [DataRow("Hidden", "", DisplayName = "private")]
        public void ReadableTypeOutputFactory_GetEventInfo_WritesThePublicAccessors(string eventName, string expected)
        {
            var eventInfo = typeof(SomeEventClass).GetEvent(eventName, PublicApiHelpers.VisibleMembers);

            ReadableTypeOutputFactory.GetEventInfoString(typeof(SomeEventClass), eventInfo).Should().Be(expected);
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetEventInfo_ProtectedEvent_WritesTheProtectedAccessors()
        {
            var eventInfo = typeof(SomeEventClass).GetEvent("Inherited", PublicApiHelpers.VisibleMembers);

            ReadableTypeOutputFactory.GetEventInfoString(typeof(SomeEventClass), eventInfo)
                .Should().Be("System.EventHandler Inherited { protected add; protected remove; }");
        }
        [TestMethod]
        public void ReadableTypeOutputFactory_GetEventInfo_OnlyTheRemoveAccessorIsPublic_WritesOnlyRemove()
        {
            var type = CreateDynamicModule().DefineType("Dynamic.SplitEventClass", TypeAttributes.Public | TypeAttributes.Class);
            var addMethod = type.DefineMethod("add_Changed", MethodAttributes.Private | MethodAttributes.SpecialName | MethodAttributes.HideBySig, typeof(void), [typeof(EventHandler)]);
            addMethod.GetILGenerator().Emit(OpCodes.Ret);
            var removeMethod = type.DefineMethod("remove_Changed", MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig, typeof(void), [typeof(EventHandler)]);
            removeMethod.GetILGenerator().Emit(OpCodes.Ret);
            var eventBuilder = type.DefineEvent("Changed", EventAttributes.None, typeof(EventHandler));
            eventBuilder.SetAddOnMethod(addMethod);
            eventBuilder.SetRemoveOnMethod(removeMethod);
            var createdType = type.CreateType();

            ReadableTypeOutputFactory.GetEventInfoString(createdType, createdType.GetEvent("Changed"))
                .Should().Be("System.EventHandler Changed { public remove; }");
        }

        #endregion

        #region Fields

        [TestMethod]
        [DataRow("BoolValue", "public const bool BoolValue = true;")]
        [DataRow("ByteValue", "public const byte ByteValue = 7;")]
        [DataRow("DecimalValue", "public const decimal DecimalValue = 1.5;")]
        [DataRow("DoubleValue", "public const double DoubleValue = 1.5;")]
        [DataRow("FalseValue", "public static readonly bool FalseValue = false;")]
        [DataRow("FloatValue", "public const float FloatValue = 2.5;")]
        [DataRow("GuidValue", "public static readonly System.Guid GuidValue = {0f8fad5b-d9cb-469f-a165-70867728950e};")]
        [DataRow("InstanceValue", "public int InstanceValue;")]
        [DataRow("IntValue", "public const int IntValue = 3;")]
        [DataRow("LongValue", "public const long LongValue = 4;")]
        [DataRow("NullValue", "public static object NullValue;")]
        [DataRow("ReadOnlyValue", "public readonly int ReadOnlyValue;")]
        [DataRow("ShortValue", "public const short ShortValue = 5;")]
        [DataRow("StaticValue", "public static string StaticValue = \"text\";")]
        [DataRow("VersionValue", "public static readonly System.Version VersionValue = 1.2.3;")]
        [DataRow("ProtectedInternalValue", "protected internal int ProtectedInternalValue;")]
        [DataRow("ProtectedValue", "protected int ProtectedValue;")]
        [DataRow("PrivateProtectedValue", "private protected int PrivateProtectedValue;")]
        [DataRow("InternalValue", "")]
        [DataRow("_privateValue", "")]
        public void ReadableTypeOutputFactory_GetFieldInfo_WritesTheVisibilityModifierTypeAndValue(string fieldName, string expected)
        {
            ReadableTypeOutputFactory.GetFieldInfoString(typeof(SomeFieldClass), GetField(typeof(SomeFieldClass), fieldName)).Should().Be(expected);
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetFieldInfo_ValueWhoseToStringThrows_HasNoValue()
        {
            ReadableTypeOutputFactory.GetFieldInfoString(typeof(SomeFieldClass), GetField(typeof(SomeFieldClass), nameof(SomeFieldClass.ThrowingValue)))
                .Should().Be("public static readonly CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeThrowingValue ThrowingValue;",
                    "the exception text differs between runs and is kept out of the report");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetFieldInfo_StaticFieldOfAGenericTypeDefinition_HasNoValue()
        {
            var type = typeof(SomeGenericFieldClass<>);

            ReadableTypeOutputFactory.GetFieldInfoString(type, GetField(type, "Shared"))
                .Should().Be("public static T Shared;", "the value of a static field cannot be read until the type arguments are known");
        }

        [TestMethod]
        [DataRow(nameof(SomeEnumFieldClass.Day), "public const System.DayOfWeek Day = 5;")]
        [DataRow(nameof(SomeEnumFieldClass.Access), "public static readonly System.IO.FileAccess Access = 3;")]
        public void ReadableTypeOutputFactory_GetFieldInfo_EnumFieldOfAClass_WritesTheUnderlyingValue(string fieldName, string expected)
        {
            ReadableTypeOutputFactory.GetFieldInfoString(typeof(SomeEnumFieldClass), GetField(typeof(SomeEnumFieldClass), fieldName)).Should().Be(expected);
        }
        [TestMethod]
        [DataRow("Friday", "Friday = 5;")]
        [DataRow("value__", "")]
        public void ReadableTypeOutputFactory_GetFieldInfo_EnumMember_WritesTheNameAndUnderlyingValue(string fieldName, string expected)
        {
            ReadableTypeOutputFactory.GetFieldInfoString(typeof(DayOfWeek), GetField(typeof(DayOfWeek), fieldName)).Should().Be(expected);
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetFieldInfo_ProtectedEnumMember_WritesTheNameAndUnderlyingValue()
        {
            var type = CreateDynamicModule().DefineType("Dynamic.ProtectedMemberEnum", TypeAttributes.Public | TypeAttributes.Sealed, typeof(Enum));
            type.DefineField("value__", typeof(int), FieldAttributes.Public | FieldAttributes.SpecialName | FieldAttributes.RTSpecialName);
            type.DefineField("Hidden", type, FieldAttributes.Family | FieldAttributes.Static | FieldAttributes.Literal).SetConstant(3);
            var createdType = type.CreateType();

            createdType.IsEnum.Should().BeTrue();
            ReadableTypeOutputFactory.GetFieldInfoString(createdType, GetField(createdType, "Hidden")).Should().Be("Hidden = 3;");
        }

        #endregion

        #region Methods

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_Null_IsEmpty()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeDesignerClass), null).Should().BeEmpty();
        }

        [TestMethod]
        [DataRow("Reset", false, "", DisplayName = "Reset names no property")]
        [DataRow("ResetCount", false, "private void ResetCount()", DisplayName = "ResetCount() resets the Count property")]
        [DataRow("ResetCount", true, "", DisplayName = "ResetCount(int) has a parameter")]
        [DataRow("ResetMissing", false, "", DisplayName = "ResetMissing names a property that does not exist")]
        [DataRow("ShouldSerialize", false, "", DisplayName = "ShouldSerialize names no property")]
        [DataRow("ShouldSerializeCount", false, "private bool ShouldSerializeCount()", DisplayName = "ShouldSerializeCount() belongs to the Count property")]
        [DataRow("ShouldSerializeCount", true, "", DisplayName = "ShouldSerializeCount(int) has a parameter")]
        [DataRow("ShouldSerializeMissing", false, "", DisplayName = "ShouldSerializeMissing names a property that does not exist")]
        public void ReadableTypeOutputFactory_GetMethodInfo_PrivateDesignerMethod_IsWrittenOnlyForAPublicProperty(string methodName, bool withParameter, string expected)
        {
            var type = typeof(SomeDesignerClass);
            var methodInfo = type.GetMethod(methodName, PublicApiHelpers.VisibleMembers, null, withParameter ? [typeof(int)] : Type.EmptyTypes, null);

            methodInfo.IsPrivate.Should().BeTrue();
            ReadableTypeOutputFactory.GetMethodInfoString(type, methodInfo).Should().Be(expected);
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_UnnamedEnumDefault_ShowsTheNumber()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeDefaultsClass), typeof(SomeDefaultsClass).GetMethod(nameof(SomeDefaultsClass.UnnamedEnumValue)))
                .Should().Be("public void UnnamedEnumValue(System.DayOfWeek day = 42)");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_FalseDefault_ShowsTheKeyword()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeDefaultsClass), typeof(SomeDefaultsClass).GetMethod(nameof(SomeDefaultsClass.FalseDefault)))
                .Should().Be("public void FalseDefault(bool flag = false)");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_OptionalParameterWithoutADefault_ShowsNoDefault()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeDefaultsClass), typeof(SomeDefaultsClass).GetMethod(nameof(SomeDefaultsClass.OptionalWithoutADefault)))
                .Should().Be("public void OptionalWithoutADefault(object value)");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetMethodInfo_UnknownConstantDefault_ShowsTheMissingValue()
        {
            ReadableTypeOutputFactory.GetMethodInfoString(typeof(SomeDefaultsClass), typeof(SomeDefaultsClass).GetMethod(nameof(SomeDefaultsClass.UnknownConstant)))
                .Should().Be("public void UnknownConstant(object value = System.Reflection.Missing)", "the default value is not a constant in metadata");
        }

        [TestMethod]
        [DataRow("Open", "void Open()", DisplayName = "public")]
        [DataRow("Guard", "void Guard()", DisplayName = "protected")]
        public void ReadableTypeOutputFactory_GetMethodInfo_InterfaceMethod_HasNoVisibilityOrModifier(string methodName, string expected)
        {
            var type = typeof(ISomeInterface);

            ReadableTypeOutputFactory.GetMethodInfoString(type, type.GetMethod(methodName, PublicApiHelpers.VisibleMembers)).Should().Be(expected);
        }

        #endregion

        #region Properties

        [TestMethod]
        public void ReadableTypeOutputFactory_GetPropertyInfo_Null_IsEmpty()
        {
            ReadableTypeOutputFactory.GetPropertyInfoString(typeof(SomeIndexerClass), null).Should().BeEmpty();
        }

        [TestMethod]
        [DataRow("Both", "int Both { public get; public set; }")]
        [DataRow("ReadOnly", "int ReadOnly { public get; }")]
        [DataRow("WriteOnly", "int WriteOnly { public set; }")]
        [DataRow("Hidden", "")]
        public void ReadableTypeOutputFactory_GetPropertyInfo_WritesOnlyTheAccessorsACallerCanUse(string propertyName, string expected)
        {
            var type = typeof(SomePropertyClass);

            ReadableTypeOutputFactory.GetPropertyInfoString(type, type.GetProperty(propertyName, PublicApiHelpers.VisibleMembers)).Should().Be(expected);
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetPropertyInfo_Indexer_ShowsItsParametersInSquareBrackets()
        {
            var type = typeof(SomeIndexerClass);

            ReadableTypeOutputFactory.GetPropertyInfoString(type, type.GetProperty("Item", [typeof(int)]))
                .Should().Be("int Item[int index] { public get; public set; }");
            ReadableTypeOutputFactory.GetPropertyInfoString(type, type.GetProperty("Item", [typeof(string), typeof(int)]))
                .Should().Be("string Item[string key, int index] { public get; }");
        }

        [TestMethod]
        public void ReadableTypeOutputFactory_GetParameterInfo_WithoutNames_ShowsTheFullNamesOfTheParameterTypes()
        {
            var parameters = typeof(SomeIndexerClass).GetProperty("Item", [typeof(string), typeof(int)]).GetIndexParameters();

            ReadableTypeOutputFactory.GetParameterInfoString(parameters, false, false).Should().Be("[System.String, System.Int32]");
            ReadableTypeOutputFactory.GetParameterInfoString(parameters, true, false).Should().Be("(System.String, System.Int32)");
            ReadableTypeOutputFactory.GetParameterInfoString([], false, false).Should().BeEmpty();
            ReadableTypeOutputFactory.GetParameterInfoString([], true, false).Should().Be("()");
        }

        #endregion

        #region Type declarations

        [TestMethod]
        public void ReadableTypeOutputFactory_GetTypeDeclaration_Struct()
        {
            ReadableTypeOutputFactory.GetTypeDeclarationString(typeof(SomeStruct))
                .Should().Be("public struct CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeStruct");
        }

        [TestMethod]
        [DataRow("ProtectedInner", "protected class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeOuterClass+ProtectedInner", DisplayName = "protected")]
        [DataRow("ProtectedInternalInner", "protected internal class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeOuterClass+ProtectedInternalInner", DisplayName = "protected internal")]
        [DataRow("PrivateProtectedInner", "private protected class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeOuterClass+PrivateProtectedInner", DisplayName = "private protected")]
        [DataRow("InternalInner", "", DisplayName = "internal")]
        [DataRow("PrivateInner", "", DisplayName = "private")]
        public void ReadableTypeOutputFactory_GetTypeDeclaration_NestedType_IsWrittenWhenADerivedTypeCanSeeIt(string typeName, string expected)
        {
            var type = typeof(SomeOuterClass).GetNestedType(typeName, BindingFlags.Public | BindingFlags.NonPublic);

            ReadableTypeOutputFactory.GetTypeDeclarationString(type).Should().Be(expected);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates a module to define a type whose metadata the runtime loads but C# cannot write, such as an event with
        /// accessors of different visibility.
        /// </summary>
        /// <returns>A module in a new dynamic assembly.</returns>
        private static ModuleBuilder CreateDynamicModule()
        {
            return AssemblyBuilder.DefineDynamicAssembly(new AssemblyName($"Dynamic_{Guid.NewGuid():N}"), AssemblyBuilderAccess.Run).DefineDynamicModule("Dynamic");
        }

        /// <summary>
        /// Gets a field a type declares, whatever its visibility.
        /// </summary>
        /// <param name="type">The type that declares the field.</param>
        /// <param name="name">The name of the field.</param>
        /// <returns>The field.</returns>
        private static FieldInfo GetField(Type type, string name)
        {
            var field = type.GetField(name, PublicApiHelpers.VisibleMembers);
            field.Should().NotBeNull($"{type.Name} declares a field named {name}");

            return field;
        }

        #endregion

    }

}
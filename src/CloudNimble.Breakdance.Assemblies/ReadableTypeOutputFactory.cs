using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Provides methods that write types and members as readable, C#-like declarations for Public API reports. This class cannot
    /// be inherited.
    /// </summary>
    internal static class ReadableTypeOutputFactory
    {

        #region Private Members

        /// <summary>
        /// The full name of the attribute the compiler puts on a <c>params</c> array parameter.
        /// </summary>
        private const string ParamArrayAttributeName = "System.ParamArrayAttribute";

        /// <summary>
        /// The full name of the attribute the compiler puts on a C# 13 <c>params</c> collection parameter.
        /// </summary>
        private const string ParamCollectionAttributeName = "System.Runtime.CompilerServices.ParamCollectionAttribute";

        /// <summary>
        /// Matches the arity suffix the runtime adds to a generic type's name, such as the <c>`1</c> in <c>List`1</c>.
        /// </summary>
        private static readonly Regex GenericArity = new("`\\d+", RegexOptions.CultureInvariant);

        private static readonly List<Type> IgnoredAttributes;
        private static readonly Hashtable Synonyms;
        private static readonly Type[] ToStringFormatParameter;
        private static readonly object[] ToStringFormatValues;

        #endregion

        #region Constructors

        static ReadableTypeOutputFactory()
        {
            IgnoredAttributes = new List<Type>
            {
                typeof(MarshalAsAttribute),
                typeof(StructLayoutAttribute),
                typeof(MethodImplAttribute),
                typeof(TargetedPatchingOptOutAttribute),
                typeof(SuppressMessageAttribute),
                typeof(DebuggerStepThroughAttribute),
                typeof(SerializableAttribute),
                typeof(CompilerGeneratedAttribute)
            };
            Synonyms = new Hashtable
            {
                { "System.Void", "void" },
                { "System.Object", "object" },
                { "System.String", "string" },
                { "System.Int16", "short" },
                { "System.Int32", "int" },
                { "System.Int64", "long" },
                { "System.Byte", "byte" },
                { "System.Boolean", "bool" },
                { "System.Char", "char" },
                { "System.Decimal", "decimal" },
                { "System.Double", "double" },
                { "System.Single", "float" },
                { "System.Object[]", "object[]" },
                { "System.Char[]", "char[]" },
                { "System.Byte[]", "byte[]" },
                { "System.Int32[]", "int[]" },
                { "System.String[]", "string[]" }
            };
            ToStringFormatParameter = new Type[] { typeof(IFormatProvider) };
            ToStringFormatValues = new object[] { CultureInfo.InvariantCulture };
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Gets the declarations of the attributes that a report shows, sorted by type name.
        /// </summary>
        /// <param name="attributes">The attribute instances applied to a type or member.</param>
        /// <returns>
        /// A list that contains one declaration, such as <c>[System.ObsoleteAttribute]</c>, for each attribute that is not ignored.
        /// </returns>
        internal static List<string> GetCustomAttributesList(IEnumerable<object> attributes)
        {
            var filteredAttributes = attributes.Where(c => !IgnoredAttributes.Contains(c.GetType())).ToList();
            filteredAttributes.Sort(ObjectTypeComparer.Default);

            return filteredAttributes.Select(c => GetCustomAttributeString(c)).ToList();
        }

        /// <summary>
        /// Gets the declaration of an attribute.
        /// </summary>
        /// <param name="attribute">The attribute instance.</param>
        /// <returns>
        /// The full type name of the attribute in square brackets.
        /// </returns>
        internal static string GetCustomAttributeString(object attribute) => $"[{attribute.GetType().FullName}]";

        /// <summary>
        /// Gets the declaration of a public or protected constructor.
        /// </summary>
        /// <param name="type">The type that declares the constructor.</param>
        /// <param name="info">The constructor.</param>
        /// <returns>
        /// The declaration, such as <c>public Widget(int count)</c>, or an empty string when the constructor is neither public nor
        /// protected.
        /// </returns>
        internal static string GetConstructorInfoString(Type type, ConstructorInfo info)
        {
            if (!info.IsPublic && !info.IsProtected(type))
            {
                return string.Empty;
            }

            var visibility = info.IsPublic ? AssemblyConstants.Public : AssemblyConstants.Protected;
            var parameters = GetParameterInfoString(info.GetParameters(), true, true);

            // A constructor is named after its type without the type parameters, as in C#.
            return $"{visibility} {RemoveGenericArity(type.Name)}{parameters}";
        }

        /// <summary>
        /// Gets the declaration of an event and its public or protected accessors.
        /// </summary>
        /// <param name="type">The type that declares the event.</param>
        /// <param name="info">The event, or <see langword="null"/>.</param>
        /// <returns>
        /// The declaration, such as <c>System.EventHandler Changed { public add; public remove; }</c>, or an empty string when
        /// <paramref name="info"/> is <see langword="null"/> or has no public or protected accessor.
        /// </returns>
        internal static string GetEventInfoString(Type type, EventInfo info)
        {
            if (info == null)
            {
                return string.Empty;
            }

            var getter = GetPropertyAccessorString(type, info.GetAddMethod(), AssemblyConstants.Add);
            var setter = GetPropertyAccessorString(type, info.GetRemoveMethod(), AssemblyConstants.Remove);

            if (string.IsNullOrWhiteSpace(getter) && string.IsNullOrWhiteSpace(setter))
            {
                return string.Empty;
            }

            var parameterType = GetParameterTypeString(info.EventHandlerType);

            return $"{parameterType} {info.Name} {AssemblyConstants.BraceOpen} {getter} {setter} {AssemblyConstants.BraceClose}";
        }

        /// <summary>
        /// Gets the declaration of a public or protected field, or of an enum member, with its value when it is constant or static.
        /// </summary>
        /// <param name="type">The type that declares the field.</param>
        /// <param name="info">The field.</param>
        /// <returns>
        /// The declaration, such as <c>public static string Name = "value";</c>, or an empty string when the field is neither
        /// public nor protected.
        /// </returns>
        internal static string GetFieldInfoString(Type type, FieldInfo info)
        {
            if ((type.IsEnum && info.IsSpecialName) || (!info.IsProtected(type) && !info.IsPublic))
            {
                return string.Empty;
            }

            var visibility = string.Empty;
            var modifier = string.Empty;
            var parameterType = !type.IsEnum ? AssemblyConstants.Space + GetParameterTypeString(info.FieldType) : String.Empty;
            var fieldValueString = string.Empty;
            if (info.IsPublic)
            {
                visibility = !type.IsEnum ? AssemblyConstants.Public : String.Empty;
            }
            else
            {
                visibility = !type.IsEnum ? AssemblyConstants.Protected : String.Empty;
            }

            if (!type.IsEnum)
            {
                if (info.IsStatic)
                {
                    modifier = AssemblyConstants.Space + AssemblyConstants.Static;
                }
                else if (info.IsInitOnly)
                {
                    modifier = AssemblyConstants.Space + AssemblyConstants.Const;
                }
                if (info.IsInitOnly)
                {
                    modifier = AssemblyConstants.Space + AssemblyConstants.ReadOnly;
                }
            }

            if (info.IsLiteral || info.IsStatic)
            {
                object fieldValue = null;
                try
                {
                    fieldValue = info.GetValue(null);
                }
#pragma warning disable CA1031 // Do not catch general exception types
                catch (Exception e)
#pragma warning restore CA1031 // Do not catch general exception types
                {
                    Console.WriteLine(e.ToString());
                }

                switch (fieldValue)
                {
                    case string x:
                        fieldValueString = $"\"{x}\"";
                        break;
                    case long x:
                        fieldValueString = x.ToString(CultureInfo.InvariantCulture);
                        break;
                    case byte x:
                        fieldValueString = x.ToString(CultureInfo.InvariantCulture);
                        break;
                    case bool x:
                        fieldValueString = x.ToString(CultureInfo.InvariantCulture);
                        break;
                    case double x:
                        fieldValueString = x.ToString(CultureInfo.InvariantCulture);
                        break;
                    case short x:
                        fieldValueString = x.ToString(CultureInfo.InvariantCulture);
                        break;
                    case float x:
                        fieldValueString = x.ToString(CultureInfo.InvariantCulture);
                        break;
                    case Guid x:
                        fieldValueString = x.ToString("B");
                        break;
                    case Enum x:
                        fieldValueString = Convert.ChangeType(x, Enum.GetUnderlyingType(type)).ToString();
                        break;
                    case null:
                        break;
                    default:
                        try
                        {
                            var toStringMethod = fieldValue.GetType().GetMethod("ToString", ToStringFormatParameter);
                            fieldValueString = toStringMethod != null ? (string)toStringMethod.Invoke(fieldValue, ToStringFormatValues) : fieldValue.ToString();
                        }
#pragma warning disable CA1031 // Do not catch general exception types
                        catch (Exception ex)
#pragma warning restore CA1031 // Do not catch general exception types
                        {
                            fieldValueString = ex.ToString();
                            if (type.FullName == "System.Data.OracleClient.OracleNumber")
                            {
                                switch (info.Name)
                                {
                                    case "E":
                                        fieldValueString = "2.71828182845904523536028747135266249776";
                                        break;
                                    case "MaxValue":
                                        fieldValueString = "9.9999999999999999999999999999999999999E+125";
                                        break;
                                    case "MinusOne":
                                        fieldValueString = "-1";
                                        break;
                                    case "MinValue":
                                        fieldValueString = "-9.9999999999999999999999999999999999999E+125";
                                        break;
                                    case "One":
                                        fieldValueString = "1";
                                        break;
                                    case "PI":
                                        fieldValueString = "3.1415926535897932384626433832795028842";
                                        break;
                                    case "Zero":
                                        fieldValueString = "0";
                                        break;
                                }

                            }
                        }
                        break;
                }
            }
            return $"{visibility}{modifier}{parameterType} {info.Name} = {fieldValueString};";
        }

        /// <summary>
        /// Gets the declaration of a method that a report shows.
        /// </summary>
        /// <param name="type">The type that declares the method.</param>
        /// <param name="info">The method, or <see langword="null"/>.</param>
        /// <returns>
        /// The declaration, such as <c>public virtual int Count(string value)</c>, or an empty string when
        /// <paramref name="info"/> is <see langword="null"/>, is a special-name method, or is not visible to callers.
        /// </returns>
        internal static string GetMethodInfoString(Type type, MethodInfo info)
        {
            if (info == null)
            {
                return string.Empty;
            }

            var visibility = string.Empty;
            var modifier = string.Empty;
            var infoName = info.Name;

            if (infoName == "IsRowOptimized" || info.IsSpecialName)
            {
                return string.Empty;
            }

            if (info.IsPublic)
            {
                visibility = !type.IsInterface ? AssemblyConstants.Public : string.Empty;
            }
            else if (info.IsProtected(type))
            {
                visibility = !type.IsInterface ? AssemblyConstants.Protected : string.Empty;

            }
            else if (infoName.StartsWith("Reset") && ("Reset" != infoName))
            {
                var propInfo = type.GetProperty(infoName.Substring("Reset".Length), BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.SetProperty);
                if (null != propInfo && (0 == info.GetParameters().Length))
                {
                    visibility = AssemblyConstants.Private;
                }
                else
                {
                    return String.Empty;
                }
            }
            else if (infoName.StartsWith("ShouldSerialize") && ("ShouldSerialize" != infoName))
            {
                var propInfo = type.GetProperty(infoName.Substring("ShouldSerialize".Length), BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.SetProperty);
                if (null != propInfo && (0 == info.GetParameters().Length))
                {
                    visibility = AssemblyConstants.Private;
                }
                else
                {
                    return string.Empty;
                }
            }
            else if (!(type.IsClass && type.IsSealed) && info.IsVirtual)
            {
                if (-1 == info.Name.IndexOf("."))
                {
                    visibility = AssemblyConstants.Internal;
                }
            }
            else
            {
                return string.Empty;
            }

            if (!type.IsInterface)
            {
                if (info.IsAbstract)
                {
                    modifier = AssemblyConstants.Space + AssemblyConstants.Abstract;
                }
                else if (info.IsVirtual && (-1 == info.Name.IndexOf(".")))
                {
                    modifier = AssemblyConstants.Space + AssemblyConstants.Virtual;
                }
                else if (info.IsStatic)
                {
                    modifier = AssemblyConstants.Space + AssemblyConstants.Static;
                }
            }

            var parameterType = GetParameterTypeString(info.ReturnType);
            var typeParameters = info.IsGenericMethod ? GetTypeArgumentsString(info.GetGenericArguments()) : string.Empty;
            var parameters = GetParameterInfoString(info.GetParameters(), true, true);

            return $"{visibility}{modifier} {parameterType} {infoName}{typeParameters}{parameters}";
        }

        /// <summary>
        /// Gets the declaration of a property or indexer and its public or protected accessors.
        /// </summary>
        /// <param name="type">The type that declares the property.</param>
        /// <param name="info">The property, or <see langword="null"/>.</param>
        /// <returns>
        /// The declaration, such as <c>int Count { public get; protected set; }</c>, or an empty string when
        /// <paramref name="info"/> is <see langword="null"/> or has no public or protected accessor.
        /// </returns>
        internal static string GetPropertyInfoString(Type type, PropertyInfo info)
        {
            if (info == null)
            {
                return string.Empty;
            }

            var getter = GetPropertyAccessorString(type, info.GetGetMethod(true), AssemblyConstants.Get);
            var setter = GetPropertyAccessorString(type, info.GetSetMethod(true), AssemblyConstants.Set, true);

            if (string.IsNullOrWhiteSpace(getter) && string.IsNullOrWhiteSpace(setter))
            {
                return string.Empty;
            }

            var parameterType = GetParameterTypeString(info.PropertyType);
            var indexParameters = GetParameterInfoString(info.GetIndexParameters(), false, true);

            return $"{parameterType} {info.Name}{indexParameters} {AssemblyConstants.BraceOpen} {getter}{setter} {AssemblyConstants.BraceClose}";
        }

        /// <summary>
        /// Gets the declaration of a public or protected property or event accessor.
        /// </summary>
        /// <param name="type">The type that declares the accessor.</param>
        /// <param name="info">The accessor method, or <see langword="null"/>.</param>
        /// <param name="method">The accessor keyword, such as <c>get</c>, <c>set</c>, <c>add</c>, or <c>remove</c>.</param>
        /// <param name="spaceBefore"><see langword="true"/> to start the declaration with a space; otherwise, <see langword="false"/>. The default is <see langword="false"/>.</param>
        /// <returns>
        /// The declaration, such as <c>public virtual get;</c>, or an empty string when <paramref name="info"/> is
        /// <see langword="null"/> or is neither public nor protected.
        /// </returns>
        internal static string GetPropertyAccessorString(Type type, MethodInfo info, string method, bool spaceBefore = false)
        {
            if (info == null || (!info.IsProtected(type) && !info.IsPublic))
            {
                return string.Empty;
            }

            var attributes = GetCustomAttributesList(info.GetCustomAttributes(true));
            var visibility = info.IsPublic ? AssemblyConstants.Public : AssemblyConstants.Protected;
            var modifier = string.Empty;
            var space = spaceBefore ? AssemblyConstants.Space : String.Empty;

            if (info.IsAbstract)
            {
                modifier = AssemblyConstants.Space + AssemblyConstants.Abstract;
            }
            else if (info.IsVirtual)
            {
                modifier = AssemblyConstants.Space + AssemblyConstants.Virtual;
            }
            else if (info.IsStatic)
            {
                modifier = AssemblyConstants.Space + AssemblyConstants.Static;
            }

            return $"{space}{visibility}{modifier} {method};";
        }

        /// <summary>
        /// Gets the parameter list of a method or an indexer.
        /// </summary>
        /// <param name="parameters">The parameters to write.</param>
        /// <param name="asMethod"><see langword="true"/> to write a method's list in parentheses; <see langword="false"/> to write an indexer's list in square brackets.</param>
        /// <param name="withNames"><see langword="true"/> to write each parameter's full declaration; <see langword="false"/> to write only each parameter's full type name.</param>
        /// <returns>
        /// The parameter list, such as <c>(int count, string name)</c>. An empty method list is <c>()</c>, and an empty indexer
        /// list is an empty string.
        /// </returns>
        internal static string GetParameterInfoString(IEnumerable<ParameterInfo> parameters, bool asMethod, bool withNames)
        {
            if (parameters.Count() == 0)
            {
                return asMethod ? AssemblyConstants.ParenthesisOpen + AssemblyConstants.ParenthesisClose : string.Empty;
            }

            var openCharacter = asMethod ? AssemblyConstants.ParenthesisOpen : AssemblyConstants.BracketOpen;
            var closeCharacter = asMethod ? AssemblyConstants.ParenthesisClose : AssemblyConstants.BracketClose;

            return $"{openCharacter}{string.Join(", ", parameters.Select(c => withNames ? GetParameterInfoString(c) : c.ParameterType.FullName))}{closeCharacter}";
        }

        /// <summary>
        /// Gets the declaration of one parameter: its modifier, type, name, and default value.
        /// </summary>
        /// <param name="info">The parameter to write.</param>
        /// <returns>
        /// The declaration, such as <c>params int[] values</c> or <c>int count = 3</c>.
        /// </returns>
        /// <remarks>
        /// The <c>params</c> modifier comes from <see cref="ParamArrayAttribute"/>, or from <c>ParamCollectionAttribute</c> for a
        /// C# 13 params collection, which is matched by name because older frameworks do not define it. An optional parameter shows
        /// its default value.
        /// </remarks>
        internal static string GetParameterInfoString(ParameterInfo info)
        {
            var modifier = string.Empty;

            if (info.IsOut)
            {
                modifier = AssemblyConstants.Out + AssemblyConstants.Space;
            }
            else if (IsParams(info))
            {
                modifier = AssemblyConstants.Params + AssemblyConstants.Space;
            }

            var defaultValue = info.IsOptional && info.HasDefaultValue ? $" = {GetDefaultValueString(info)}" : string.Empty;

            return $"{modifier}{GetParameterTypeString(info.ParameterType)} {info.Name}{defaultValue}";
        }

        /// <summary>
        /// Gets the name of a type as a declaration shows it.
        /// </summary>
        /// <param name="parameterType">The type to name.</param>
        /// <returns>
        /// The C# keyword for a built-in type, such as <c>int</c>; the C# form of a generic type, such as
        /// <c>System.Collections.Generic.List&lt;int&gt;</c>; the short name of a <c>System.Data</c> type; or otherwise the
        /// full type name.
        /// </returns>
        internal static string GetParameterTypeString(Type parameterType)
        {
            var name = parameterType.FullName ?? parameterType.Name;
            var synonym = (string)Synonyms[name];

            if (synonym != null)
            {
                return synonym;
            }
            else if (parameterType.IsGenericType)
            {
                return GetGenericTypeName(parameterType);
            }
            else if (parameterType.IsArray && parameterType.GetElementType().IsGenericType)
            {
                // The array's own name carries the element's arity, such as List`1[].
                var rank = parameterType.GetArrayRank();
                return $"{GetGenericTypeName(parameterType.GetElementType())}[{new string(',', rank - 1)}]";
            }
            else if (name.StartsWith("System.Data."))
            {
                return parameterType.Name;
            }
            else
            {
                return name;
            }
        }

        /// <summary>
        /// Gets the C# form of a type name, writing each generic type with its type arguments in angle brackets.
        /// </summary>
        /// <param name="type">The type to name.</param>
        /// <returns>
        /// The name, such as <c>System.Collections.Generic.Dictionary&lt;string, int&gt;</c>.
        /// </returns>
        internal static string GetGenericTypeName(Type type)
        {
            if (type.IsGenericType)
            {
                return $"{RemoveGenericArity(type.GetGenericTypeDefinition().FullName)}<{string.Join(", ", type.GetGenericArguments().Select(c => GetGenericTypeName(c)))}>";
            }
            else
            {
                return type.FullName != null ? (string)Synonyms[type.FullName] ?? type.FullName : type.Name;
            }
        }

        /// <summary>
        /// Gets the C#-like declaration of a public or protected type, including its base type and interfaces.
        /// </summary>
        /// <param name="type">The type to declare.</param>
        /// <returns>
        /// The declaration, such as <c>public sealed class MyLib.Widget : IDisposable</c>, or an empty string when the type is
        /// neither public nor protected.
        /// </returns>
        internal static string GetTypeDeclarationString(Type type)
        {
            var visibility = string.Empty;
            var modifier = string.Empty;
            var codeType = string.Empty;
            var colon = string.Empty;
            var inheritsFrom = string.Empty;

            if (type.IsPublic | type.IsNestedPublic)
            {
                visibility = AssemblyConstants.Public;
            }
            else if (type.IsNestedFamily | type.IsNestedFamORAssem | type.IsNestedFamANDAssem)
            {
                visibility = AssemblyConstants.Protected;
            }
            else
            {
                //Debug.Assert(false, "non public or protected type");
                return string.Empty;
            }

            if (type.IsInterface)
            {
                codeType = AssemblyConstants.Interface;
            }
            else if (type.IsEnum)
            {
                codeType = AssemblyConstants.Enum;
            }
            else if (type.IsValueType)
            {
                codeType = AssemblyConstants.Struct;
            }
            else if (type.IsClass)
            {
                codeType = AssemblyConstants.Class;
                if (type.IsSealed)
                {
                    modifier = AssemblyConstants.Space + AssemblyConstants.Sealed;
                }
                else if (type.IsAbstract)
                {
                    modifier = AssemblyConstants.Space + AssemblyConstants.Abstract;
                }
            }
            else
            {
                modifier = AssemblyConstants.Unknown;
            }

            var baseType = type.BaseType;
            var baseNames = new List<string>();
            var typeName = type.IsGenericType ? GetGenericTypeName(type) : type.FullName;

            if ((null != baseType) && (typeof(object) != baseType) && (typeof(ValueType) != baseType))
            {
                if (typeof(Enum) == baseType)
                {
                    baseType = Enum.GetUnderlyingType(type);
                }
                baseNames.Add(GetParameterTypeString(baseType));
            }

            if (!type.IsEnum)
            {
                var baseInterfaces = type.GetInterfaces();
                Array.Sort(baseInterfaces, TypeComparer.Default);
                baseNames.AddRange(baseInterfaces.Select(c => c.IsGenericType ? RemoveGenericArity(c.Name) + GetTypeArgumentsString(c.GetGenericArguments()) : c.Name));
            }

            // The colon starts the base list, which may hold only interfaces, or an enum's underlying type.
            if (baseNames.Count > 0)
            {
                colon = AssemblyConstants.Colon;
                inheritsFrom = string.Join(", ", baseNames);
            }

            return $"{visibility}{modifier} {codeType} {typeName}{colon}{inheritsFrom}";
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Formats the default value of an optional parameter as C# would write it.
        /// </summary>
        /// <param name="info">An optional parameter that has a default value.</param>
        /// <returns>
        /// The default value, such as <c>3</c>, <c>"text"</c>, <c>null</c>, <c>default</c>, or <c>MyEnum.Value</c>.
        /// </returns>
        private static string GetDefaultValueString(ParameterInfo info)
        {
            var value = info.RawDefaultValue;
            var type = Nullable.GetUnderlyingType(info.ParameterType) ?? info.ParameterType;

            if (value is null)
            {
                // A struct parameter declared '= default' has no value in metadata.
                return info.ParameterType.IsValueType && Nullable.GetUnderlyingType(info.ParameterType) is null ? "default" : "null";
            }

            if (type.IsEnum)
            {
                var name = Enum.GetName(type, value);
                return name is not null ? $"{GetParameterTypeString(type)}.{name}" : Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            return value switch
            {
                string text => $"\"{text}\"",
                bool flag => flag ? "true" : "false",
                char character => $"'{character}'",
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString(),
            };
        }

        /// <summary>
        /// Formats a list of type arguments or type parameters.
        /// </summary>
        /// <param name="arguments">The type arguments or type parameters.</param>
        /// <returns>
        /// The list in angle brackets, such as <c>&lt;T, TKey&gt;</c>.
        /// </returns>
        private static string GetTypeArgumentsString(Type[] arguments)
        {
            return $"<{string.Join(", ", arguments.Select(GetParameterTypeString))}>";
        }

        /// <summary>
        /// Determines whether a parameter is declared <c>params</c>, as an array or as a C# 13 params collection.
        /// </summary>
        /// <param name="info">The parameter to check.</param>
        /// <returns>
        /// <see langword="true"/> if the parameter is declared <c>params</c>; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsParams(ParameterInfo info)
        {
            return info.CustomAttributes.Any(attribute => attribute.AttributeType.FullName is ParamArrayAttributeName or ParamCollectionAttributeName);
        }

        /// <summary>
        /// Removes the arity suffixes the runtime adds to generic type names, such as the <c>`1</c> in <c>List`1</c>.
        /// </summary>
        /// <param name="name">The type name to clean.</param>
        /// <returns>
        /// The name without arity suffixes.
        /// </returns>
        private static string RemoveGenericArity(string name)
        {
            return GenericArity.Replace(name, string.Empty);
        }

        #endregion

    }

}
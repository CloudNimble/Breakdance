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
    /// 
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
        /// 
        /// </summary>
        /// <param name="attributes"></param>
        /// <returns></returns>
        internal static List<string> GetCustomAttributesList(IEnumerable<object> attributes)
        {
            var filteredAttributes = attributes.Where(c => !IgnoredAttributes.Contains(c.GetType())).ToList();
            filteredAttributes.Sort(ObjectTypeComparer.Default);

            return filteredAttributes.Select(c => GetCustomAttributeString(c)).ToList();
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="attribute"></param>
        /// <returns></returns>
        internal static string GetCustomAttributeString(object attribute) => $"[{attribute.GetType().FullName}]";

        /// <summary>
        /// 
        /// </summary>
        /// <param name="type"></param>
        /// <param name="info"></param>
        /// <returns></returns>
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
        /// 
        /// </summary>
        /// <param name="type"></param>
        /// <param name="info"></param>
        /// <returns></returns>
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
        /// 
        /// </summary>
        /// <param name="type"></param>
        /// <param name="info"></param>
        /// <returns></returns>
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
        /// 
        /// </summary>
        /// <param name="type"></param>
        /// <param name="info"></param>
        /// <returns></returns>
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
        /// 
        /// </summary>
        /// <param name="type"></param>
        /// <param name="info"></param>
        /// <returns></returns>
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
        /// 
        /// </summary>
        /// <param name="type"></param>
        /// <param name="info"></param>
        /// <param name="method"></param>
        /// <param name="spaceBefore"></param>
        /// <returns></returns>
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
        /// 
        /// </summary>
        /// <param name="parameters"></param>
        /// <param name="asMethod"></param>
        /// <param name="withNames"></param>
        /// <returns></returns>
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
        /// <param name="info">The parameter.</param>
        /// <returns>
        /// The declaration, such as <c>params int[] values</c> or <c>int count = 3</c>.
        /// </returns>
        /// <remarks>
        /// <c>params</c> comes from <see cref="ParamArrayAttribute"/>, or from <c>ParamCollectionAttribute</c> for a C# 13 params
        /// collection, which is matched by name because older frameworks do not define it. An optional parameter shows its default value.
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
        /// 
        /// </summary>
        /// <param name="parameterType"></param>
        /// <returns></returns>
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
        /// 
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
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
        /// Gets the declaration string for a given type.
        /// </summary>
        /// <param name="type">The type to get the declaration string for.</param>
        /// <returns>A string that ought to look a lot like C#.</returns>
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
        /// <returns>The default value, such as <c>3</c>, <c>"text"</c>, <c>null</c>, <c>default</c>, or <c>MyEnum.Value</c>.</returns>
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
        /// <returns>The list in angle brackets, such as <c>&lt;T, TKey&gt;</c>.</returns>
        private static string GetTypeArgumentsString(Type[] arguments)
        {
            return $"<{string.Join(", ", arguments.Select(GetParameterTypeString))}>";
        }

        /// <summary>
        /// Determines whether a parameter is declared <c>params</c>, as an array or as a C# 13 params collection.
        /// </summary>
        /// <param name="info">The parameter.</param>
        /// <returns><see langword="true"/> when the parameter is declared <c>params</c>.</returns>
        private static bool IsParams(ParameterInfo info)
        {
            return info.CustomAttributes.Any(attribute => attribute.AttributeType.FullName is ParamArrayAttributeName or ParamCollectionAttributeName);
        }

        /// <summary>
        /// Removes the arity suffixes the runtime adds to generic type names, such as the <c>`1</c> in <c>List`1</c>.
        /// </summary>
        /// <param name="name">A type name.</param>
        /// <returns>The name without arity suffixes.</returns>
        private static string RemoveGenericArity(string name)
        {
            return GenericArity.Replace(name, string.Empty);
        }

        #endregion

    }

}
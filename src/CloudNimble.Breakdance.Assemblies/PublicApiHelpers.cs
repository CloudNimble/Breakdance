// Copyright (c) Microsoft Corporation.  All rights reserved.
// Licensed under the MIT License.  See License.txt in the project root for license information.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Assemblies
{
    /// <summary>
    /// Provides methods that write the public API surface of assemblies as readable reports, found through reflection.
    /// </summary>
    /// <example>
    /// <code>
    /// var report = PublicApiHelpers.GetPublicApiSurfaceReport(Path.Combine(AppContext.BaseDirectory, "MyLib.dll"));
    /// </code>
    /// </example>
    /// <remarks>
    /// The report lists each public type, with its attributes, and its public and protected members. Use
    /// <see cref="PublicApiBaselineHelpers"/> for baselines that are portable between machines. This type is adapted from code
    /// that originally shipped in <c>Microsoft.VisualStudio.TestTools.UnitTesting</c> and was removed from MSTest V2.
    /// </remarks>
    public partial class PublicApiHelpers
    {

        #region Private Static Members

        private static readonly ParameterModifier[] EmptyParameterModifiers;
        private static readonly Type[] EmptyTypes;
        internal static readonly BindingFlags VisibleMembers;
        const string Separator = "------------------------------------------------------------";

        #endregion

        #region Private Instance Members

        private readonly List<Assembly> assemblies;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes the binding flags and empty arrays the reports use.
        /// </summary>
        static PublicApiHelpers()
        {
            EmptyParameterModifiers = new ParameterModifier[0];
            EmptyTypes = new Type[0];
            VisibleMembers = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PublicApiHelpers"/> class.
        /// </summary>
        public PublicApiHelpers()
        {
            assemblies = new List<Assembly>();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets the public API surface reports of several assemblies, built in parallel.
        /// </summary>
        /// <param name="assemblyList">An array that contains the paths or names of the assemblies.</param>
        /// <returns>
        /// A dictionary that maps each entry of <paramref name="assemblyList"/> to its report. A report is an empty string when
        /// the assembly cannot be loaded or has no public types.
        /// </returns>
        public static Dictionary<string, string> GetPublicApiSurfaceReport(string[] assemblyList)
        {
            var dictionary = new ConcurrentDictionary<string, string>();
            Parallel.ForEach(assemblyList, c => dictionary.TryAdd(c, GetPublicApiSurfaceReport(c)));
            return dictionary.ToDictionary(c => c.Key, c => c.Value);
        }

        /// <summary>
        /// Gets the public API surface report of an assembly.
        /// </summary>
        /// <param name="assemblyName">The path of the assembly file, or the name of an assembly to load.</param>
        /// <returns>
        /// The report, headed by <paramref name="assemblyName"/>, or an empty string when the assembly cannot be loaded or has no
        /// public types. The reason a load fails is written to the console.
        /// </returns>
        public static string GetPublicApiSurfaceReport(string assemblyName)
        {
            return BuildReport(assemblyName, GenerateTypeDefinitionsForAssembly(assemblyName));
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Formats type definitions as a Public API surface report.
        /// </summary>
        /// <param name="header">The text written between the separator lines at the top of the report.</param>
        /// <param name="typeDefinitions">The type definitions to write.</param>
        /// <returns>
        /// The report, or an empty string when there are no type definitions.
        /// </returns>
        internal static string BuildReport(string header, List<TypeDefinition> typeDefinitions)
        {
            if (!typeDefinitions.Any()) return string.Empty;

            var sb = new StringBuilder();

            sb.AppendLine(Separator);
            sb.AppendLine(header);
            sb.AppendLine(Separator);
            sb.AppendLine();

            foreach (var typeDefinition in typeDefinitions)
            {
                typeDefinition.Attributes.ForEach(c => sb.AppendLine(c));
                sb.AppendLine(typeDefinition.TypeName);
                sb.AppendLine(AssemblyConstants.BraceOpen);
                sb.AppendLine();

                foreach (var memberDefinition in typeDefinition.Members)
                {
                    memberDefinition.Attributes.ForEach(c => sb.AppendLine("\t" + c));
                    sb.AppendLine("\t" + memberDefinition.MemberName);
                    sb.AppendLine();
                }

                sb.AppendLine(AssemblyConstants.BraceClose);
                sb.AppendLine();
            }

            return sb.ToString();
        }

        /// <summary>
        /// Builds the type definitions for the public surface of an assembly.
        /// </summary>
        /// <param name="assemblyName">A path to the assembly, or the assembly name to load.</param>
        /// <param name="typeFilter">Selects the types to include, or <see langword="null"/> for every type.</param>
        /// <returns>
        /// The type definitions, or an empty list when the assembly cannot be loaded.
        /// </returns>
        internal static List<TypeDefinition> GenerateTypeDefinitionsForAssembly (string assemblyName, Func<Type, bool> typeFilter = null)
        {
            var typesList = new List<Type>();
            var typeDefinitions = new List<TypeDefinition>();
            try
            {
                var assembly = File.Exists(assemblyName) ? Assembly.LoadFrom(assemblyName) : Assembly.Load(assemblyName);
                typesList.AddRange(assembly.GetTypes());
            }
#pragma warning disable CA1031 // Do not catch general exception types
            catch (Exception ex)
#pragma warning restore CA1031 // Do not catch general exception types
            {
                Console.WriteLine("Exception loading types from assembly '{0}':", assemblyName);
                Console.WriteLine(ex.ToString());
                return typeDefinitions;
            }

            foreach (Type type in typesList.Where(c => !c.IsSpecialName && !c.FullName.StartsWith("<PrivateImplementationDetails>", StringComparison.Ordinal) && (typeFilter is null || typeFilter(c))).OrderBy(c => c.FullName))
            {
                /*
                if(0 <= Array.BinarySearch(_ignoreTypes,typeFullName)) {
                    continue;
                }
                */

                Type declaringType = type;
                while (declaringType != null)
                {
                    switch (TypeAttributes.VisibilityMask & declaringType.Attributes)
                    {
                        case TypeAttributes.Public:
                        case TypeAttributes.NestedPublic:
                        case TypeAttributes.NestedFamily:
                        case TypeAttributes.NestedFamANDAssem:
                        case TypeAttributes.NestedFamORAssem:
                            declaringType = declaringType.DeclaringType;
                            continue;
                        case TypeAttributes.NotPublic:
                        case TypeAttributes.NestedPrivate:
                        case TypeAttributes.NestedAssembly:
                            Debug.Assert(null != declaringType, "null declaringType");
                            break;
                        default:
                            Debug.Assert(false, "unknown type");
                            throw new InvalidOperationException(declaringType.Attributes.ToString());
                    }
                    break;
                }

                if (typeof(TypeConverter).IsAssignableFrom(type))
                {
                    ConstructorInfo ctor = type.GetConstructor(BindingFlags.Public | BindingFlags.CreateInstance | BindingFlags.Instance, null, EmptyTypes, EmptyParameterModifiers);
                }

                var declarationString = ReadableTypeOutputFactory.GetTypeDeclarationString(type);
                if (string.IsNullOrWhiteSpace(declarationString)) continue;

                var classAttributes = ReadableTypeOutputFactory.GetCustomAttributesList(type.GetCustomAttributes(false));
                var memberDefinitions = GenerateMemberDefinitions(type);

                typeDefinitions.Add(new TypeDefinition(declarationString, classAttributes, memberDefinitions));
            }

            return typeDefinitions;
        }

        /// <summary>
        /// Builds the member definitions for the public and protected members a type declares, in report order.
        /// </summary>
        /// <param name="type">The type whose members are described.</param>
        /// <returns>
        /// The member definitions, which is empty when the type declares no reported members.
        /// </returns>
        internal static List<MemberDefinition> GenerateMemberDefinitions(Type type)
        {
            var lines = new List<MemberDefinition>();
            var members = type.GetMembers(VisibleMembers).ToList();
            members.Sort(new MemberComparer(type));

            foreach (var info in members)
            {
                var infoString = string.Empty;
                switch (info.MemberType)
                {
                    case MemberTypes.Constructor:
                        infoString = ReadableTypeOutputFactory.GetConstructorInfoString(type, info as ConstructorInfo);
                        break;
                    case MemberTypes.Event:
                        infoString = ReadableTypeOutputFactory.GetEventInfoString(type, info as EventInfo);
                        break;
                    case MemberTypes.Field:
                        infoString = ReadableTypeOutputFactory.GetFieldInfoString(type, info as FieldInfo);
                        break;
                    case MemberTypes.Method:
                        infoString = ReadableTypeOutputFactory.GetMethodInfoString(type, info as MethodInfo);
                        break;
                    case MemberTypes.Property:
                        infoString = ReadableTypeOutputFactory.GetPropertyInfoString(type, info as PropertyInfo);
                        break;
                    case MemberTypes.NestedType:
                        //DumpClassAPI(builder, info as Type);
                        break;
                    default:
                        infoString = $" {info.Name} ";
                        break;
                }

                if (!string.IsNullOrWhiteSpace(infoString))
                {
                    var attributes = ReadableTypeOutputFactory.GetCustomAttributesList(info.GetCustomAttributes(true));
                    lines.Add(new MemberDefinition(infoString, attributes));
                }
            }

            return lines;
        }

        #endregion

    }

}
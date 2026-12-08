using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reads the <c>BreakdancePublicApi</c> attributes, generic and non-generic, that mark an assembly for a Public API test.
    /// </summary>
    internal static class PublicApiAttributes
    {

        #region Fields

        /// <summary>
        /// The metadata name of <c>BreakdancePublicApiAttribute&lt;T&gt;</c>.
        /// </summary>
        public const string GenericAttributeName = NonGenericAttributeName + "`1";

        /// <summary>
        /// The metadata name of the non-generic <c>BreakdancePublicApiAttribute</c>, for .NET Framework test projects.
        /// </summary>
        public const string NonGenericAttributeName = BreakdanceNames.AssembliesNamespace + "." + AttributeName;

        /// <summary>
        /// The file extension of an assembly whose file name the compiler does not know.
        /// </summary>
        private const string AssemblyFileExtension = ".dll";

        /// <summary>
        /// The simple name both attribute forms share.
        /// </summary>
        private const string AttributeName = "BreakdancePublicApiAttribute";

        /// <summary>
        /// The name of the attribute property that selects the types the baseline covers.
        /// </summary>
        private const string FilterPropertyName = "Filter";

        #endregion

        #region Public Methods

        /// <summary>
        /// Finds the type an attribute names, when the attribute is a <c>BreakdancePublicApi</c> attribute.
        /// </summary>
        /// <param name="attribute">Any attribute.</param>
        /// <param name="isGeneric">Whether the attribute is <c>BreakdancePublicApiAttribute&lt;T&gt;</c>.</param>
        /// <returns>
        /// The type argument (generic) or the <c>typeof</c> argument (non-generic), or <see langword="null"/> when the attribute
        /// is not a <c>BreakdancePublicApi</c> attribute or its type cannot be resolved.
        /// </returns>
        public static ITypeSymbol? GetMarkedType(AttributeData attribute, out bool isGeneric)
        {
            isGeneric = false;

            // Both forms are named BreakdancePublicApiAttribute (the arity is not part of Name). The cheap name test runs first,
            // because this is called for every attribute on every type; only a match pays for the namespace string.
            if (attribute.AttributeClass is not { Name: AttributeName, ContainingType: null } attributeClass
                || attributeClass.ContainingNamespace.ToDisplayString() != BreakdanceNames.AssembliesNamespace)
            {
                return null;
            }

            isGeneric = attributeClass.IsGenericType;
            var type = isGeneric
                ? attributeClass.TypeArguments.FirstOrDefault()
                : attribute.ConstructorArguments.FirstOrDefault().Value as ITypeSymbol;

            while (type is IArrayTypeSymbol array)
            {
                type = array.ElementType;
            }

            return type is null || type.TypeKind == TypeKind.Error || type.ContainingAssembly is null ? null : type;
        }

        /// <summary>
        /// Reads a <c>BreakdancePublicApi</c> attribute into the reference it marks.
        /// </summary>
        /// <param name="attribute">The attribute.</param>
        /// <param name="markedType">The type the attribute names, from <see cref="GetMarkedType"/>.</param>
        /// <param name="compilation">The compilation the attribute is in, used to find the marked assembly's file.</param>
        /// <returns>
        /// The marked reference.
        /// </returns>
        /// <remarks>
        /// The file name comes from the metadata reference the compiler loaded the assembly from, so it is right even when the
        /// file is not named after the assembly. An unset <c>Filter</c> means every public type; one set to <see langword="null"/>
        /// is kept empty, so that BREAK3000 reports it.
        /// </remarks>
        public static PublicApiReference Read(AttributeData attribute, ITypeSymbol markedType, Compilation compilation)
        {
            var assembly = markedType.ContainingAssembly;
            var fileName = compilation.GetMetadataReference(assembly) is PortableExecutableReference { FilePath: { Length: > 0 } path }
                ? Path.GetFileName(path)
                : assembly.Identity.Name + AssemblyFileExtension;

            var filter = BreakdancePublicApiGenerator.AllTypesFilter;
            foreach (var argument in attribute.NamedArguments)
            {
                if (argument.Key == FilterPropertyName)
                {
                    filter = argument.Value.Value as string ?? string.Empty;
                    break;
                }
            }

            return new(fileName, filter, IsFromAttribute: true);
        }

        #endregion

    }

}

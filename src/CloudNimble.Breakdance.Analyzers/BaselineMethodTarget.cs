using System.Linq;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Decides whether the generated code can call a baseline generator method: whether it can see the method, create the
    /// object an instance method needs, and name the method without type arguments.
    /// </summary>
    /// <remarks>
    /// The generated call is <c>global::Type.Method(...)</c> for a static method and <c>new global::Type().Method(...)</c> for an
    /// instance method, compiled into the test assembly. A method this class rejects is left out of the generated code, so it
    /// cannot break the build a second time, and <see cref="BreakdanceBaselineAnalyzer"/> reports it: BREAK1100 when the method
    /// or a type around it is hidden from the rest of the assembly, BREAK1101 when Breakdance cannot create its type or supply
    /// its type arguments.
    /// </remarks>
    public static class BaselineMethodTarget
    {

        #region Fields

        /// <summary>
        /// The name of <c>System.Threading.Tasks.Task</c> and <c>Task&lt;T&gt;</c>.
        /// </summary>
        public const string TaskTypeName = "Task";

        /// <summary>
        /// The name of <c>System.Threading.Tasks.ValueTask</c> and <c>ValueTask&lt;T&gt;</c>.
        /// </summary>
        public const string ValueTaskTypeName = "ValueTask";

        /// <summary>
        /// The method an <c>await</c> looks for on an awaitable type.
        /// </summary>
        private const string GetAwaiterMethodName = "GetAwaiter";

        /// <summary>
        /// Writes a type with its containing types and type parameters but no namespace, such as <c>Outer.Inner&lt;T&gt;</c>.
        /// </summary>
        private static readonly SymbolDisplayFormat TypeNameFormat = new(
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters);

        #endregion

        #region Public Methods

        /// <summary>
        /// Finds why the generated code cannot call a method.
        /// </summary>
        /// <param name="method">The method marked with a baseline attribute.</param>
        /// <param name="descriptor">BREAK1100 or BREAK1101, or <see langword="null"/> when the method can be called.</param>
        /// <param name="arguments">The message arguments after the method's name, or an empty array.</param>
        /// <returns>
        /// <see langword="true"/> if the generated code can call the method; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool CanCall(IMethodSymbol method, out DiagnosticDescriptor? descriptor, out object[] arguments)
        {
            descriptor = null;
            arguments = [];

            // The generator runs this for every baseline method on every edit, so the walk allocates nothing. Each check keeps
            // the outermost type it finds, so the message names the outermost declaration that has to change.
            INamedTypeSymbol? hidden = null;
            INamedTypeSymbol? generic = null;
            for (var type = method.ContainingType; type is not null; type = type.ContainingType)
            {
                // A file-local type reports Internal, but the generated code is in another file and cannot name it.
                hidden = IsVisibleToTheAssembly(type.DeclaredAccessibility) && !type.IsFileLocal ? hidden : type;
                generic = type.IsGenericType ? type : generic;
            }

            if (hidden is not null)
            {
                descriptor = BreakdanceDiagnostics.BaselineMethodInaccessible;
                arguments = [$"its {Describe(hidden)}", hidden.IsFileLocal ? "file-local" : Keywords(hidden.DeclaredAccessibility)];
                return false;
            }

            if (!IsVisibleToTheAssembly(method.DeclaredAccessibility))
            {
                descriptor = BreakdanceDiagnostics.BaselineMethodInaccessible;
                arguments = ["the method", Keywords(method.DeclaredAccessibility)];
                return false;
            }

            var problem = FindCreationProblem(method, generic);
            if (problem is not null)
            {
                descriptor = BreakdanceDiagnostics.BaselineMethodTypeNotCreatable;
                arguments = [problem];
                return false;
            }

            return true;
        }

        /// <summary>
        /// Determines whether a type is <c>System.Threading.Tasks.Task</c>, <c>Task&lt;T&gt;</c>, <c>ValueTask</c>, or <c>ValueTask&lt;T&gt;</c>.
        /// </summary>
        /// <param name="type">The type to check.</param>
        /// <param name="name"><c>Task</c> or <c>ValueTask</c>, or <see langword="null"/> for either.</param>
        /// <returns>
        /// <see langword="true"/> if the type is one of them, matched by namespace and name rather than display text; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool IsTaskType(ITypeSymbol type, string? name = null) =>
            type is INamedTypeSymbol { Name: TaskTypeName or ValueTaskTypeName, ContainingType: null } named
            && (name is null || named.Name == name)
            && named.ContainingNamespace is { Name: "Tasks", ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } };

        /// <summary>
        /// Finds a value a method returns that the generated call throws away, for BREAK1001.
        /// </summary>
        /// <param name="method">The method marked with a baseline attribute.</param>
        /// <param name="returnType">The return type as C# writes it, or an empty string.</param>
        /// <param name="fix">The return type to use instead: <c>Task</c> for an awaitable type, otherwise <c>void</c>.</param>
        /// <returns>
        /// <see langword="true"/> if the method returns something other than <c>void</c>, <c>Task</c>, or <c>ValueTask</c>; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool ReturnsUnusedValue(IMethodSymbol method, out string returnType, out string fix)
        {
            returnType = string.Empty;
            fix = string.Empty;

            var type = method.ReturnType;
            if (method.ReturnsVoid || (IsTaskType(type) && type is INamedTypeSymbol { Arity: 0 }))
            {
                return false;
            }

            returnType = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
            fix = IsTaskType(type) || type.GetMembers(GetAwaiterMethodName).Any() ? TaskTypeName : "void";
            return true;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Names a type the way a message refers to it, such as <c>class 'Outer.Inner'</c>.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// Its kind and its name, with the containing types and type parameters.
        /// </returns>
        private static string Describe(INamedTypeSymbol type) =>
            $"{type.TypeKind.ToString().ToLowerInvariant()} '{type.ToDisplayString(TypeNameFormat)}'";

        /// <summary>
        /// Finds why Breakdance cannot create the object a method needs, or name the method without type arguments.
        /// </summary>
        /// <param name="method">The method.</param>
        /// <param name="generic">The outermost generic type that contains the method, or <see langword="null"/>.</param>
        /// <returns>
        /// The end of the BREAK1101 message, or <see langword="null"/>.
        /// </returns>
        private static string? FindCreationProblem(IMethodSymbol method, INamedTypeSymbol? generic)
        {
            if (method.IsGenericMethod)
            {
                return "the method is generic";
            }

            if (generic is not null)
            {
                return $"its {Describe(generic)} is generic";
            }

            if (method.IsStatic)
            {
                return null;
            }

            var declaringType = method.ContainingType;
            return declaringType switch
            {
                { TypeKind: TypeKind.Interface } => $"its {Describe(declaringType)} cannot be created",
                { IsAbstract: true } => $"its {Describe(declaringType)} is abstract",
                { IsReferenceType: true } when !declaringType.InstanceConstructors.Any(IsParameterlessAndVisible) =>
                    $"its {Describe(declaringType)} has no public parameterless constructor",
                _ => null,
            };
        }

        /// <summary>
        /// Determines whether <c>new Type()</c> can call a constructor from elsewhere in the assembly.
        /// </summary>
        /// <param name="constructor">The constructor.</param>
        /// <returns>
        /// <see langword="true"/> if every parameter is optional and the constructor is visible to the assembly; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsParameterlessAndVisible(IMethodSymbol constructor) =>
            IsVisibleToTheAssembly(constructor.DeclaredAccessibility) && constructor.Parameters.All(parameter => parameter.IsOptional || parameter.IsParams);

        /// <summary>
        /// Determines whether code elsewhere in the same assembly can use a member with this accessibility.
        /// </summary>
        /// <param name="accessibility">The declared accessibility.</param>
        /// <returns>
        /// <see langword="true"/> for public, internal, and protected internal; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsVisibleToTheAssembly(Accessibility accessibility) =>
            accessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;

        /// <summary>
        /// Writes an accessibility that hides a member from the rest of its assembly the way C# does.
        /// </summary>
        /// <param name="accessibility">The declared accessibility.</param>
        /// <returns>
        /// The C# keywords, such as <c>private protected</c>.
        /// </returns>
        private static string Keywords(Accessibility accessibility) => accessibility switch
        {
            Accessibility.Protected => "protected",
            Accessibility.ProtectedAndInternal => "private protected",
            _ => "private",
        };

        #endregion

    }

}

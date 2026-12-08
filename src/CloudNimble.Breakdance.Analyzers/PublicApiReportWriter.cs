using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Writes the Public API surface report of a referenced assembly from its metadata, as C# declarations.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The analyzers build against Roslyn 4.8, so features newer than C# 12 are read from the attributes and types the compiler
    /// writes into metadata, which any Roslyn can see: C# 13 params collections (<c>[ParamCollection]</c>), C# 14 extension blocks
    /// (the <c>&lt;G&gt;$</c> grouping types and <c>[ExtensionMarker]</c>), C# 14 compound assignment operators
    /// (<c>op_AdditionAssignment</c> and the like), C# 15 unions (<c>[Union]</c>) and closed classes (<c>[IsClosedType]</c>).
    /// Spec 07 describes the separate Roslyn 5.12 build to use if one of these ever cannot be read that way.
    /// </para>
    /// <para>
    /// Types are written in ordinal order of their names, members by kind and then by name, with <c>\n</c> line endings, so the
    /// same assembly always gives the same report.
    /// </para>
    /// </remarks>
    internal static class PublicApiReportWriter
    {

        #region Fields

        /// <summary>
        /// The attribute the compiler puts on a C# 15 closed class.
        /// </summary>
        private const string ClosedTypeAttributeName = "System.Runtime.CompilerServices.IsClosedTypeAttribute";

        /// <summary>
        /// The attribute the compiler puts on a member that needs a compiler feature, next to an <c>[Obsolete]</c> it adds itself.
        /// </summary>
        private const string CompilerFeatureRequiredAttributeName = "System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute";

        /// <summary>
        /// The C# 14 compound assignment operators, by the metadata name of the instance method the compiler emits for each.
        /// </summary>
        private static readonly ImmutableDictionary<string, string> CompoundAssignmentOperators = new Dictionary<string, string>
        {
            ["op_AdditionAssignment"] = "+=",
            ["op_BitwiseAndAssignment"] = "&=",
            ["op_BitwiseOrAssignment"] = "|=",
            ["op_CheckedAdditionAssignment"] = "checked +=",
            ["op_CheckedDecrementAssignment"] = "checked --",
            ["op_CheckedDivisionAssignment"] = "checked /=",
            ["op_CheckedIncrementAssignment"] = "checked ++",
            ["op_CheckedMultiplicationAssignment"] = "checked *=",
            ["op_CheckedSubtractionAssignment"] = "checked -=",
            ["op_DecrementAssignment"] = "--",
            ["op_DivisionAssignment"] = "/=",
            ["op_ExclusiveOrAssignment"] = "^=",
            ["op_IncrementAssignment"] = "++",
            ["op_LeftShiftAssignment"] = "<<=",
            ["op_ModulusAssignment"] = "%=",
            ["op_MultiplicationAssignment"] = "*=",
            ["op_RightShiftAssignment"] = ">>=",
            ["op_SubtractionAssignment"] = "-=",
            ["op_UnsignedRightShiftAssignment"] = ">>>=",
        }.ToImmutableDictionary(StringComparer.Ordinal);

        /// <summary>
        /// The prefix of the nested type the compiler emits for each group of C# 14 extension blocks.
        /// </summary>
        private const string ExtensionGroupingPrefix = "<G>$";

        /// <summary>
        /// The attribute that ties an extension member to the marker type that holds its receiver.
        /// </summary>
        private const string ExtensionMarkerAttributeName = "System.Runtime.CompilerServices.ExtensionMarkerAttribute";

        /// <summary>
        /// The method of an extension marker type whose one parameter is the extension block's receiver.
        /// </summary>
        private const string ExtensionMarkerMethodName = "<Extension>$";

        /// <summary>
        /// The prefix of the nested type the compiler emits for each C# 14 extension block's receiver.
        /// </summary>
        private const string ExtensionMarkerPrefix = "<M>$";

        /// <summary>
        /// Attributes the report leaves out: those the compiler writes to encode a language feature, which the report shows as the
        /// feature, and those that describe tooling rather than the API.
        /// </summary>
        /// <remarks>
        /// An explicit list, not the whole <c>System.Runtime.CompilerServices</c> namespace: attributes such as
        /// <c>[OverloadResolutionPriority]</c>, <c>[CollectionBuilder]</c>, <c>[InlineArray]</c> and <c>[AsyncMethodBuilder]</c> live
        /// there too, and changing them breaks callers, so the report keeps them.
        /// </remarks>
        private static readonly ImmutableHashSet<string> HiddenAttributes = ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "System.Runtime.CompilerServices.AsyncIteratorStateMachineAttribute",
            "System.Runtime.CompilerServices.AsyncStateMachineAttribute",
            "System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute",
            "System.Runtime.CompilerServices.CompilerGeneratedAttribute",
            "System.Runtime.CompilerServices.DateTimeConstantAttribute",
            "System.Runtime.CompilerServices.DecimalConstantAttribute",
            "System.Runtime.CompilerServices.DynamicAttribute",
            "System.Runtime.CompilerServices.ExtensionAttribute",
            "System.Runtime.CompilerServices.ExtensionMarkerAttribute",
            "System.Runtime.CompilerServices.FixedBufferAttribute",
            "System.Runtime.CompilerServices.IsByRefLikeAttribute",
            "System.Runtime.CompilerServices.IsClosedTypeAttribute",
            "System.Runtime.CompilerServices.IsReadOnlyAttribute",
            "System.Runtime.CompilerServices.IsUnmanagedAttribute",
            "System.Runtime.CompilerServices.IteratorStateMachineAttribute",
            "System.Runtime.CompilerServices.NativeIntegerAttribute",
            "System.Runtime.CompilerServices.NullableAttribute",
            "System.Runtime.CompilerServices.NullableContextAttribute",
            "System.Runtime.CompilerServices.NullablePublicOnlyAttribute",
            "System.Runtime.CompilerServices.ParamCollectionAttribute",
            "System.Runtime.CompilerServices.PreserveBaseOverridesAttribute",
            "System.Runtime.CompilerServices.RefSafetyRulesAttribute",
            "System.Runtime.CompilerServices.RequiredMemberAttribute",
            "System.Runtime.CompilerServices.RequiresLocationAttribute",
            "System.Runtime.CompilerServices.ScopedRefAttribute",
            "System.Runtime.CompilerServices.SkipLocalsInitAttribute",
            "System.Runtime.CompilerServices.TupleElementNamesAttribute",
            "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute",
            "System.Diagnostics.DebuggerBrowsableAttribute",
            "System.Diagnostics.DebuggerHiddenAttribute",
            "System.Diagnostics.DebuggerNonUserCodeAttribute",
            "System.Diagnostics.DebuggerStepThroughAttribute",
            "System.ParamArrayAttribute",
            "System.Reflection.DefaultMemberAttribute",
            "System.Runtime.TargetedPatchingOptOutAttribute");

        /// <summary>
        /// The interface every C# 15 union declaration implements.
        /// </summary>
        private const string IUnionName = "System.Runtime.CompilerServices.IUnion";

        /// <summary>
        /// Writes members as C# declarations, without the type that contains them.
        /// </summary>
        private static readonly SymbolDisplayFormat MemberFormat = new(
            globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints | SymbolDisplayGenericsOptions.IncludeVariance,
            memberOptions: SymbolDisplayMemberOptions.IncludeAccessibility | SymbolDisplayMemberOptions.IncludeModifiers | SymbolDisplayMemberOptions.IncludeParameters
                | SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeConstantValue | SymbolDisplayMemberOptions.IncludeRef,
            delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
            extensionMethodStyle: SymbolDisplayExtensionMethodStyle.StaticMethod,
            parameterOptions: ParameterOptions,
            propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
            kindOptions: SymbolDisplayKindOptions.IncludeMemberKeyword,
            miscellaneousOptions: MiscellaneousOptions);

        /// <summary>
        /// The options every format uses: keywords for special types, <c>?</c> for nullable references, escaped identifiers.
        /// </summary>
        private const SymbolDisplayMiscellaneousOptions MiscellaneousOptions = SymbolDisplayMiscellaneousOptions.UseSpecialTypes
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers;

        /// <summary>
        /// The attribute the compiler adds, with <c>[CompilerFeatureRequired]</c>, to constructors of types with required members.
        /// </summary>
        private const string ObsoleteAttributeName = "System.ObsoleteAttribute";

        /// <summary>
        /// The attribute the compiler puts on a C# 13 params collection parameter.
        /// </summary>
        private const string ParamCollectionAttributeName = "System.Runtime.CompilerServices.ParamCollectionAttribute";

        /// <summary>
        /// Writes one parameter as C# declares it.
        /// </summary>
        private static readonly SymbolDisplayFormat ParameterFormat = MemberFormat.WithParameterOptions(ParameterOptions);

        /// <summary>
        /// The parameter options every format uses: modifiers, type, name, default value and <c>this</c>.
        /// </summary>
        private const SymbolDisplayParameterOptions ParameterOptions = SymbolDisplayParameterOptions.IncludeModifiers | SymbolDisplayParameterOptions.IncludeType
            | SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeExtensionThis
            | SymbolDisplayParameterOptions.IncludeParamsRefOut;

        /// <summary>
        /// Matches the type parameters the compiler renames to <c>$T0</c>, <c>$T1</c> in an extension grouping type.
        /// </summary>
        private static readonly Regex RenamedTypeParameter = new(@"\$T(\d+)", RegexOptions.CultureInvariant);

        /// <summary>
        /// The line written above and below the report's header.
        /// </summary>
        private const string Separator = "------------------------------------------------------------";

        /// <summary>
        /// Writes a type's name with its namespace, containing types and type parameters, and its constraints.
        /// </summary>
        private static readonly SymbolDisplayFormat TypeConstraintsFormat = new(
            globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints | SymbolDisplayGenericsOptions.IncludeVariance,
            miscellaneousOptions: MiscellaneousOptions);

        /// <summary>
        /// Writes a type's name with its namespace, containing types and type parameters.
        /// </summary>
        private static readonly SymbolDisplayFormat TypeNameFormat = new(
            globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeVariance,
            miscellaneousOptions: MiscellaneousOptions);

        /// <summary>
        /// The attribute that makes a type a C# 15 union type.
        /// </summary>
        private const string UnionAttributeName = "System.Runtime.CompilerServices.UnionAttribute";

        #endregion

        #region Internal Methods

        /// <summary>
        /// Writes the report for the public types of an assembly that a filter selects.
        /// </summary>
        /// <param name="assembly">The assembly, read from metadata.</param>
        /// <param name="assemblyFileName">The assembly's file name, written as the report's header.</param>
        /// <param name="filter">
        /// <c>Assembly</c> for every type, or comma-separated metadata type names where <c>*</c> matches any characters, as
        /// <c>PublicApiBaselineHelpers.GetReport</c> accepts. A valid filter, as <see cref="BreakdancePublicApiGenerator.ValidateFilter"/> checks.
        /// </param>
        /// <returns>
        /// The report, or an empty string when the filter selects no public type.
        /// </returns>
        internal static string Write(IAssemblySymbol assembly, string assemblyFileName, string filter)
        {
            var selects = CreateTypeFilter(filter);
            var types = GetTypes(assembly.GlobalNamespace)
                .Where(type => IsVisible(type) && IsSpeakable(type.Name) && selects(GetMetadataFullName(type)))
                .Select(type => (Type: type, Name: type.ToDisplayString(TypeNameFormat)))
                .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                .ToList();

            if (types.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            sb.Append(Separator).Append('\n').Append(assemblyFileName).Append('\n').Append(Separator).Append("\n\n");

            foreach (var (type, _) in types)
            {
                WriteType(sb, type);
            }

            return sb.ToString();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Turns a filter into a predicate over metadata type names, such as <c>MyLib.Outer+Inner</c> or <c>MyLib.Box`1</c>.
        /// </summary>
        /// <param name="filter">The filter; see <see cref="Write"/>.</param>
        /// <returns>
        /// The predicate.
        /// </returns>
        private static Func<string, bool> CreateTypeFilter(string filter)
        {
            if (string.Equals(filter.Trim(), BreakdancePublicApiGenerator.AllTypesFilter, StringComparison.OrdinalIgnoreCase))
            {
                return static _ => true;
            }

            var entries = filter.Split(',').Select(entry => Regex.Escape(entry.Trim()).Replace(@"\*", ".*"));
            var pattern = new Regex("^(?:" + string.Join("|", entries) + ")$", RegexOptions.CultureInvariant);
            return pattern.IsMatch;
        }

        /// <summary>
        /// Finds the implementation the compiler emits on the containing static class for an extension member.
        /// </summary>
        /// <param name="extensionClass">The static class that declares the extension blocks.</param>
        /// <param name="grouping">The grouping type that holds the member.</param>
        /// <param name="member">The extension member: a method or accessor.</param>
        /// <returns>
        /// The implementation, or <see langword="null"/> when none matches.
        /// </returns>
        /// <remarks>
        /// The implementation has the member's name, the grouping's type parameters followed by the member's, and its parameters:
        /// for an instance member, the receiver first. Parameter types are compared with type parameters replaced by their
        /// position, so an overload or a classic extension method with the same name and parameter count is never taken for it.
        /// </remarks>
        private static IMethodSymbol? FindImplementation(INamedTypeSymbol extensionClass, INamedTypeSymbol grouping, IMethodSymbol member)
        {
            var receiver = GetReceiver(grouping, member);
            var expected = (member.IsStatic || receiver is null ? [] : new[] { GetTypeKey(receiver.Type, grouping, implementation: null) })
                .Concat(member.Parameters.Select(parameter => GetTypeKey(parameter.Type, grouping, implementation: null)))
                .ToList();

            return extensionClass.GetMembers(member.Name).OfType<IMethodSymbol>().FirstOrDefault(candidate =>
                candidate.IsStatic
                && candidate.Arity == grouping.Arity + member.Arity
                && candidate.Parameters.Select(parameter => GetTypeKey(parameter.Type, grouping, candidate)).SequenceEqual(expected));
        }

        /// <summary>
        /// Writes an attribute as C#, with its arguments.
        /// </summary>
        /// <param name="attribute">The attribute.</param>
        /// <returns>
        /// The attribute, such as <c>[System.ObsoleteAttribute("Use Bar.")]</c>.
        /// </returns>
        private static string FormatAttribute(AttributeData attribute)
        {
            var arguments = attribute.ConstructorArguments.Select(argument => argument.ToCSharpString())
                .Concat(attribute.NamedArguments.Select(argument => $"{argument.Key} = {argument.Value.ToCSharpString()}"))
                .ToList();

            var name = attribute.AttributeClass!.ToDisplayString(TypeNameFormat);
            return arguments.Count == 0 ? $"[{name}]" : $"[{name}({string.Join(", ", arguments)})]";
        }

        /// <summary>
        /// Writes a member as C# declares it, with the features Roslyn 4.8 does not know shown as their source.
        /// </summary>
        /// <param name="member">The member.</param>
        /// <returns>
        /// The declaration.
        /// </returns>
        private static string FormatMember(ISymbol member)
        {
            var text = member.ToDisplayString(MemberFormat);

            if (member is IMethodSymbol { IsStatic: false } instanceMethod && CompoundAssignmentOperators.TryGetValue(instanceMethod.Name, out var compoundOperator))
            {
                text = text.Replace($" {instanceMethod.Name}(", $" operator {compoundOperator}(");
            }

            var parameters = member switch
            {
                IMethodSymbol method => method.Parameters,
                IPropertySymbol property => property.Parameters,
                _ => ImmutableArray<IParameterSymbol>.Empty,
            };

            // Roslyn writes most parameters as C# does; replace only the ones FormatParameter can write differently.
            foreach (var parameter in parameters.Where(NeedsRewriting))
            {
                var shown = parameter.ToDisplayString(ParameterFormat);
                var formatted = FormatParameter(parameter);
                var index = formatted == shown ? -1 : text.IndexOf(shown, StringComparison.Ordinal);
                if (index >= 0)
                {
                    text = text.Substring(0, index) + formatted + text.Substring(index + shown.Length);
                }
            }

            return text;
        }

        /// <summary>
        /// Writes a parameter as C# declares it: its attributes first, <c>params</c> on a C# 13 params collection in place of the
        /// <c>scoped</c> it implies, and an enum default value qualified with its type.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <returns>
        /// The declaration, such as <c>[System.Diagnostics.CodeAnalysis.NotNullWhenAttribute(true)] out string? value</c>.
        /// </returns>
        private static string FormatParameter(IParameterSymbol parameter)
        {
            var attributes = string.Concat(GetAttributes(parameter).Select(attribute => attribute + " "));
            return attributes + FormatParameterWithoutAttributes(parameter);
        }

        /// <summary>
        /// Writes a parameter as C# declares it, without its attributes: <c>params</c> on a C# 13 params collection in place of the
        /// <c>scoped</c> it implies, and an enum default value qualified with its type.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <returns>
        /// The declaration.
        /// </returns>
        private static string FormatParameterWithoutAttributes(IParameterSymbol parameter)
        {
            var text = parameter.ToDisplayString(ParameterFormat);

            // Roslyn writes an enum default as the bare member name, such as 'Large'; C# needs 'MyLib.Size.Large'.
            if (HasEnumDefault(parameter, out var parameterType))
            {
                var separator = text.LastIndexOf(" = ", StringComparison.Ordinal);
                var shownValue = separator >= 0 ? text.Substring(separator + 3) : string.Empty;
                if (parameterType.GetMembers(shownValue).Any(member => member is IFieldSymbol { HasConstantValue: true }))
                {
                    text = $"{text.Substring(0, separator)} = {parameterType.ToDisplayString(TypeNameFormat)}.{shownValue}";
                }
            }

            if (!IsParamsCollection(parameter))
            {
                return text;
            }

            const string Scoped = "scoped ";
            return "params " + (text.StartsWith(Scoped, StringComparison.Ordinal) ? text.Substring(Scoped.Length) : text);
        }

        /// <summary>
        /// Gets the C# keywords for an accessibility the report includes.
        /// </summary>
        /// <param name="accessibility">The accessibility.</param>
        /// <returns>
        /// <c>public</c>, <c>protected</c>, or <c>protected internal</c>.
        /// </returns>
        private static string GetAccessibility(Accessibility accessibility) => accessibility switch
        {
            Accessibility.Protected => "protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            _ => "public",
        };

        /// <summary>
        /// Gets the attributes of a symbol that belong in the report.
        /// </summary>
        /// <param name="symbol">The type, member or parameter.</param>
        /// <param name="keepUnionAttribute">Whether to keep <c>[Union]</c>, on a union type not written as a <c>union</c> declaration.</param>
        /// <returns>
        /// The attributes, in ordinal order.
        /// </returns>
        /// <remarks>
        /// Attributes the compiler writes to encode a language feature are left out, because the report shows the feature. So is the
        /// <c>[Obsolete]</c> the compiler adds, with <c>[CompilerFeatureRequired]</c>, to constructors of types with required members.
        /// </remarks>
        private static IEnumerable<string> GetAttributes(ISymbol symbol, bool keepUnionAttribute = false) =>
            SelectReported(symbol.GetAttributes(), keepUnionAttribute).Select(FormatAttribute).OrderBy(text => text, StringComparer.Ordinal);

        /// <summary>
        /// Gets the constraint clauses of a type: the part of its display after its name.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// The clauses with a leading space, such as <c> where T : class</c>, or an empty string.
        /// </returns>
        private static string GetConstraints(INamedTypeSymbol type)
        {
            var withConstraints = type.ToDisplayString(TypeConstraintsFormat);
            var withoutConstraints = type.ToDisplayString(TypeNameFormat);
            return withConstraints.Length > withoutConstraints.Length ? withConstraints.Substring(withoutConstraints.Length) : string.Empty;
        }

        /// <summary>
        /// Writes the declaration line of a type: accessibility, modifiers, kind, name, base list and constraints.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <param name="isUnion">Whether the type is a union declaration, written as <c>union</c>.</param>
        /// <returns>
        /// The declaration.
        /// </returns>
        /// <remarks>
        /// A <c>record struct</c> is written as a <c>struct</c>: unlike a record class, which has a <c>&lt;Clone&gt;$</c> method,
        /// nothing in metadata marks it.
        /// </remarks>
        private static string GetDeclaration(INamedTypeSymbol type, bool isUnion)
        {
            var name = type.ToDisplayString(TypeNameFormat);
            var accessibility = GetAccessibility(type.DeclaredAccessibility);

            if (type.TypeKind == TypeKind.Delegate && type.DelegateInvokeMethod is { } invoke)
            {
                var parameters = string.Join(", ", invoke.Parameters.Select(FormatParameter));
                return $"{accessibility} delegate {invoke.ReturnType.ToDisplayString(MemberFormat)} {name}({parameters}){GetConstraints(type)}";
            }

            var modifiers = new List<string>();
            var keyword = type.TypeKind switch
            {
                TypeKind.Enum => "enum",
                TypeKind.Interface => "interface",
                TypeKind.Struct when isUnion => "union",
                TypeKind.Struct when type.IsRecord => "record struct",
                TypeKind.Struct => "struct",
                _ when type.IsRecord => "record",
                _ => "class",
            };

            if (type.TypeKind == TypeKind.Class)
            {
                if (type.IsStatic)
                {
                    modifiers.Add("static");
                }
                else if (HasAttribute(type, ClosedTypeAttributeName))
                {
                    modifiers.Add("closed");
                }
                else if (type.IsAbstract)
                {
                    modifiers.Add("abstract");
                }
                else if (type.IsSealed)
                {
                    modifiers.Add("sealed");
                }
            }
            else if (type.TypeKind == TypeKind.Struct && !isUnion)
            {
                if (type.IsReadOnly)
                {
                    modifiers.Add("readonly");
                }

                if (type.IsRefLikeType)
                {
                    modifiers.Add("ref");
                }
            }

            var declaration = new StringBuilder(accessibility);
            foreach (var modifier in modifiers)
            {
                declaration.Append(' ').Append(modifier);
            }

            declaration.Append(' ').Append(keyword).Append(' ').Append(name);

            if (isUnion)
            {
                declaration.Append('(').Append(string.Join(", ", GetUnionCaseTypes(type).Select(caseType => caseType.ToDisplayString(MemberFormat)))).Append(')');
            }

            var baseTypes = new List<string>();
            if (type.TypeKind == TypeKind.Enum)
            {
                if (type.EnumUnderlyingType is { SpecialType: not SpecialType.System_Int32 } underlying)
                {
                    baseTypes.Add(underlying.ToDisplayString(MemberFormat));
                }
            }
            else
            {
                if (type.TypeKind == TypeKind.Class && type.BaseType is { SpecialType: not SpecialType.System_Object } baseType)
                {
                    baseTypes.Add(baseType.ToDisplayString(MemberFormat));
                }

                baseTypes.AddRange(type.Interfaces
                    .Where(implemented => !(isUnion && GetFullName(implemented) == IUnionName) && !IsRecordEquatable(type, implemented))
                    .Select(implemented => implemented.ToDisplayString(MemberFormat))
                    .OrderBy(text => text, StringComparer.Ordinal));
            }

            if (baseTypes.Count > 0)
            {
                declaration.Append(" : ").Append(string.Join(", ", baseTypes));
            }

            declaration.Append(GetConstraints(type));
            return declaration.ToString();
        }

        /// <summary>
        /// Gets the full metadata name of a type without its arity, such as <c>System.ObsoleteAttribute</c>.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// The name.
        /// </returns>
        private static string GetFullName(INamedTypeSymbol type) =>
            type.ContainingNamespace is { IsGlobalNamespace: false } ns ? $"{ns.ToDisplayString()}.{type.Name}" : type.Name;

        /// <summary>
        /// Gets where a kind of member is written: fields, constructors, properties, events, methods, then operators.
        /// </summary>
        /// <param name="member">The member.</param>
        /// <returns>
        /// The order of its kind.
        /// </returns>
        private static int GetKindOrder(ISymbol member) => member switch
        {
            IFieldSymbol => 0,
            IMethodSymbol { MethodKind: MethodKind.Constructor } => 1,
            IPropertySymbol => 2,
            IEventSymbol => 3,
            IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion } => 5,
            IMethodSymbol method when !method.IsStatic && CompoundAssignmentOperators.ContainsKey(method.Name) => 5,
            _ => 4,
        };

        /// <summary>
        /// Gets the name of the extension marker type an extension member's <c>[ExtensionMarker]</c> names.
        /// </summary>
        /// <param name="member">The member of an extension grouping type.</param>
        /// <returns>
        /// The marker type's name, or <see langword="null"/> when the member has none.
        /// </returns>
        private static string? GetMarkerName(ISymbol member) =>
            member.GetAttributes()
                .FirstOrDefault(attribute => attribute.AttributeClass is { } attributeClass && GetFullName(attributeClass) == ExtensionMarkerAttributeName)?
                .ConstructorArguments.FirstOrDefault().Value as string;

        /// <summary>
        /// Gets the attribute lines written above a member: its own attributes, then a method's return attributes.
        /// </summary>
        /// <param name="member">The member.</param>
        /// <returns>
        /// The attributes, each group in ordinal order.
        /// </returns>
        private static IEnumerable<string> GetMemberAttributes(ISymbol member) =>
            member is IMethodSymbol method ? GetAttributes(member).Concat(GetReturnAttributes(method)) : GetAttributes(member);

        /// <summary>
        /// Gets the members of a type that belong in the report, in report order.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <param name="hidden">Methods to leave out: the implementations of the type's extension members.</param>
        /// <returns>
        /// The members, each with its declaration, formatted once.
        /// </returns>
        /// <remarks>
        /// An enum's members are written in order of their values, as they are usually declared.
        /// </remarks>
        private static IEnumerable<(ISymbol Member, string Text)> GetMembers(INamedTypeSymbol type, ISet<IMethodSymbol> hidden) =>
            type.GetMembers()
                .Where(member => member is not INamedTypeSymbol && IsVisible(member) && IsReported(member) && !(member is IMethodSymbol method && hidden.Contains(method)))
                .Select(member => (Member: member, Text: FormatMember(member)))
                .OrderBy(entry => GetKindOrder(entry.Member))
                .ThenBy(entry => type.TypeKind == TypeKind.Enum && entry.Member is IFieldSymbol { ConstantValue: { } value } ? Convert.ToDecimal(value, CultureInfo.InvariantCulture) : 0m)
                .ThenBy(entry => entry.Member.Name, StringComparer.Ordinal)
                .ThenBy(entry => entry.Text, StringComparer.Ordinal);

        /// <summary>
        /// Gets the metadata name a filter matches, as <c>Type.FullName</c> gives it: <c>MyLib.Outer+Inner</c>, <c>MyLib.Box`1</c>.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// The name.
        /// </returns>
        private static string GetMetadataFullName(INamedTypeSymbol type)
        {
            if (type.ContainingType is { } containing)
            {
                return $"{GetMetadataFullName(containing)}+{type.MetadataName}";
            }

            return type.ContainingNamespace is { IsGlobalNamespace: false } ns ? $"{ns.ToDisplayString()}.{type.MetadataName}" : type.MetadataName;
        }

        /// <summary>
        /// Gets the receiver of the extension block an extension member belongs to: the parameter of its marker type's
        /// <c>&lt;Extension&gt;$</c> method.
        /// </summary>
        /// <param name="grouping">The grouping type that holds the member.</param>
        /// <param name="member">The extension member.</param>
        /// <returns>
        /// The receiver, or <see langword="null"/> when the member names no marker.
        /// </returns>
        private static IParameterSymbol? GetReceiver(INamedTypeSymbol grouping, ISymbol member) =>
            GetMarkerName(member) is { } markerName
                ? grouping.GetTypeMembers(markerName).FirstOrDefault()?.GetMembers(ExtensionMarkerMethodName).OfType<IMethodSymbol>().FirstOrDefault()?.Parameters.FirstOrDefault()
                : null;

        /// <summary>
        /// Gets the attributes on a method's return value that belong in the report, written with the <c>return:</c> target.
        /// </summary>
        /// <param name="method">The method, or a delegate's <c>Invoke</c> method.</param>
        /// <returns>
        /// The attributes, such as <c>[return: System.Diagnostics.CodeAnalysis.NotNullAttribute]</c>, in ordinal order.
        /// </returns>
        private static IEnumerable<string> GetReturnAttributes(IMethodSymbol method) =>
            SelectReported(method.GetReturnTypeAttributes(), keepUnionAttribute: false)
                .Select(attribute => "[return: " + FormatAttribute(attribute).Substring(1))
                .OrderBy(text => text, StringComparer.Ordinal);

        /// <summary>
        /// Gets a key for a type that is the same for an extension member's parameter and its implementation's, whatever the
        /// compiler named their type parameters.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <param name="grouping">The grouping type of the extension member.</param>
        /// <param name="implementation">
        /// The implementation candidate the type belongs to, whose first type parameters are the grouping's; <see langword="null"/>
        /// for a type on the grouping side.
        /// </param>
        /// <returns>
        /// The key: <c>!0</c> for the block's first type parameter, <c>!!0</c> for the member's, metadata names for the rest.
        /// </returns>
        private static string GetTypeKey(ITypeSymbol type, INamedTypeSymbol grouping, IMethodSymbol? implementation) => type switch
        {
            ITypeParameterSymbol parameter when implementation is not null && SymbolEqualityComparer.Default.Equals(parameter.DeclaringMethod, implementation) =>
                parameter.Ordinal < grouping.Arity ? $"!{parameter.Ordinal}" : $"!!{parameter.Ordinal - grouping.Arity}",
            ITypeParameterSymbol parameter => parameter.TypeParameterKind == TypeParameterKind.Method ? $"!!{parameter.Ordinal}" : $"!{parameter.Ordinal}",
            IArrayTypeSymbol array => $"{GetTypeKey(array.ElementType, grouping, implementation)}[{new string(',', array.Rank - 1)}]",
            IPointerTypeSymbol pointer => $"{GetTypeKey(pointer.PointedAtType, grouping, implementation)}*",
            INamedTypeSymbol { IsGenericType: true } generic =>
                $"{GetMetadataFullName(generic.OriginalDefinition)}<{string.Join(",", generic.TypeArguments.Select(argument => GetTypeKey(argument, grouping, implementation)))}>",
            INamedTypeSymbol named => GetMetadataFullName(named),
            _ => type.ToDisplayString(),
        };

        /// <summary>
        /// Gets every type in a namespace and its nested namespaces and types.
        /// </summary>
        /// <param name="ns">The namespace.</param>
        /// <returns>
        /// The types.
        /// </returns>
        private static IEnumerable<INamedTypeSymbol> GetTypes(INamespaceOrTypeSymbol ns)
        {
            foreach (var type in ns.GetTypeMembers())
            {
                yield return type;
                foreach (var nested in GetTypes(type))
                {
                    yield return nested;
                }
            }

            if (ns is INamespaceSymbol namespaceSymbol)
            {
                foreach (var child in namespaceSymbol.GetNamespaceMembers())
                {
                    foreach (var type in GetTypes(child))
                    {
                        yield return type;
                    }
                }
            }
        }

        /// <summary>
        /// Gets the case types of a union declaration: the parameter types of its public one-parameter constructors.
        /// </summary>
        /// <param name="type">The union type.</param>
        /// <returns>
        /// The case types, in declaration order.
        /// </returns>
        private static IEnumerable<ITypeSymbol> GetUnionCaseTypes(INamedTypeSymbol type) =>
            type.InstanceConstructors
                .Where(constructor => constructor.DeclaredAccessibility == Accessibility.Public && constructor.Parameters.Length == 1)
                .Select(constructor => constructor.Parameters[0].Type);

        /// <summary>
        /// Determines whether a symbol carries an attribute.
        /// </summary>
        /// <param name="symbol">The symbol.</param>
        /// <param name="attributeName">The attribute's full name.</param>
        /// <returns>
        /// <see langword="true"/> if it does; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasAttribute(ISymbol symbol, string attributeName) =>
            symbol.GetAttributes().Any(attribute => attribute.AttributeClass is { } attributeClass && GetFullName(attributeClass) == attributeName);

        /// <summary>
        /// Determines whether a parameter has a non-null default value of an enum type, or of a nullable enum type.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <param name="enumType">The enum type, when it does.</param>
        /// <returns>
        /// <see langword="true"/> if it does; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasEnumDefault(IParameterSymbol parameter, out ITypeSymbol enumType)
        {
            enumType = parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : parameter.Type;
            return parameter.HasExplicitDefaultValue && parameter.ExplicitDefaultValue is not null && enumType.TypeKind == TypeKind.Enum;
        }

        /// <summary>
        /// Determines whether a parameter is a C# 13 params collection, which Roslyn 4.8 does not report as <c>params</c>.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <returns>
        /// <see langword="true"/> if it is; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsParamsCollection(IParameterSymbol parameter) =>
            !parameter.IsParams && HasAttribute(parameter, ParamCollectionAttributeName);

        /// <summary>
        /// Determines whether an interface is the <c>IEquatable&lt;T&gt;</c> of itself that the compiler implements for every record.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <param name="implemented">An interface the type implements.</param>
        /// <returns>
        /// <see langword="true"/> if it is; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsRecordEquatable(INamedTypeSymbol type, INamedTypeSymbol implemented) =>
            type.IsRecord
            && GetFullName(implemented) == "System.IEquatable"
            && implemented.TypeArguments.Length == 1
            && SymbolEqualityComparer.Default.Equals(implemented.TypeArguments[0], type);

        /// <summary>
        /// Determines whether a member belongs in the report: accessors, compiler-generated members, static constructors, and the parameterless
        /// constructors Roslyn synthesizes for structs and enums do not.
        /// </summary>
        /// <param name="member">The member.</param>
        /// <returns>
        /// <see langword="true"/> if it does; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsReported(ISymbol member) => !member.IsImplicitlyDeclared && member switch
        {
            IMethodSymbol { MethodKind: MethodKind.Constructor } => true,
            IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion } => true,
            IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.DelegateInvoke } method => IsSpeakable(method.Name),
            IMethodSymbol => false,
            IFieldSymbol field => IsSpeakable(field.Name),
            _ => IsSpeakable(member.Name) || member is IPropertySymbol { IsIndexer: true },
        };

        /// <summary>
        /// Determines whether a name can be written in C#: compiler-generated names contain <c>&lt;</c> or <c>$</c>.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>
        /// <see langword="true"/> if it can; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsSpeakable(string name) => name.IndexOf('<') < 0 && name.IndexOf('$') < 0;

        /// <summary>
        /// Determines whether a type or member can be used from outside its assembly: public or protected, in types that are too.
        /// </summary>
        /// <param name="symbol">The type or member.</param>
        /// <returns>
        /// <see langword="true"/> if it can; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsVisible(ISymbol symbol)
        {
            for (var current = symbol; current is not null and not INamespaceSymbol; current = current.ContainingSymbol)
            {
                if (current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Determines whether <see cref="FormatParameter"/> can write a parameter differently from Roslyn: an enum default value, a C# 13
        /// params collection, or attributes the report shows.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <returns>
        /// <see langword="true"/> if it can; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool NeedsRewriting(IParameterSymbol parameter) =>
            HasEnumDefault(parameter, out _) || IsParamsCollection(parameter) || SelectReported(parameter.GetAttributes(), keepUnionAttribute: false).Any();

        /// <summary>
        /// Selects the attributes the report shows, leaving out those the compiler writes to encode a language feature.
        /// </summary>
        /// <param name="attributes">The attributes of a type, member, parameter or return value.</param>
        /// <param name="keepUnionAttribute">Whether to keep <c>[Union]</c>, on a union type not written as a <c>union</c> declaration.</param>
        /// <returns>
        /// The attributes to show, in their declared order.
        /// </returns>
        private static IEnumerable<AttributeData> SelectReported(ImmutableArray<AttributeData> attributes, bool keepUnionAttribute)
        {
            var known = attributes.Where(attribute => attribute.AttributeClass is not null).ToList();
            var requiresFeature = known.Any(attribute => GetFullName(attribute.AttributeClass!) == CompilerFeatureRequiredAttributeName);

            return known.Where(attribute =>
            {
                var name = GetFullName(attribute.AttributeClass!);
                return name == UnionAttributeName
                    ? keepUnionAttribute
                    : !HiddenAttributes.Contains(name) && !(requiresFeature && name == ObsoleteAttributeName);
            });
        }

        /// <summary>
        /// Writes the C# 14 extension blocks a static class declares, as <c>extension&lt;T&gt;(Receiver receiver)</c> blocks.
        /// </summary>
        /// <param name="sb">The report.</param>
        /// <param name="extensionClass">The static class.</param>
        /// <param name="groupings">The class's extension grouping types.</param>
        private static void WriteExtensionBlocks(StringBuilder sb, INamedTypeSymbol extensionClass, IEnumerable<INamedTypeSymbol> groupings)
        {
            var blocks = new List<(string Header, List<string> Members)>();

            foreach (var grouping in groupings)
            {
                foreach (var marker in grouping.GetTypeMembers().Where(type => type.Name.StartsWith(ExtensionMarkerPrefix, StringComparison.Ordinal)))
                {
                    var members = grouping.GetMembers()
                        .Where(member => member is not INamedTypeSymbol && IsVisible(member) && GetMarkerName(member) == marker.Name)
                        .ToList();

                    // The compiler renames the grouping's type parameters; the implementation methods keep the names the source used.
                    var implementation = members.OfType<IMethodSymbol>().Select(method => FindImplementation(extensionClass, grouping, method)).FirstOrDefault(found => found is not null);
                    var names = implementation?.TypeParameters.Take(grouping.Arity).Select(parameter => parameter.Name).ToList()
                        ?? grouping.TypeParameters.Select(parameter => parameter.Name).ToList();
                    string Rename(string text) => RenamedTypeParameter.Replace(text, match => int.TryParse(match.Groups[1].Value, out var i) && i < names.Count ? names[i] : match.Value);

                    var receiver = marker.GetMembers(ExtensionMarkerMethodName).OfType<IMethodSymbol>().FirstOrDefault()?.Parameters.FirstOrDefault();
                    var typeParameters = names.Count > 0 ? $"<{string.Join(", ", names)}>" : string.Empty;
                    var header = Rename($"extension{typeParameters}({(receiver is null ? string.Empty : FormatParameter(receiver))}){GetConstraints(grouping)}");

                    var memberLines = members
                        .Where(member => IsReported(member) || member is IPropertySymbol)
                        .Where(member => member is not IMethodSymbol { MethodKind: not MethodKind.Ordinary })
                        .Select(member => (Member: member, Text: Rename(FormatMember(member))))
                        .OrderBy(entry => GetKindOrder(entry.Member))
                        .ThenBy(entry => entry.Member.Name, StringComparer.Ordinal)
                        .ThenBy(entry => entry.Text, StringComparer.Ordinal)
                        .Select(entry => string.Concat(GetMemberAttributes(entry.Member).Select(attribute => Rename(attribute) + "\n")) + entry.Text)
                        .ToList();

                    blocks.Add((header, memberLines));
                }
            }

            foreach (var (header, members) in blocks.OrderBy(block => block.Header, StringComparer.Ordinal))
            {
                sb.Append('\t').Append(header).Append("\n\t{\n\n");
                foreach (var member in members)
                {
                    // A member's attribute lines come before its declaration, each indented like it.
                    foreach (var line in member.Split('\n'))
                    {
                        sb.Append("\t\t").Append(line).Append('\n');
                    }

                    sb.Append('\n');
                }

                sb.Append("\t}\n\n");
            }
        }

        /// <summary>
        /// Writes one type: its attributes, declaration, members and extension blocks.
        /// </summary>
        /// <param name="sb">The report.</param>
        /// <param name="type">The type.</param>
        private static void WriteType(StringBuilder sb, INamedTypeSymbol type)
        {
            var isUnion = type.TypeKind == TypeKind.Struct && HasAttribute(type, UnionAttributeName);

            foreach (var attribute in GetAttributes(type, keepUnionAttribute: !isUnion))
            {
                sb.Append(attribute).Append('\n');
            }

            if (type.TypeKind == TypeKind.Delegate && type.DelegateInvokeMethod is { } invoke)
            {
                foreach (var attribute in GetReturnAttributes(invoke))
                {
                    sb.Append(attribute).Append('\n');
                }
            }

            sb.Append(GetDeclaration(type, isUnion)).Append('\n');
            if (type.TypeKind == TypeKind.Delegate)
            {
                sb.Append('\n');
                return;
            }

            sb.Append("{\n\n");

            var groupings = type.IsStatic
                ? type.GetTypeMembers().Where(nested => nested.Name.StartsWith(ExtensionGroupingPrefix, StringComparison.Ordinal)).ToList()
                : new List<INamedTypeSymbol>();

            var implementations = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
            foreach (var grouping in groupings)
            {
                foreach (var method in grouping.GetMembers().OfType<IMethodSymbol>())
                {
                    if (FindImplementation(type, grouping, method) is { } implementation)
                    {
                        implementations.Add(implementation);
                    }
                }
            }

            foreach (var (member, text) in GetMembers(type, implementations))
            {
                foreach (var attribute in GetMemberAttributes(member))
                {
                    sb.Append('\t').Append(attribute).Append('\n');
                }

                sb.Append('\t').Append(text).Append("\n\n");
            }

            WriteExtensionBlocks(sb, type, groupings);

            sb.Append("}\n\n");
        }

        #endregion

    }

}

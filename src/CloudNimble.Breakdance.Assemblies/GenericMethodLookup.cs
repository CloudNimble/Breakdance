using System;
using System.Collections.Generic;
using System.Reflection;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Finds the generic method of a type that matches a name, parameter types, and type arguments, for
    /// <see cref="PrivateObject"/> and <see cref="PrivateType"/>. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// Reflection does not find a method by its parameter types when a parameter uses one of the method's type parameters, so
    /// the generic methods of the type are listed once and searched here instead.
    /// </remarks>
    internal sealed class GenericMethodLookup
    {

        #region Fields

        /// <summary>
        /// Represents the generic methods of the type, by name, in the order reflection returns them.
        /// </summary>
        private readonly Dictionary<string, List<MethodInfo>> methodsByName = [];

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="GenericMethodLookup"/> class that lists the generic methods of the
        /// specified type.
        /// </summary>
        /// <param name="type">The type whose generic methods are listed.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies which methods are listed.</param>
        internal GenericMethodLookup(Type type, BindingFlags bindingFlags)
        {
            foreach (var method in type.GetMethods(bindingFlags))
            {
                if (!method.IsGenericMethod)
                {
                    continue;
                }

                if (!methodsByName.TryGetValue(method.Name, out var methods))
                {
                    methods = [];
                    methodsByName.Add(method.Name, methods);
                }

                methods.Add(method);
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Selects the generic method that best matches the specified name, parameter types, and type arguments.
        /// </summary>
        /// <param name="methodName">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order.</param>
        /// <param name="typeArguments">An array that contains the type arguments of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values; with <see cref="BindingFlags.ExactBinding"/>, each parameter that does not use a type parameter must match its type exactly.</param>
        /// <returns>
        /// The best matching method, or <see langword="null"/> when none matches.
        /// </returns>
        /// <exception cref="AmbiguousMatchException">Several methods match and none is more specific than the others.</exception>
        internal MethodInfo Find(string methodName, Type[] parameterTypes, Type[] typeArguments, BindingFlags bindingFlags)
        {
            var candidates = GetCandidates(methodName, parameterTypes, typeArguments, bindingFlags).ToArray();

            // Candidates without parameters all have the same signature, so the one on the most derived type is the match.
            var selected = parameterTypes.Length == 0
                ? RuntimeTypeHelper.FindMostDerivedNewSlotMeth(candidates, candidates.Length)
                : RuntimeTypeHelper.SelectMethod(candidates, parameterTypes);

            return selected as MethodInfo;
        }

        /// <summary>
        /// Gets the generic methods with the specified name whose type parameter and parameter counts match.
        /// </summary>
        /// <param name="methodName">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order.</param>
        /// <param name="typeArguments">An array that contains the type arguments of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values; with <see cref="BindingFlags.ExactBinding"/>, each parameter that does not use a type parameter must match its type exactly.</param>
        /// <returns>
        /// The candidate methods, which is empty when none matches.
        /// </returns>
        private List<MethodInfo> GetCandidates(string methodName, Type[] parameterTypes, Type[] typeArguments, BindingFlags bindingFlags)
        {
            var candidates = new List<MethodInfo>();
            if (!methodsByName.TryGetValue(methodName, out var methods))
            {
                return candidates;
            }

            var exactBinding = (bindingFlags & BindingFlags.ExactBinding) != 0;
            foreach (var candidate in methods)
            {
                if (candidate.GetGenericArguments().Length != typeArguments.Length)
                {
                    continue;
                }

                // Candidates are matched by the number of parameters, and with exact binding by their types as well.
                var parameters = candidate.GetParameters();
                if (parameters.Length != parameterTypes.Length)
                {
                    continue;
                }

                if (!exactBinding || MatchesExactly(parameters, parameterTypes))
                {
                    candidates.Add(candidate);
                }
            }

            return candidates;
        }

        /// <summary>
        /// Determines whether each parameter matches its parameter type exactly.
        /// </summary>
        /// <param name="parameters">An array that contains the parameters of a candidate method.</param>
        /// <param name="parameterTypes">An array that contains the parameter types asked for, in order.</param>
        /// <returns>
        /// <see langword="true"/> if every parameter matches; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// A parameter that uses a type parameter cannot be compared by type, so it matches when both it and the type asked for
        /// are arrays, or neither is.
        /// </remarks>
        private static bool MatchesExactly(ParameterInfo[] parameters, Type[] parameterTypes)
        {
            for (var i = 0; i < parameters.Length; i++)
            {
                var parameterType = parameters[i].ParameterType;
                var matches = parameterType.ContainsGenericParameters
                    ? parameterType.IsArray == parameterTypes[i].IsArray
                    : parameterType == parameterTypes[i];

                if (!matches)
                {
                    return false;
                }
            }

            return true;
        }

        #endregion

    }

}

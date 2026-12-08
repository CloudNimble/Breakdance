// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Reflection;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Provides methods that select the best matching overload of a generic method, for <see cref="PrivateObject"/>.
    /// </summary>
    internal static class RuntimeTypeHelper
    {

        #region Private Methods

        /// <summary>
        /// Determines whether two methods have the same parameter types, in the same order.
        /// </summary>
        /// <param name="m1">The first method to compare.</param>
        /// <param name="m2">The second method to compare.</param>
        /// <returns>
        /// <see langword="true"/> if the methods have the same parameter types; otherwise, <see langword="false"/>.
        /// </returns>
        internal static bool CompareMethodSigAndName(MethodBase m1, MethodBase m2)
        {
            var params1 = m1.GetParameters();
            var params2 = m2.GetParameters();

            if (params1.Length != params2.Length)
            {
                return false;
            }

            for (var i = 0; i < params1.Length; i++)
            {
                if (params1[i].ParameterType != params2[i].ParameterType)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Finds the candidate method declared on the most derived type.
        /// </summary>
        /// <param name="match">An array that contains the candidate methods, which all have the same name and signature.</param>
        /// <param name="cMatches">The number of candidates in <paramref name="match"/> to consider.</param>
        /// <returns>
        /// The method declared on the most derived type, or <see langword="null"/> when <paramref name="cMatches"/> is zero.
        /// </returns>
        /// <exception cref="AmbiguousMatchException">Two candidates are declared at the same depth of the hierarchy.</exception>
        internal static MethodBase FindMostDerivedNewSlotMeth(MethodBase[] match, int cMatches)
        {
            var deepestHierarchy = 0;
            MethodBase methWithDeepestHierarchy = null;

            for (var i = 0; i < cMatches; i++)
            {
                var currentHierarchyDepth = GetHierarchyDepth(match[i].DeclaringType);

                // Two methods at the same depth have the same name and signature on one type, which is not allowed unless one
                // of them is vararg.
                if (currentHierarchyDepth == deepestHierarchy)
                {
                    throw new AmbiguousMatchException();
                }

                if (currentHierarchyDepth > deepestHierarchy)
                {
                    deepestHierarchy = currentHierarchyDepth;
                    methWithDeepestHierarchy = match[i];
                }
            }

            return methWithDeepestHierarchy;
        }

        /// <summary>
        /// Determines which of two parameter lists is more specific for the specified argument types.
        /// </summary>
        /// <param name="p1">An array that contains the first parameter list.</param>
        /// <param name="paramOrder1">An array that maps each argument to a parameter in <paramref name="p1"/>.</param>
        /// <param name="paramArrayType1">The element type of the <c>params</c> array in <paramref name="p1"/>, or <see langword="null"/>.</param>
        /// <param name="p2">An array that contains the second parameter list.</param>
        /// <param name="paramOrder2">An array that maps each argument to a parameter in <paramref name="p2"/>.</param>
        /// <param name="paramArrayType2">The element type of the <c>params</c> array in <paramref name="p2"/>, or <see langword="null"/>.</param>
        /// <param name="types">An array that contains the argument types, in order.</param>
        /// <param name="args">An array that contains the arguments, or <see langword="null"/>.</param>
        /// <returns>
        /// 1 if <paramref name="p1"/> is more specific, 2 if <paramref name="p2"/> is more specific, or 0 if neither is.
        /// </returns>
        internal static int FindMostSpecific(
            ParameterInfo[] p1,
            int[] paramOrder1,
            Type paramArrayType1,
            ParameterInfo[] p2,
            int[] paramOrder2,
            Type paramArrayType2,
            Type[] types,
            object[] args)
        {
            // A method using params is always less specific than one not using params.
            if (paramArrayType1 is not null && paramArrayType2 is null)
            {
                return 2;
            }

            if (paramArrayType2 is not null && paramArrayType1 is null)
            {
                return 1;
            }

            var p1Less = false;
            var p2Less = false;

            for (var i = 0; i < types.Length; i++)
            {
                if (args is not null && args[i] == Type.Missing)
                {
                    continue;
                }

                // If a param array is present, then either
                //      the user re-ordered the parameters in which case
                //          the argument to the param array is either an array
                //              in which case the params is conceptually ignored and so paramArrayType1 == null
                //          or the argument to the param array is a single element
                //              in which case paramOrder[i] == p1.Length - 1 for that element
                //      or the user did not re-order the parameters in which case
                //          the paramOrder array could contain indexes larger than p.Length - 1
                //          so any index >= p.Length - 1 is being put in the param array
                var c1 = paramArrayType1 is not null && paramOrder1[i] >= p1.Length - 1 ? paramArrayType1 : p1[paramOrder1[i]].ParameterType;
                var c2 = paramArrayType2 is not null && paramOrder2[i] >= p2.Length - 1 ? paramArrayType2 : p2[paramOrder2[i]].ParameterType;

                if (c1 == c2 || c1.ContainsGenericParameters || c2.ContainsGenericParameters)
                {
                    continue;
                }

                var moreSpecific = FindMostSpecificType(c1, c2, types[i]);
                if (moreSpecific == 0)
                {
                    return 0;
                }

                if (moreSpecific == 1)
                {
                    p1Less = true;
                }
                else
                {
                    p2Less = true;
                }
            }

            if (p1Less != p2Less)
            {
                return p1Less ? 1 : 2;
            }

            // Either every argument was the same for both lists, or each list was the more specific one for some argument.
            // When they were the same, two lists that differ only by a default parameter are told apart by the one that has as
            // many parameters as there are arguments.
            if (!p1Less && p1.Length != p2.Length && args is not null)
            {
                if (p1.Length == args.Length)
                {
                    return 1;
                }

                if (p2.Length == args.Length)
                {
                    return 2;
                }
            }

            return 0;
        }

        /// <summary>
        /// Determines which of two methods is more specific for the specified argument types, preferring the method on the more
        /// derived type when their signatures are the same.
        /// </summary>
        /// <param name="m1">The first method to compare.</param>
        /// <param name="paramOrder1">An array that maps each argument to a parameter of <paramref name="m1"/>.</param>
        /// <param name="paramArrayType1">The element type of the <c>params</c> array of <paramref name="m1"/>, or <see langword="null"/>.</param>
        /// <param name="m2">The second method to compare.</param>
        /// <param name="paramOrder2">An array that maps each argument to a parameter of <paramref name="m2"/>.</param>
        /// <param name="paramArrayType2">The element type of the <c>params</c> array of <paramref name="m2"/>, or <see langword="null"/>.</param>
        /// <param name="types">An array that contains the argument types, in order.</param>
        /// <param name="args">An array that contains the arguments, or <see langword="null"/>.</param>
        /// <returns>
        /// 1 if <paramref name="m1"/> is more specific, 2 if <paramref name="m2"/> is more specific, or 0 if neither is.
        /// </returns>
        internal static int FindMostSpecificMethod(
            MethodBase m1,
            int[] paramOrder1,
            Type paramArrayType1,
            MethodBase m2,
            int[] paramOrder2,
            Type paramArrayType2,
            Type[] types,
            object[] args)
        {
            var res = FindMostSpecific(m1.GetParameters(), paramOrder1, paramArrayType1, m2.GetParameters(), paramOrder2, paramArrayType2, types, args);
            if (res != 0)
            {
                return res;
            }

            // Different signatures that are equally specific are ambiguous.
            if (!CompareMethodSigAndName(m1, m2))
            {
                return 0;
            }

            // With the same signature, the method on the more derived type is the more specific one.
            var hierarchyDepth1 = GetHierarchyDepth(m1.DeclaringType);
            var hierarchyDepth2 = GetHierarchyDepth(m2.DeclaringType);
            if (hierarchyDepth1 == hierarchyDepth2)
            {
                return 0;
            }

            return hierarchyDepth1 < hierarchyDepth2 ? 2 : 1;
        }

        /// <summary>
        /// Determines which of two parameter types is more specific for an argument type.
        /// </summary>
        /// <param name="c1">The first parameter type to compare.</param>
        /// <param name="c2">The second parameter type to compare.</param>
        /// <param name="t">The type of the argument.</param>
        /// <returns>
        /// 1 if <paramref name="c1"/> is more specific, 2 if <paramref name="c2"/> is more specific, or 0 if neither is.
        /// </returns>
        internal static int FindMostSpecificType(Type c1, Type c2, Type t)
        {
            if (c1 == c2)
            {
                return 0;
            }

            if (c1 == t)
            {
                return 1;
            }

            if (c2 == t)
            {
                return 2;
            }

            if (c1.IsByRef && c2.IsByRef)
            {
                c1 = c1.GetElementType();
                c2 = c2.GetElementType();
            }
            else if (c1.IsByRef)
            {
                if (c1.GetElementType() == c2)
                {
                    return 2;
                }

                c1 = c1.GetElementType();
            }
            else if (c2.IsByRef)
            {
                if (c2.GetElementType() == c1)
                {
                    return 1;
                }

                c2 = c2.GetElementType();
            }

            // Two primitive types are treated as assignable both ways, so neither is more specific.
            var bothPrimitive = c1.IsPrimitive && c2.IsPrimitive;
            var c1FromC2 = bothPrimitive || c1.IsAssignableFrom(c2);
            var c2FromC1 = bothPrimitive || c2.IsAssignableFrom(c1);

            if (c1FromC2 == c2FromC1)
            {
                return 0;
            }

            return c1FromC2 ? 2 : 1;
        }

        /// <summary>
        /// Gets the number of types in the inheritance chain of a type, counting the type itself.
        /// </summary>
        /// <param name="t">The type to measure.</param>
        /// <returns>
        /// The depth, which is 1 for <see cref="object"/>.
        /// </returns>
        internal static int GetHierarchyDepth(Type t)
        {
            var depth = 0;

            var currentType = t;
            do
            {
                depth++;
                currentType = currentType.BaseType;
            }
            while (currentType is not null);

            return depth;
        }

        /// <summary>
        /// Selects the candidate method whose parameters best match an array of argument types.
        /// </summary>
        /// <param name="match">An array that contains the candidate methods. The array is reordered.</param>
        /// <param name="types">An array that contains the argument types, in order.</param>
        /// <returns>
        /// The most specific matching method, or <see langword="null"/> when none matches.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
        /// <exception cref="AmbiguousMatchException">More than one method matches and none is more specific than the others.</exception>
        internal static MethodBase SelectMethod(MethodBase[] match, Type[] types)
        {
            Ensure.ArgumentNotNull(match, nameof(match));

            var realTypes = new Type[types.Length];
            for (var i = 0; i < types.Length; i++)
            {
                realTypes[i] = types[i].UnderlyingSystemType;
            }

            types = realTypes;

            // Move the methods the argument types can be passed to, to the front of the array.
            var curIdx = 0;
            for (var i = 0; i < match.Length; i++)
            {
                if (AcceptsArguments(match[i].GetParameters(), types))
                {
                    match[curIdx++] = match[i];
                }
            }

            if (curIdx == 0)
            {
                return null;
            }

            if (curIdx == 1)
            {
                return match[0];
            }

            // Walk the methods that are left, looking for the most specific one.
            var currentMin = 0;
            var ambig = false;
            var paramOrder = new int[types.Length];
            for (var i = 0; i < types.Length; i++)
            {
                paramOrder[i] = i;
            }

            for (var i = 1; i < curIdx; i++)
            {
                var newMin = FindMostSpecificMethod(match[currentMin], paramOrder, null, match[i], paramOrder, null, types, null);
                if (newMin == 0)
                {
                    ambig = true;
                }
                else if (newMin == 2)
                {
                    currentMin = i;
                    ambig = false;
                }
            }

            if (ambig)
            {
                throw new AmbiguousMatchException();
            }

            return match[currentMin];
        }

        /// <summary>
        /// Determines whether arguments of the specified types can be passed to a parameter list.
        /// </summary>
        /// <param name="parameters">An array that contains the parameter list.</param>
        /// <param name="types">An array that contains the argument types, in order.</param>
        /// <returns>
        /// <see langword="true"/> if there are as many parameters as argument types and each parameter can take its argument;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// A parameter that contains a generic type parameter takes any argument that is an array when the parameter is, and is not
        /// when the parameter is not. Any other parameter takes an argument of its own type or one it can be assigned from.
        /// </remarks>
        private static bool AcceptsArguments(ParameterInfo[] parameters, Type[] types)
        {
            if (parameters.Length != types.Length)
            {
                return false;
            }

            for (var i = 0; i < types.Length; i++)
            {
                var parameterType = parameters[i].ParameterType;
                var accepts = parameterType.ContainsGenericParameters
                    ? parameterType.IsArray == types[i].IsArray
                    : parameterType == types[i] || parameterType == typeof(object) || parameterType.IsAssignableFrom(types[i]);

                if (!accepts)
                {
                    return false;
                }
            }

            return true;
        }

        #endregion

    }

}

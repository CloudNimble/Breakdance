// Copyright (c) Microsoft Corporation.  All rights reserved.
// Licensed under the MIT License.  See License.txt in the project root for license information.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Compares the members of a type so a Public API report lists them in a stable order. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// Members are ordered by kind (fields, constructors, properties, events, methods, then nested types), then with members of
    /// base types before members of derived types, then by name, and then by parameter count and parameter types. This is a
    /// legacy class that is expected to be rewritten or removed.
    /// </remarks>
    public sealed class MemberComparer : IComparer, IComparer<object>
    {

        #region Private Members

        private static readonly Hashtable _memberType;
        private readonly Hashtable hash;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes the order in which member kinds are listed.
        /// </summary>
        static MemberComparer()
        {
            var memberType = new Hashtable
                {
                    { MemberTypes.Field, 1 },
                    { MemberTypes.Constructor, 2 },
                    { MemberTypes.Property, 3 },
                    { MemberTypes.Event, 4 },
                    { MemberTypes.Method, 5 },
                    { MemberTypes.NestedType, 6 },
                    { MemberTypes.TypeInfo, 7 },
                    { MemberTypes.Custom, 8 }
                };
            _memberType = memberType;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="MemberComparer"/> class for the members of the specified type.
        /// </summary>
        /// <param name="type">The type whose members, including inherited members, are compared.</param>
        public MemberComparer(Type type)
        {
            hash = new Hashtable();
            for (int i = 0; null != type; ++i, type = type.BaseType)
            {
                hash.Add(type, i);
            }
        }

        #endregion

        #region Methods

        /// <summary>
        /// Compares two members passed as objects.
        /// </summary>
        /// <param name="x">The first <see cref="MemberInfo"/> to compare.</param>
        /// <param name="y">The second <see cref="MemberInfo"/> to compare.</param>
        /// <returns>
        /// A negative number if <paramref name="x"/> sorts before <paramref name="y"/>, zero if they sort together, or a positive
        /// number if <paramref name="x"/> sorts after <paramref name="y"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="x"/> or <paramref name="y"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidCastException"><paramref name="x"/> or <paramref name="y"/> is not a <see cref="MemberInfo"/>.</exception>
        public int Compare(object x, object y)
        {
            return Compare((MemberInfo)x, (MemberInfo)y);
        }

        /// <summary>
        /// Compares two members.
        /// </summary>
        /// <param name="x">The first member to compare.</param>
        /// <param name="y">The second member to compare.</param>
        /// <returns>
        /// A negative number if <paramref name="x"/> sorts before <paramref name="y"/>, zero if they sort together, or a positive
        /// number if <paramref name="x"/> sorts after <paramref name="y"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="x"/> or <paramref name="y"/> is <see langword="null"/>.</exception>
        public int Compare(MemberInfo x, MemberInfo y)
        {
            Ensure.ArgumentNotNull(x, nameof(x));
            Ensure.ArgumentNotNull(y, nameof(y));

            if (x.MemberType == y.MemberType)
            {
                Type xt = x.DeclaringType;
                Type yt = y.DeclaringType;
                if (xt != yt)
                {
                    return (int)hash[yt] - (int)hash[xt];
                }

                /*PropertyInfo xa = x.GetType().GetProperty("Attributes");
                    if (null != xa) {
                        PropertyInfo ya = y.GetType().GetProperty("Attributes");
                        if (null != ya) {
                            int xb = (int) xa.GetValue(x, null);
                            int yb = (int) xa.GetValue(y, null);
                            int b = xb - yb;
                            if (0 != b) {
                                return b;
                            }
                        }
                    }*/

                int cmp = String.Compare(x.Name, y.Name, false, CultureInfo.InvariantCulture);
                if (0 == cmp)
                {
                    MethodInfo xMethodInfo = null, yMethodInfo = null;
                    ParameterInfo[] xParameterInfos, yParameterInfos;
                    switch (x.MemberType)
                    {
                        case MemberTypes.Constructor:
                            xParameterInfos = ((ConstructorInfo)x).GetParameters();
                            yParameterInfos = ((ConstructorInfo)y).GetParameters();
                            break;
                        case MemberTypes.Method:
                            xMethodInfo = (MethodInfo)x;
                            yMethodInfo = (MethodInfo)y;
                            xParameterInfos = xMethodInfo.GetParameters();
                            yParameterInfos = yMethodInfo.GetParameters();
                            break;
                        case MemberTypes.Property:
                            xParameterInfos = ((PropertyInfo)x).GetIndexParameters();
                            yParameterInfos = ((PropertyInfo)y).GetIndexParameters();
                            break;
                        default:
                            xParameterInfos = yParameterInfos = new ParameterInfo[0];
                            break;
                    }
                    cmp = xParameterInfos.Length - yParameterInfos.Length;
                    if (0 == cmp)
                    {
                        int count = xParameterInfos.Length;
                        for (int i = 0; i < count; ++i)
                        {
                            cmp = String.Compare(xParameterInfos[i].ParameterType.FullName, yParameterInfos[i].ParameterType.FullName, false, CultureInfo.InvariantCulture);
                            if (cmp == 0)
                            {
                                // For generic parameters, FullName is null. Hence comparing the names
                                cmp = String.Compare(xParameterInfos[i].ParameterType.Name, yParameterInfos[i].ParameterType.Name, false, CultureInfo.InvariantCulture);
                            }
                            if (0 != cmp)
                            {
                                break;
                            }
                        }

                        if (0 == cmp && xMethodInfo != null)
                        {
                            // Two methods with same name, same parameters. Sort by the # of generic type parameters.
                            cmp = xMethodInfo.GetGenericArguments().Count() - yMethodInfo.GetGenericArguments().Count();
                        }
                    }
                }
                return cmp;
            }
            return ((int)_memberType[x.MemberType] - (int)_memberType[y.MemberType]);
        }

        #endregion

    }

}
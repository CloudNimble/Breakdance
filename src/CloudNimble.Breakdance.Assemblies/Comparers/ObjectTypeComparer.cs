// Copyright (c) Microsoft Corporation.  All rights reserved.
// Licensed under the MIT License.  See License.txt in the project root for license information.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Compares objects by the full names of their types, so a Public API report lists attributes in a stable order. This class
    /// cannot be inherited.
    /// </summary>
    /// <remarks>
    /// Types in shallower namespaces sort first, then types are ordered by full name. This is a legacy class that is expected to
    /// be rewritten or removed.
    /// </remarks>
    sealed public class ObjectTypeComparer : IComparer, IComparer<object>
    {

        /// <summary>
        /// Represents the shared instance of the comparer.
        /// </summary>
        public static readonly ObjectTypeComparer Default = new();

        /// <summary>
        /// Compares two objects by the full names of their types.
        /// </summary>
        /// <param name="x">The first object to compare.</param>
        /// <param name="y">The second object to compare.</param>
        /// <returns>
        /// A negative number if <paramref name="x"/> sorts before <paramref name="y"/>, zero if their types have the same full
        /// name, or a positive number if <paramref name="x"/> sorts after <paramref name="y"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="x"/> or <paramref name="y"/> is <see langword="null"/>.</exception>
        public int Compare(object x, object y)
        {

            Ensure.ArgumentNotNull(x, nameof(x));
            Ensure.ArgumentNotNull(y, nameof(y));

            string a = x.GetType().FullName;
            string b = y.GetType().FullName;
            int ac = 0, bc = 0;

            for (var i = 0; i < a.Length; ++i)
            {
                if ('.' == a[i]) ac++;
            }
            for (var i = 0; i < b.Length; ++i)
            {
                if ('.' == b[i]) bc++;
            }
            var cmp = ac - bc;
            if (0 == cmp)
            {
                cmp = String.Compare(a, b, false, CultureInfo.InvariantCulture);
            }
            return cmp;
        }

    }

}
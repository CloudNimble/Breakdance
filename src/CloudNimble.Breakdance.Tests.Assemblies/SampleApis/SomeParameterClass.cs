using System;
using System.Collections.Generic;
using System.Threading;

namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// Methods with generic type parameters, optional parameters and <c>params</c> parameters, for the Public API report tests.
    /// </summary>
    public class SomeParameterClass
    {

        #region Public Methods

        /// <summary>
        /// A method whose parameters are arrays of a generic type.
        /// </summary>
        /// <typeparam name="T">The element type.</typeparam>
        /// <param name="lists">The lists.</param>
        /// <param name="grid">A two-dimensional array of lists.</param>
        /// <returns>The lists.</returns>
        public List<T>[] Arrays<T>(List<T>[] lists, List<T>[,] grid) => lists;

        /// <summary>
        /// A method with an optional parameter of each kind of default value, and a <c>params</c> array.
        /// </summary>
        /// <param name="count">An optional number.</param>
        /// <param name="label">An optional string that defaults to null.</param>
        /// <param name="text">An optional string.</param>
        /// <param name="flag">An optional bool.</param>
        /// <param name="letter">An optional char.</param>
        /// <param name="day">An optional enum.</param>
        /// <param name="token">An optional struct that defaults to default.</param>
        /// <param name="maybe">An optional nullable struct.</param>
        /// <param name="values">The params array.</param>
        public void Defaults(int count = 3, string label = null, string text = "hi", bool flag = true, char letter = 'x',
            DayOfWeek day = DayOfWeek.Monday, CancellationToken token = default, int? maybe = null, params int[] values)
        {
        }

        /// <summary>
        /// A generic method with two type parameters.
        /// </summary>
        /// <typeparam name="T">The item type.</typeparam>
        /// <typeparam name="TKey">The key type.</typeparam>
        /// <param name="items">The items.</param>
        /// <param name="key">The key.</param>
        /// <returns>The first item.</returns>
        public T Pick<T, TKey>(IEnumerable<T> items, TKey key) where T : class => null;

        /// <summary>
        /// A method with a C# 13 <c>params</c> collection.
        /// </summary>
        /// <param name="values">The params collection.</param>
        public void Span(params ReadOnlySpan<int> values)
        {
        }

        #endregion

    }

}

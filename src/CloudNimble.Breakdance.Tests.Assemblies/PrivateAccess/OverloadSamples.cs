using System;

namespace CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess
{

    /// <summary>
    /// Methods whose parameter lists the overload selection tests compare. None of them does anything.
    /// </summary>
    public class OverloadSamples : OverloadSamplesBase
    {

        #region Public Methods

        /// <summary>A method with a <see langword="ref"/> <see cref="int"/> parameter.</summary>
        /// <param name="value">Any number.</param>
        public void ByRefInt(ref int value)
        {
        }

        /// <summary>A method with a <see langword="ref"/> <see cref="object"/> parameter.</summary>
        /// <param name="value">Any object.</param>
        public void ByRefObject(ref object value)
        {
        }

        /// <summary>A method with a <see langword="ref"/> <see cref="string"/> parameter.</summary>
        /// <param name="value">Any text.</param>
        public void ByRefString(ref string value)
        {
        }

        /// <summary>A generic method with one parameter of its type parameter.</summary>
        /// <typeparam name="T">Any type.</typeparam>
        /// <param name="value">Any value.</param>
        public void Generic<T>(T value)
        {
        }

        /// <summary>A generic method with one array parameter of its type parameter.</summary>
        /// <typeparam name="T">Any type.</typeparam>
        /// <param name="values">Any values.</param>
        public void GenericArray<T>(T[] values)
        {
        }

        /// <summary>A method with a parameter before its <see langword="params"/> array.</summary>
        /// <param name="first">Any number.</param>
        /// <param name="rest">Any numbers.</param>
        public void IntThenParams(int first, params int[] rest)
        {
        }

        /// <summary>A method with no parameters.</summary>
        public void None()
        {
        }

        /// <summary>A method with a <see langword="params"/> array.</summary>
        /// <param name="values">Any numbers.</param>
        public void Params(params int[] values)
        {
        }

        /// <summary>A method that hides the one on <see cref="OverloadSamplesBase"/>.</summary>
        /// <param name="value">Any number.</param>
        public new void Same(int value)
        {
        }

        /// <summary>A method with an <see cref="IComparable"/> parameter.</summary>
        /// <param name="value">Any comparable value.</param>
        public void TakesComparable(IComparable value)
        {
        }

        /// <summary>A method with an <see cref="IFormattable"/> parameter.</summary>
        /// <param name="value">Any formattable value.</param>
        public void TakesFormattable(IFormattable value)
        {
        }

        /// <summary>A method with an <see cref="int"/> parameter.</summary>
        /// <param name="value">Any number.</param>
        public void TakesInt(int value)
        {
        }

        /// <summary>A method with two <see cref="int"/> parameters.</summary>
        /// <param name="first">Any number.</param>
        /// <param name="second">Any number.</param>
        public void TakesIntInt(int first, int second)
        {
        }

        /// <summary>A method with a <see cref="long"/> parameter.</summary>
        /// <param name="value">Any number.</param>
        public void TakesLong(long value)
        {
        }

        /// <summary>A method with an <see cref="object"/> parameter.</summary>
        /// <param name="value">Any object.</param>
        public void TakesObject(object value)
        {
        }

        /// <summary>A method with an <see cref="object"/> parameter and then a <see cref="string"/> parameter.</summary>
        /// <param name="first">Any object.</param>
        /// <param name="second">Any text.</param>
        public void TakesObjectString(object first, string second)
        {
        }

        /// <summary>A method with a <see cref="string"/> parameter.</summary>
        /// <param name="value">Any text.</param>
        public void TakesString(string value)
        {
        }

        /// <summary>A method with a <see cref="string"/> parameter and then an <see cref="object"/> parameter.</summary>
        /// <param name="first">Any text.</param>
        /// <param name="second">Any object.</param>
        public void TakesStringObject(string first, object second)
        {
        }

        #endregion

    }

}

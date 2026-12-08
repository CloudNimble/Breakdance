using System;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess
{

    /// <summary>
    /// A type whose static fields, properties, and methods are private, for the
    /// <see cref="CloudNimble.Breakdance.Assemblies.PrivateType"/> tests.
    /// </summary>
    public class PrivateGadget : PrivateGadgetBase
    {

        #region Fields

        private static string _label = "gadget";

        private static int[,] _matrix = { { 1, 2 }, { 3, 4 } };

        private static int[] _slots = [10, 20, 30];

        private static int _total = 3;

        #endregion

        #region Properties

        /// <summary>
        /// Gets what the private static fields hold, so a test can see what a private setter changed.
        /// </summary>
        public static string State => $"{_total}|{_label}|{string.Join(",", _slots)}|{_matrix[1, 1]}|{_family}";

        private static int Broken
        {
            get => throw new InvalidOperationException("getter failed");
            set => throw new InvalidOperationException("setter failed");
        }

        private static int[] Slots => _slots;

        private static int Total
        {
            get => _total;
            set => _total = value;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Puts every static field back to its starting value, because the tests change them.
        /// </summary>
        public static void Restore()
        {
            _label = "gadget";
            _matrix = new[,] { { 1, 2 }, { 3, 4 } };
            _slots = [10, 20, 30];
            _total = 3;
            _family = "gadgets";
        }

        #endregion

        #region Private Methods

        private static void Fail() => throw new InvalidOperationException("method failed");

        private static void FailBare() => throw new TargetInvocationException(null);

        private static T Identity<T>(T value) => value;

        private static string Pick(int value) => $"int:{value}";

        private static string Pick(string value) => $"string:{value}";

        private static int Sum(int left, int right) => left + right;

        private static string Typed<T>(int count) => $"{typeof(T).Name}:{count}";

        #endregion

    }

}

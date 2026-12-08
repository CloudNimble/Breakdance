using System;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess
{

    /// <summary>
    /// An object whose constructors, fields, properties, indexers, and methods are private, for the
    /// <see cref="CloudNimble.Breakdance.Assemblies.PrivateObject"/> tests.
    /// </summary>
    public class PrivateWidget : PrivateWidgetBase
    {

        #region Fields

        private int _count;

        private int[,] _grid = { { 1, 2 }, { 3, 4 } };

        private string _name = "widget";

        private int[] _numbers = [10, 20, 30];

        private PrivateWidgetPart _part = new();

        #endregion

        #region Properties

        /// <summary>
        /// Gets what the private fields hold, so a test can see what a private setter changed.
        /// </summary>
        public string State => $"{_count}|{_name}|{string.Join(",", _numbers)}|{_grid[1, 1]}|{_part.Size}";

        private int Broken
        {
            get => throw new InvalidOperationException("getter failed");
            set => throw new InvalidOperationException("setter failed");
        }

        private int Count
        {
            get => _count;
            set => _count = value;
        }

        private int[] Numbers => _numbers;

        private PrivateWidgetPart Part => _part;

        private PrivateWidgetPart Spare => null;

        private int this[int index]
        {
            get => _numbers[index];
            set => _numbers[index] = value;
        }

        private string this[string key]
        {
            get => $"{_name}:{key}";
            set => _name = $"{value}:{key}";
        }

        #endregion

        #region Constructors

        private PrivateWidget()
        {
        }

        private PrivateWidget(int count)
        {
            _count = count;
        }

        private PrivateWidget(string name)
        {
            _name = name;
        }

        private PrivateWidget(int count, string name)
        {
            _count = count;
            _name = name;
        }

        private PrivateWidget(bool fail)
        {
            throw new InvalidOperationException($"constructor failed: {fail}");
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// A generic method without parameters that hides the one on <see cref="PrivateWidgetBase"/>.
        /// </summary>
        /// <typeparam name="T">Any type.</typeparam>
        /// <returns>Where the method is declared, and the type argument.</returns>
        public new string Make<T>() => $"derived:{typeof(T).Name}";

        #endregion

        #region Private Methods

        private int Add(int left, int right) => left + right;

        private string Clash<T>(T value, IComparable other) => $"comparable:{value}:{other}";

        private string Clash<T>(T value, IFormattable other) => $"formattable:{value}:{other}";

        private string Describe<T>(T value) => $"one:{value}";

        private string Describe<T>(T[] values) => $"array:{values.Length}";

        private string Describe<T>(T value, string suffix) => $"two:{value}{suffix}";

        private string Exact<T>(T value, int count) => $"int:{value}:{count}";

        private string Exact<T>(T value, string text) => $"string:{value}:{text}";

        private void Fail() => throw new InvalidOperationException("method failed");

        private void FailBare() => throw new TargetInvocationException(null);

        private void FailGeneric<T>(T value) => throw new InvalidOperationException($"generic method failed: {value}");

        private T Identity<T>(T value) => value;

        private string Pick(int value) => $"int:{value}";

        private string Pick(string value) => $"string:{value}";

        private void Reset()
        {
            _count = 0;
            _name = "reset";
        }

        private string Shape<T>(T value, object other) => $"object:{value}:{other}";

        private string Shape<T>(T value, string other) => $"string:{value}:{other}";

        private string Typed<T>(int count) => $"{typeof(T).Name}:{count}";

        #endregion

    }

}

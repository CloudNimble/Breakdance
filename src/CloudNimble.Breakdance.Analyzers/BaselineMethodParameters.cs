using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Matches a baseline generator method's parameters to the values Breakdance supplies.
    /// </summary>
    /// <remarks>
    /// Parameters are matched by name, in any order: a <c>string</c> parameter named <c>tfm</c> (compared case-insensitively)
    /// receives the target framework being built, and one <c>string</c> parameter with any other name receives the project
    /// directory. Every other shape is unsupported and reported as BREAK1000.
    /// </remarks>
    public static class BaselineMethodParameters
    {

        #region Fields

        /// <summary>
        /// The generated expression that supplies the project directory at runtime.
        /// </summary>
        public const string ProjectPathArgument = BreakdanceNames.GenerateTypeName + ".ProjectPath";

        /// <summary>
        /// The generated expression that supplies the target framework being built.
        /// </summary>
        public const string TargetFrameworkArgument = "TargetFramework";

        /// <summary>
        /// The name of the parameter that receives the target framework being built.
        /// </summary>
        public const string TfmParameterName = "tfm";

        #endregion

        #region Public Methods

        /// <summary>
        /// Builds the argument list that calls a baseline generator method.
        /// </summary>
        /// <param name="method">The method marked with a baseline attribute.</param>
        /// <param name="arguments">The comma-separated generated expressions, in parameter order, when the shape is supported.</param>
        /// <param name="problem">Why the shape is unsupported, completing the BREAK1000 message, or <see langword="null"/>.</param>
        /// <returns>
        /// <see langword="true"/> if Breakdance can supply every parameter; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool TryGetArguments(IMethodSymbol method, out string arguments, out string? problem)
        {
            arguments = string.Empty;

            var notString = method.Parameters.FirstOrDefault(parameter => parameter.Type.SpecialType != SpecialType.System_String);
            if (notString is not null)
            {
                problem = $"parameter '{notString.Name}' is not a string";
                return false;
            }

            var tfmParameters = method.Parameters.Where(IsTfmParameter).ToList();
            if (tfmParameters.Count > 1)
            {
                problem = $"more than one parameter is named '{TfmParameterName}'";
                return false;
            }

            var pathParameters = method.Parameters.Where(parameter => !IsTfmParameter(parameter)).ToList();
            if (pathParameters.Count > 1)
            {
                problem = $"parameters {string.Join(", ", pathParameters.Select(parameter => $"'{parameter.Name}'"))} would all receive the project " +
                    $"directory; only one may, and the target framework parameter must be named '{TfmParameterName}'";
                return false;
            }

            arguments = string.Join(", ", method.Parameters.Select(parameter => IsTfmParameter(parameter) ? TargetFrameworkArgument : ProjectPathArgument));
            problem = null;
            return true;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Determines whether a parameter receives the target framework being built.
        /// </summary>
        /// <param name="parameter">The parameter to check.</param>
        /// <returns>
        /// <see langword="true"/> if the parameter is named <c>tfm</c>, ignoring case; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsTfmParameter(IParameterSymbol parameter) =>
            string.Equals(parameter.Name, TfmParameterName, StringComparison.OrdinalIgnoreCase);

        #endregion

    }

}

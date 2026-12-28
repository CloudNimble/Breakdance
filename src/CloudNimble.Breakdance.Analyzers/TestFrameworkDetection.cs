using Microsoft.CodeAnalysis;
using static CloudNimble.Breakdance.Analyzers.BreakdancePublicApiGenerator;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Detects the test frameworks a compilation references, and the skip/condition types wrapper tests need.
    /// </summary>
    internal readonly record struct TestFrameworkDetection(
        TestFramework Framework,
        bool HasConditionBase,
        bool HasNUnitApplyToTest,
        bool HasTUnitSkip,
        bool HasXUnitSkipUnless,
        bool HasMSTestDataSource,
        bool HasMSTestUnfoldingStrategy,
        bool HasXUnitDataAttribute)
    {

        #region Fields

        /// <summary>
        /// The MSTest type wrapper tests derive from when it is present (3.8+).
        /// </summary>
        public const string ConditionBaseTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.ConditionBaseAttribute";

        /// <summary>
        /// The MSTest type generated <c>[BreakdanceBaselineTest]</c> implements to inject the target framework.
        /// </summary>
        public const string MSTestDataSourceTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.ITestDataSource";

        /// <summary>
        /// The type whose presence in the compilation means MSTest is referenced.
        /// </summary>
        public const string MSTestMarkerTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute";

        /// <summary>
        /// The MSTest enum that folds parameterized tests into one Test Explorer node.
        /// </summary>
        public const string MSTestUnfoldingStrategyTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.TestDataSourceUnfoldingStrategy";

        /// <summary>
        /// The NUnit type wrapper tests implement when it is present.
        /// </summary>
        public const string NUnitApplyToTestTypeName = "NUnit.Framework.Interfaces.IApplyToTest";

        /// <summary>
        /// The type whose presence in the compilation means NUnit is referenced.
        /// </summary>
        public const string NUnitMarkerTypeName = "NUnit.Framework.TestAttribute";

        /// <summary>
        /// The type whose presence in the compilation means TUnit is referenced.
        /// </summary>
        public const string TUnitMarkerTypeName = "TUnit.Core.TestAttribute";

        /// <summary>
        /// The TUnit type wrapper tests derive from when it is present.
        /// </summary>
        public const string TUnitSkipTypeName = "TUnit.Core.SkipAttribute";

        /// <summary>
        /// The xUnit v3 type generated <c>[BreakdanceBaselineTest]</c> implements to inject the target framework.
        /// </summary>
        public const string XUnitDataAttributeTypeName = "Xunit.v3.IDataAttribute";

        /// <summary>
        /// The type whose presence in the compilation means xUnit is referenced.
        /// </summary>
        public const string XUnitMarkerTypeName = "Xunit.FactAttribute";

        /// <summary>
        /// The xUnit v3 <c>FactAttribute</c> property that skips unless a static bool is true.
        /// </summary>
        public const string XUnitSkipUnlessPropertyName = "SkipUnless";

        #endregion

        #region Properties

        /// <summary>
        /// Gets a value that indicates whether exactly one supported test framework is referenced.
        /// </summary>
        public bool IsSingleFramework => Framework is TestFramework.MSTest or TestFramework.NUnit or TestFramework.TUnit or TestFramework.XUnit;

        #endregion

        #region Public Methods

        /// <summary>
        /// Finds the supported test frameworks the compilation references, and the skip/condition types they expose.
        /// </summary>
        /// <param name="compilation">The compilation being generated for.</param>
        /// <returns>
        /// The detected frameworks and capabilities.
        /// </returns>
        public static TestFrameworkDetection Detect(Compilation compilation)
        {
            var frameworks = TestFramework.None;
            frameworks |= HasType(compilation, MSTestMarkerTypeName) ? TestFramework.MSTest : TestFramework.None;
            frameworks |= HasType(compilation, NUnitMarkerTypeName) ? TestFramework.NUnit : TestFramework.None;
            frameworks |= HasType(compilation, TUnitMarkerTypeName) ? TestFramework.TUnit : TestFramework.None;
            frameworks |= HasType(compilation, XUnitMarkerTypeName) ? TestFramework.XUnit : TestFramework.None;

            return new(
                frameworks,
                HasType(compilation, ConditionBaseTypeName),
                HasType(compilation, NUnitApplyToTestTypeName),
                HasType(compilation, TUnitSkipTypeName),
                CompilationHasXUnitSkipUnless(compilation),
                HasType(compilation, MSTestDataSourceTypeName),
                HasType(compilation, MSTestUnfoldingStrategyTypeName),
                HasType(compilation, XUnitDataAttributeTypeName));
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Determines whether xUnit's <c>FactAttribute</c> has <c>SkipUnless</c> (v3).
        /// </summary>
        /// <param name="compilation">The compilation being generated for.</param>
        /// <returns>
        /// <see langword="true"/> if the property exists; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool CompilationHasXUnitSkipUnless(Compilation compilation)
        {
            foreach (var type in compilation.GetTypesByMetadataName(XUnitMarkerTypeName))
            {
                foreach (var member in type.GetMembers(XUnitSkipUnlessPropertyName))
                {
                    if (member is IPropertySymbol)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        #endregion

    }

}

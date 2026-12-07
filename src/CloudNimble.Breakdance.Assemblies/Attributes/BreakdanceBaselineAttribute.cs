using System;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Marks a method that writes baseline files for tests to compare against.
    /// </summary>
    /// <example>
    /// <code>
    /// [BreakdanceBaseline]
    /// public void WriteSharedBaseline(string projectPath)
    /// {
    ///     File.WriteAllText(Path.Combine(projectPath, "Baselines", "Shared.txt"), CreateReport());
    /// }
    ///
    /// [BreakdanceBaseline(PerTfm = true)]
    /// public void WriteRuntimeBaseline(string projectPath, string tfm)
    /// {
    ///     File.WriteAllText(Path.Combine(projectPath, "Baselines", tfm, "Runtime.txt"), CreateReport());
    /// }
    /// </code>
    /// Generate the baselines with <c>dotnet test -p:BreakdanceGenerate=true</c>.
    /// </example>
    /// <remarks>
    /// <para>
    /// The method runs in the test project's own process, on the runtime of the target framework being generated for. It may
    /// be static or an instance method on a type with a public parameterless constructor, and may return <c>void</c>,
    /// <c>Task</c>, or <c>ValueTask</c>. Breakdance supplies up to two <c>string</c> parameters by name, in any order:
    /// </para>
    /// <list type="bullet">
    ///   <item><description>a parameter named <c>tfm</c> receives the target framework moniker, such as <c>net10.0</c>;</description></item>
    ///   <item><description>one parameter with any other name receives the test project's directory.</description></item>
    /// </list>
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class BreakdanceBaselineAttribute : Attribute
    {

        #region Properties

        /// <summary>
        /// Gets or sets a value that indicates whether the method runs once for every target framework the test project builds.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the method runs once for every target framework; otherwise, <see langword="false"/>. The
        /// default is <see langword="false"/>.
        /// </value>
        /// <remarks>
        /// When <see langword="false"/>, the method runs only for the default target framework: the one matching
        /// the .NET SDK that builds the project, or the project's highest target framework when it does not target that one.
        /// Set <c>&lt;BreakdanceDefaultTargetFramework&gt;</c> in the project file to choose it explicitly.
        /// </remarks>
        public bool PerTfm { get; set; }

        #endregion

    }

}

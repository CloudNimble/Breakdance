using System;
using System.IO;
using System.Linq;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Provides a method that finds the solution <c>dotnet breakdance generate</c> runs <c>dotnet test</c> on.
    /// This class cannot be inherited.
    /// </summary>
    public static class SolutionLocator
    {

        #region Fields

        /// <summary>
        /// Represents the solution file extensions <c>dotnet test</c> accepts: <c>.sln</c>, <c>.slnx</c>, and solution filters (<c>.slnf</c>).
        /// </summary>
        public static readonly string[] SolutionExtensions = [".sln", ".slnx", ".slnf"];

        #endregion

        #region Public Methods

        /// <summary>
        /// Finds the solution file at, or directly in, the specified path.
        /// </summary>
        /// <param name="path">The path of a solution file, or of a folder that contains exactly one solution file.</param>
        /// <returns>
        /// The full path of the solution file.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="path"/> is <see langword="null"/>, empty, or whitespace.
        /// </exception>
        /// <exception cref="FileNotFoundException">
        /// <paramref name="path"/> does not exist, is a file that is not a solution, or is a folder without a solution file.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The folder contains more than one solution file.
        /// </exception>
        /// <example>
        /// <code>
        /// SolutionLocator.Find("src");                     // src/MySolution.slnx
        /// SolutionLocator.Find("src/MySolution.Tests.slnf"); // that solution filter
        /// </code>
        /// </example>
        /// <remarks>
        /// Only the folder itself is searched, as <c>dotnet test</c> does; its subfolders and parents are not.
        /// </remarks>
        public static string Find(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);

            var fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath))
            {
                if (!IsSolution(fullPath))
                {
                    throw new FileNotFoundException($"'{fullPath}' is not a solution file ({string.Join(", ", SolutionExtensions)}).", fullPath);
                }

                return fullPath;
            }

            if (!Directory.Exists(fullPath))
            {
                throw new FileNotFoundException($"'{fullPath}' does not exist.", fullPath);
            }

            var solutions = Directory.GetFiles(fullPath, "*.sln*", SearchOption.TopDirectoryOnly)
                .Where(IsSolution)
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return solutions.Count switch
            {
                0 => throw new FileNotFoundException($"No solution file was found in '{fullPath}'. Use -path to point at the solution file or its folder.", fullPath),
                1 => solutions[0],
                _ => throw new InvalidOperationException($"'{fullPath}' contains more than one solution file ({string.Join(", ", solutions.Select(Path.GetFileName))}). Use -path to choose one."),
            };
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Determines whether a file has a solution file extension.
        /// </summary>
        /// <param name="file">The path of the file.</param>
        /// <returns>
        /// <see langword="true"/> if the file is a <c>.sln</c>, <c>.slnx</c>, or <c>.slnf</c> file; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsSolution(string file) =>
            SolutionExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);

        #endregion

    }

}

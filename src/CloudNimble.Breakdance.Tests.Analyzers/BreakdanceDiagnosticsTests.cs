using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.DotHttp;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Holds every Breakdance diagnostic to the bands, sub-bands and message rule in specs/03-diagnostic-ids.md.
    /// </summary>
    [TestClass]
    public class BreakdanceDiagnosticsTests
    {

        #region Fields

        /// <summary>
        /// The sub-band table from specs/03-diagnostic-ids.md.
        /// </summary>
        private static readonly (int First, int Last, string Name)[] SubBands =
        [
            (100, 199, "Test platform"),
            (200, 299, "Test frameworks"),
            (300, 399, "Target frameworks"),
            (400, 499, "Language version"),
            (900, 999, "Build integration"),
            (1000, 1099, "Signatures"),
            (1100, 1199, "Declaring types and accessibility"),
            (1200, 1299, "Scheduling"),
            (2000, 2099, "VSTest takeover"),
            (2100, 2199, "Microsoft.Testing.Platform entry points"),
            (3000, 3099, "Opt-in values"),
            (3100, 3199, "Attribute forms"),
            (4000, 4099, "Requests"),
            (4100, 4199, "Headers and bodies"),
            (4200, 4299, "Variables"),
            (5000, 5099, "ASP.NET Core and Web API"),
            (5100, 5199, "Blazor"),
            (5200, 5299, "Azurite"),
            (5300, 5399, "DotHttp"),
            (5400, 5499, "Test bases"),
            (7000, 7499, "Obsolete members"),
            (7500, 7999, "Experimental members"),
        ];

        #endregion

        #region Public Methods

        [TestMethod]
        public void SubBands_EachStartsAtAHundred_StaysInOneBand_AndFollowsThePreviousOne()
        {
            SubBands.Where((subBand, index) =>
                    subBand.First % 100 != 0
                    || subBand.First / 1000 != subBand.Last / 1000
                    || subBand.Last < subBand.First
                    || (index > 0 && subBand.First <= SubBands[index - 1].Last))
                .Select(subBand => subBand.Name)
                .Should().BeEmpty();
        }

        [TestMethod]
        public void Descriptors_EachId_IsFourDigitsInAListedSubBand_AndHasItsBandsCategory()
        {
            var descriptors = Descriptors().OrderBy(descriptor => descriptor.Id, StringComparer.Ordinal).ToList();

            descriptors.Where(descriptor => BandCategory(descriptor.Id) != descriptor.Category)
                .Select(descriptor => $"{descriptor.Id} {descriptor.Category}")
                .Should().BeEmpty();
            descriptors.Select(descriptor => $"{descriptor.Id} {descriptor.Category}, {SubBand(descriptor.Id)}").Should().Equal(
                "BREAK0100 Breakdance.Setup, Test platform",
                "BREAK0200 Breakdance.Setup, Test frameworks",
                "BREAK0201 Breakdance.Setup, Test frameworks",
                "BREAK0202 Breakdance.Setup, Test frameworks",
                "BREAK0400 Breakdance.Setup, Language version",
                "BREAK1000 Breakdance.Generators, Signatures",
                "BREAK1001 Breakdance.Generators, Signatures",
                "BREAK1100 Breakdance.Generators, Declaring types and accessibility",
                "BREAK1101 Breakdance.Generators, Declaring types and accessibility",
                "BREAK1102 Breakdance.Generators, Declaring types and accessibility",
                "BREAK2001 Breakdance.EntryPoint, VSTest takeover",
                "BREAK2100 Breakdance.EntryPoint, Microsoft.Testing.Platform entry points",
                "BREAK3000 Breakdance.PublicApi, Opt-in values",
                "BREAK3001 Breakdance.PublicApi, Opt-in values",
                "BREAK3002 Breakdance.PublicApi, Opt-in values",
                "BREAK3100 Breakdance.PublicApi, Attribute forms",
                "BREAK3101 Breakdance.PublicApi, Attribute forms",
                "BREAK4000 Breakdance.Http, Requests",
                "BREAK4001 Breakdance.Http, Requests",
                "BREAK4100 Breakdance.Http, Headers and bodies",
                "BREAK4101 Breakdance.Http, Headers and bodies",
                "BREAK4200 Breakdance.Http, Variables",
                "BREAK5100 Breakdance.Usage, Blazor",
                "BREAK5101 Breakdance.Usage, Blazor",
                "BREAK5102 Breakdance.Usage, Blazor",
                "BREAK5103 Breakdance.Usage, Blazor",
                "BREAK5104 Breakdance.Usage, Blazor",
                "BREAK5105 Breakdance.Usage, Blazor",
                "BREAK5400 Breakdance.Usage, Test bases",
                "BREAK5401 Breakdance.Usage, Test bases",
                "BREAK7001 Breakdance.Lifecycle, Obsolete members",
                "BREAK7002 Breakdance.Lifecycle, Obsolete members",
                "BREAK7005 Breakdance.Lifecycle, Obsolete members");
        }

        [TestMethod]
        public void Descriptors_EachMessage_IsAProblemAndOneFix_AndIsLongerThanItsTitle()
        {
            // specs/03-diagnostic-ids.md, Messages: what is wrong, then one fix. Two sentences, a period at the end, never
            // " or " and never "consider", and a title that names the mistake in fewer words than the message.
            Descriptors()
                .Select(descriptor => (descriptor.Id, Title: descriptor.Title.ToString(CultureInfo.InvariantCulture), Format: descriptor.MessageFormat.ToString(CultureInfo.InvariantCulture)))
                .Where(message => message.Format.Contains(" or ", StringComparison.Ordinal)
                    || message.Format.Contains("consider", StringComparison.OrdinalIgnoreCase)
                    || !message.Format.EndsWith('.')
                    || message.Format.Split(". ").Length != 2
                    || message.Title.Length >= message.Format.Length)
                .Select(message => $"{message.Id}: {message.Format}")
                .Should().BeEmpty();
        }

        [TestMethod]
        public void BreakdanceManifestGeneratorAttribute_IsObsolete_WithBreak7000InTheObsoleteMembersSubBand()
        {
#pragma warning disable BREAK7000 // The test reads the attribute that reports it.
            var obsolete = typeof(BreakdanceManifestGeneratorAttribute).GetCustomAttribute<ObsoleteAttribute>();
#pragma warning restore BREAK7000

            obsolete.Should().NotBeNull();
            obsolete.IsError.Should().BeFalse();
            obsolete.DiagnosticId.Should().Be("BREAK7000");
            SubBand(obsolete.DiagnosticId).Should().Be("Obsolete members");
            obsolete.Message.Should().EndWith(".").And.NotContain(" or ");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Returns the category of the band an id lies in, or <see langword="null"/> when the id is malformed or unbanded.
        /// </summary>
        private static string BandCategory(string id) =>
            id.Length == 9 && id.StartsWith("BREAK", StringComparison.Ordinal) && id.Skip(5).All(char.IsAsciiDigit) && string.CompareOrdinal(id, "BREAK0100") >= 0
                ? id[5] switch
                {
                    '0' => BreakdanceDiagnostics.SetupCategory,
                    '1' => BreakdanceDiagnostics.GeneratorsCategory,
                    '2' => BreakdanceDiagnostics.EntryPointCategory,
                    '3' => BreakdanceDiagnostics.PublicApiCategory,
                    '4' => "Breakdance.Http",
                    '5' => "Breakdance.Usage",
                    '7' => "Breakdance.Lifecycle",
                    _ => null,
                }
                : null;

        /// <summary>
        /// Returns every descriptor Breakdance reports, from the analyzers and from DotHttp.
        /// </summary>
        private static IEnumerable<DiagnosticDescriptor> Descriptors() =>
            typeof(BreakdanceDiagnostics).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Concat(typeof(DotHttpFileParser).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
                .Where(field => field.FieldType == typeof(DiagnosticDescriptor))
                .Select(field => (DiagnosticDescriptor)field.GetValue(null));

        /// <summary>
        /// Returns the name of the sub-band an id lies in.
        /// </summary>
        private static string SubBand(string id) =>
            id.Length == 9 && int.TryParse(id.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? SubBands.Where(subBand => number >= subBand.First && number <= subBand.Last).Select(subBand => subBand.Name).SingleOrDefault() ?? "no sub-band"
                : "no sub-band";

        #endregion

    }

}

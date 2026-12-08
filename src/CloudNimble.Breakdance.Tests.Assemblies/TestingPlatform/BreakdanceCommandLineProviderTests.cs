using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.Testing.Platform.Extensions.CommandLine;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies.TestingPlatform
{

    /// <summary>
    /// Tests the functionality of the <see cref="BreakdanceCommandLineProvider"/>.
    /// </summary>
    [TestClass]
    public class BreakdanceCommandLineProviderTests
    {

        [TestMethod]
        public void BreakdanceCommandLineProvider_Identity_IsTheBreakdanceExtension()
        {
            var provider = new BreakdanceCommandLineProvider();

            provider.Uid.Should().Be("Breakdance");
            provider.DisplayName.Should().Be("Breakdance");
            provider.Description.Should().Be("Generates Breakdance baselines.");
            provider.Version.Should().Be(typeof(BreakdanceCommandLineProvider).Assembly.GetName().Version.ToString());
        }

        [TestMethod]
        public void BreakdanceCommandLineProvider_GetCommandLineOptions_ReturnsGenerateOption()
        {
            var provider = new BreakdanceCommandLineProvider();

            var option = provider.GetCommandLineOptions().Should().ContainSingle().Subject;

            option.Name.Should().Be("breakdance-generate");
            option.Arity.Should().Be(ArgumentArity.Zero);
            option.IsHidden.Should().BeFalse();
            option.Description.Should().Be("Run every Breakdance baseline generator on this target framework's runtime, then exit without running tests.");
        }

        [TestMethod]
        public async Task BreakdanceCommandLineProvider_IsEnabledAsync_ReturnsTrue()
        {
            var provider = new BreakdanceCommandLineProvider();

            (await provider.IsEnabledAsync()).Should().BeTrue();
        }

        [TestMethod]
        public async Task BreakdanceCommandLineProvider_ValidateOptionArgumentsAsync_ReturnsValid()
        {
            var provider = new BreakdanceCommandLineProvider();
            var option = provider.GetCommandLineOptions().Single();

            var result = await provider.ValidateOptionArgumentsAsync(option, []);

            result.IsValid.Should().BeTrue();
            result.ErrorMessage.Should().BeNull();
        }

    }

}

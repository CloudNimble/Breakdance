using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies.TestingPlatform
{

    /// <summary>
    /// Tests the functionality of the <see cref="BreakdanceGenerateLifetime"/>.
    /// </summary>
    /// <remarks>
    /// The members tested here never read the command line, so the lifetime is created without one. A generator that returns
    /// makes <see cref="BreakdanceGenerateLifetime.BeforeRunAsync"/> end the process, so only a generator that throws is
    /// tested.
    /// </remarks>
    [TestClass]
    public class BreakdanceGenerateLifetimeTests
    {

        #region Properties

        /// <summary>
        /// Gets or sets the test context for the current test.
        /// </summary>
        public TestContext TestContext { get; set; }

        #endregion

        #region Tests

        [TestMethod]
        public void BreakdanceGenerateLifetime_Identity_IsTheBreakdanceExtension()
        {
            var lifetime = new BreakdanceGenerateLifetime(null, () => Task.FromResult(0));

            lifetime.Uid.Should().Be("Breakdance");
            lifetime.DisplayName.Should().Be("Breakdance");
            lifetime.Description.Should().Be("Generates Breakdance baselines.");
            lifetime.Version.Should().Be(typeof(BreakdanceGenerateLifetime).Assembly.GetName().Version.ToString());
        }

        [TestMethod]
        public void BreakdanceGenerateLifetime_AfterRunAsync_CompletesWithoutGenerating()
        {
            var generated = false;
            var lifetime = new BreakdanceGenerateLifetime(null, () =>
            {
                generated = true;
                return Task.FromResult(0);
            });

            var task = lifetime.AfterRunAsync(1, TestContext.CancellationToken);

            task.IsCompletedSuccessfully.Should().BeTrue();
            generated.Should().BeFalse();
        }

        [TestMethod]
        public async Task BreakdanceGenerateLifetime_WhenWrappersRun_IsNotEnabled()
        {
            var lifetime = new BreakdanceGenerateLifetime(null, () => Task.FromResult(0), runWrappers: true);

            (await lifetime.IsEnabledAsync()).Should().BeFalse();
        }

        [TestMethod]
        public async Task BreakdanceGenerateLifetime_BeforeRunAsync_GeneratorThrows_ExceptionSurfaces()
        {
            var calls = 0;
            var lifetime = new BreakdanceGenerateLifetime(null, () =>
            {
                calls++;
                return Task.FromException<int>(new InvalidOperationException("The generator failed."));
            });

            Func<Task> act = () => lifetime.BeforeRunAsync(TestContext.CancellationToken);

            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The generator failed.");
            calls.Should().Be(1);
        }

        #endregion

    }

}

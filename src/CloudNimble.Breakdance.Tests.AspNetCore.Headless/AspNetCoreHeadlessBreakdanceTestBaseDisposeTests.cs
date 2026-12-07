using CloudNimble.Breakdance.AspNetCore.Headless;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Disposal paths on <see cref="AspNetCoreHeadlessBreakdanceTestBase"/>.
    /// </summary>
    [TestClass]
    public class AspNetCoreHeadlessBreakdanceTestBaseDisposeTests
    {

        #region Public Methods

        /// <summary>
        /// Sync dispose after setup must drop the page and host.
        /// </summary>
        [TestMethod]
        public async Task Dispose_AfterSetup_ReleasesHost()
        {
            var sut = new AspNetCoreHeadlessBreakdanceTestBase
            {
                ConfigureApp = HeadlessTestPages.Map
            };
            await sut.TestSetupAsync();
            sut.HasPage.Should().BeTrue();
            sut.Dispose();
            sut.HasPage.Should().BeFalse();
            sut.HostApplication.Should().BeNull();
        }

        /// <summary>
        /// Sync dispose without setup is a no-op.
        /// </summary>
        [TestMethod]
        public void Dispose_WithoutSetup_Completes()
        {
            var sut = new AspNetCoreHeadlessBreakdanceTestBase();
            sut.Dispose();
            sut.HasPage.Should().BeFalse();
        }

        /// <summary>
        /// The unmanaged dispose path must not touch the host.
        /// </summary>
        [TestMethod]
        public async Task Dispose_Unmanaged_LeavesHost()
        {
            var sut = new DisposeHarness
            {
                ConfigureApp = HeadlessTestPages.Map
            };
            await sut.TestSetupAsync();
            try
            {
                sut.DisposeUnmanaged();
                sut.HasPage.Should().BeTrue();
            }
            finally
            {
                await sut.TestTearDownAsync();
                sut.Dispose();
            }
        }

        /// <summary>
        /// Async dispose after setup must drop the page and host.
        /// </summary>
        [TestMethod]
        public async Task DisposeAsync_AfterSetup_ReleasesHost()
        {
            var sut = new AspNetCoreHeadlessBreakdanceTestBase
            {
                ConfigureApp = HeadlessTestPages.Map
            };
            await sut.TestSetupAsync();
            await sut.DisposeAsync();
            sut.HasPage.Should().BeFalse();
            sut.HostApplication.Should().BeNull();
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.DisposePageAsync"/> is a no-op when no page is open.
        /// </summary>
        [TestMethod]
        public async Task DisposePageAsync_WithoutPage_Completes()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase();
            await sut.DisposePageAsync();
            sut.HasPage.Should().BeFalse();
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.StopHostAsync"/> is a no-op when no host is running.
        /// </summary>
        [TestMethod]
        public async Task StopHostAsync_WithoutHost_Completes()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase();
            await sut.StopHostAsync();
            sut.AppUrl.Should().BeNull();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Exposes the protected <c>Dispose(bool)</c> path.
        /// </summary>
        private sealed class DisposeHarness : AspNetCoreHeadlessBreakdanceTestBase
        {

            /// <summary>
            /// Calls <c>Dispose(false)</c>.
            /// </summary>
            public void DisposeUnmanaged() => Dispose(false);

        }

        #endregion

    }

}

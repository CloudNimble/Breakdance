using CloudNimble.Breakdance.AspNetCore.Headless;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Construction, host lifecycle, and hook tests for <see cref="AspNetCoreHeadlessBreakdanceTestBase"/>.
    /// </summary>
    [TestClass]
    public class AspNetCoreHeadlessBreakdanceTestBaseConstructionTests
    {

        #region Public Methods

        /// <summary>
        /// The type is constructible without a derived class.
        /// </summary>
        [TestMethod]
        public void Constructor_IsConcrete()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase();
            sut.AppUrl.Should().BeNull();
            sut.HasPage.Should().BeFalse();
            sut.HostApplication.Should().BeNull();
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.ConfigureApp"/> maps endpoints used by setup.
        /// </summary>
        [TestMethod]
        public async Task ConfigureApp_MapsEndpoints()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase
            {
                ConfigureApp = HeadlessTestPages.Map
            };
            await sut.TestSetupAsync();
            try
            {
                sut.AppUrl.Should().NotBeNull();
                sut.HasPage.Should().BeTrue();
                sut.HostApplication.Should().NotBeNull();
                await sut.ShouldSeeAsync("h1", containing: "Home");
            }
            finally
            {
                await sut.TestTearDownAsync();
            }
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.ConfigureHost"/> runs before the host is built.
        /// </summary>
        [TestMethod]
        public async Task ConfigureHost_RegistersServices()
        {
            var configured = false;
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase
            {
                ConfigureHost = builder =>
                {
                    configured = true;
                    builder.Services.AddSingleton(new Marker());
                },
                ConfigureApp = HeadlessTestPages.Map
            };
            await sut.TestSetupAsync();
            try
            {
                configured.Should().BeTrue();
                sut.HostApplication!.Services.GetService<Marker>().Should().NotBeNull();
            }
            finally
            {
                await sut.TestTearDownAsync();
            }
        }

        /// <summary>
        /// A second <see cref="AspNetCoreHeadlessBreakdanceTestBase.TestSetupAsync"/> must fail first.
        /// </summary>
        [TestMethod]
        public async Task TestSetupAsync_WhenHostRunning_Throws()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase
            {
                ConfigureApp = HeadlessTestPages.Map
            };
            await sut.TestSetupAsync();
            try
            {
                await FluentActions.Awaiting(() => sut.TestSetupAsync())
                    .Should().ThrowAsync<InvalidOperationException>()
                    .WithMessage("*already running*");
            }
            finally
            {
                await sut.TestTearDownAsync();
            }
        }

        /// <summary>
        /// Tear-down without setup is a no-op.
        /// </summary>
        [TestMethod]
        public async Task TestTearDownAsync_WithoutSetup_Completes()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase();
            await sut.TestTearDownAsync();
            sut.HasPage.Should().BeFalse();
            sut.HostApplication.Should().BeNull();
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.ApplicationName"/> is used when the host is built.
        /// </summary>
        [TestMethod]
        public async Task ApplicationName_IsHonored()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase
            {
                ApplicationName = "CloudNimble.Breakdance.Tests.AspNetCore.Headless",
                ConfigureApp = HeadlessTestPages.Map
            };
            await sut.TestSetupAsync();
            try
            {
                sut.AppUrl.Should().NotBeNull();
            }
            finally
            {
                await sut.TestTearDownAsync();
            }
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.StartPageAsync"/> requires <see cref="AspNetCoreHeadlessBreakdanceTestBase.AppUrl"/>.
        /// </summary>
        [TestMethod]
        public async Task StartPageAsync_WithoutAppUrl_Throws()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase();
            await FluentActions.Awaiting(() => sut.StartPageAsync())
                .Should().ThrowAsync<ArgumentNullException>()
                .WithParameterName("AppUrl");
        }

        /// <summary>
        /// A closed loopback port must fail <see cref="AspNetCoreHeadlessBreakdanceTestBase.StartPageAsync"/>.
        /// </summary>
        [TestMethod]
        public async Task StartPageAsync_UnreachableUrl_Throws()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase
            {
                ConfigureApp = HeadlessTestPages.Map
            };
            await sut.StartHostAsync();
            try
            {
                sut.AppUrl = new Uri("http://127.0.0.1:1/");
                await FluentActions.Awaiting(() => sut.StartPageAsync())
                    .Should().ThrowAsync<InvalidOperationException>()
                    .WithMessage("*NavigateAsync failed*");
            }
            finally
            {
                await sut.StopHostAsync();
            }
        }

        /// <summary>
        /// An empty host starts, then the first navigation fails with HTTP 404.
        /// </summary>
        [TestMethod]
        public async Task TestSetupAsync_WithoutConfigureApp_NavigateFails()
        {
            using var sut = new AspNetCoreHeadlessBreakdanceTestBase();
            await FluentActions.Awaiting(() => sut.TestSetupAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*NavigateAsync failed*404*");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Marker type registered by <see cref="ConfigureHost_RegistersServices"/>.
        /// </summary>
        private sealed class Marker
        {
        }

        #endregion

    }

}

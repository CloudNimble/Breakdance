using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Security.Principal;
using System.Threading;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Tests the members of <see cref="BreakdanceTestBase"/> that set <see cref="Thread.CurrentPrincipal"/> and
    /// <see cref="ClaimsPrincipal.ClaimsPrincipalSelector"/>.
    /// </summary>
    /// <remarks>
    /// Both are process-wide, so the class does not run in parallel with other tests and restores them after each test.
    /// </remarks>
    [TestClass]
    [DoNotParallelize]
    public class BreakdanceTestBaseClaimsPrincipalTests
    {

        #region Fields

        /// <summary>
        /// The principal of the test thread before the test ran.
        /// </summary>
        private IPrincipal _originalPrincipal;

        /// <summary>
        /// The claims principal selector before the test ran, which is <see langword="null"/> unless something set one.
        /// </summary>
        private Func<ClaimsPrincipal> _originalSelector;

        #endregion

        #region Test Lifecycle

        [TestInitialize]
        public void TestInitialize()
        {
            _originalPrincipal = Thread.CurrentPrincipal;
            _originalSelector = ClaimsPrincipal.ClaimsPrincipalSelector;
        }

        [TestCleanup]
        public void TestCleanup()
        {
            Thread.CurrentPrincipal = _originalPrincipal;
            ClaimsPrincipal.ClaimsPrincipalSelector = _originalSelector;
        }

        #endregion

        #region Tests

        [TestMethod]
        public void BreakdanceTestBase_SetClaimsPrincipalSelectorToThreadPrincipal_CurrentIsThreadPrincipal()
        {
            ClaimsPrincipal.ClaimsPrincipalSelector = () => new ClaimsPrincipal();
            var principal = new ClaimsPrincipal(new ClaimsIdentity("Manual"));

            BreakdanceTestBase.SetClaimsPrincipalSelectorToThreadPrincipal();
            Thread.CurrentPrincipal = principal;

            ClaimsPrincipal.Current.Should().BeSameAs(principal);
        }

        [TestMethod]
        public void BreakdanceTestBase_SetClaimsPrincipalSelectorToThreadPrincipal_NoThreadPrincipal_CurrentIsNull()
        {
            ClaimsPrincipal.ClaimsPrincipalSelector = () => new ClaimsPrincipal();

            BreakdanceTestBase.SetClaimsPrincipalSelectorToThreadPrincipal();
            Thread.CurrentPrincipal = null;

            ClaimsPrincipal.Current.Should().BeNull();
        }

        [TestMethod]
        public void BreakdanceTestBase_SetClaimsPrincipalSelectorToThreadPrincipal_Claims_SetsSelectorAndPrincipal()
        {
            ClaimsPrincipal.ClaimsPrincipalSelector = () => new ClaimsPrincipal();
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "user@example.com"),
                new(ClaimTypes.Role, "Administrator"),
            };

            BreakdanceTestBase.SetClaimsPrincipalSelectorToThreadPrincipal(claims);

            var current = ClaimsPrincipal.Current;
            current.Should().BeSameAs(Thread.CurrentPrincipal);
            current.Identity.IsAuthenticated.Should().BeTrue();
            current.Identity.AuthenticationType.Should().Be("BreakdanceTests");
            current.Identity.Name.Should().Be("user@example.com");
            current.IsInRole("Administrator").Should().BeTrue();
            current.IsInRole("Guest").Should().BeFalse();
            current.Claims.Should().HaveCount(2);
        }

        [TestMethod]
        public void BreakdanceTestBase_SetClaimsPrincipalSelectorToThreadPrincipal_Claims_CustomTypes()
        {
            ClaimsPrincipal.ClaimsPrincipalSelector = () => new ClaimsPrincipal();
            var claims = new List<Claim>
            {
                new("name", "Robert"),
                new("group", "Maintainers"),
                new(ClaimTypes.Role, "Administrator"),
            };

            BreakdanceTestBase.SetClaimsPrincipalSelectorToThreadPrincipal(claims, "Custom", "name", "group");

            var current = ClaimsPrincipal.Current;
            current.Should().BeSameAs(Thread.CurrentPrincipal);
            current.Identity.AuthenticationType.Should().Be("Custom");
            current.Identity.Name.Should().Be("Robert");
            current.IsInRole("Maintainers").Should().BeTrue();
            current.IsInRole("Administrator").Should().BeFalse();
        }

        [TestMethod]
        public void BreakdanceTestBase_SetClaimsPrincipalSelectorToThreadPrincipal_Claim_SetsSelectorAndPrincipal()
        {
            ClaimsPrincipal.ClaimsPrincipalSelector = () => new ClaimsPrincipal();

            BreakdanceTestBase.SetClaimsPrincipalSelectorToThreadPrincipal(new Claim(ClaimTypes.NameIdentifier, "user@example.com"));

            var current = ClaimsPrincipal.Current;
            current.Should().BeSameAs(Thread.CurrentPrincipal);
            current.Identity.AuthenticationType.Should().Be("BreakdanceTests");
            current.Identity.Name.Should().Be("user@example.com");
            current.Claims.Should().ContainSingle().Which.Value.Should().Be("user@example.com");
        }

        [TestMethod]
        public void BreakdanceTestBase_SetClaimsPrincipalSelectorToThreadPrincipal_Claim_CustomTypes()
        {
            ClaimsPrincipal.ClaimsPrincipalSelector = () => new ClaimsPrincipal();

            BreakdanceTestBase.SetClaimsPrincipalSelectorToThreadPrincipal(new Claim("group", "Maintainers"), "Custom", "name", "group");

            var current = ClaimsPrincipal.Current;
            current.Should().BeSameAs(Thread.CurrentPrincipal);
            current.Identity.AuthenticationType.Should().Be("Custom");
            current.Identity.Name.Should().BeNull();
            current.IsInRole("Maintainers").Should().BeTrue();
        }

        [TestMethod]
        public void BreakdanceTestBase_SetThreadPrincipal_Claims_SetsPrincipalAndLeavesSelector()
        {
            var selected = new ClaimsPrincipal();
            Func<ClaimsPrincipal> selector = () => selected;
            ClaimsPrincipal.ClaimsPrincipalSelector = selector;
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "user@example.com"),
                new(ClaimTypes.Role, "Administrator"),
            };

            BreakdanceTestBase.SetThreadPrincipal(claims);

            var principal = Thread.CurrentPrincipal.Should().BeOfType<ClaimsPrincipal>().Subject;
            principal.Identity.AuthenticationType.Should().Be("BreakdanceTests");
            principal.Identity.Name.Should().Be("user@example.com");
            principal.IsInRole("Administrator").Should().BeTrue();
            ClaimsPrincipal.ClaimsPrincipalSelector.Should().BeSameAs(selector);
            ClaimsPrincipal.Current.Should().BeSameAs(selected);
        }

        [TestMethod]
        public void BreakdanceTestBase_SetThreadPrincipal_Claims_CustomTypes()
        {
            var claims = new List<Claim>
            {
                new("name", "Robert"),
                new("group", "Maintainers"),
            };

            BreakdanceTestBase.SetThreadPrincipal(claims, "Custom", "name", "group");

            var principal = Thread.CurrentPrincipal.Should().BeOfType<ClaimsPrincipal>().Subject;
            principal.Identity.AuthenticationType.Should().Be("Custom");
            principal.Identity.Name.Should().Be("Robert");
            principal.IsInRole("Maintainers").Should().BeTrue();
        }

        [TestMethod]
        public void BreakdanceTestBase_SetThreadPrincipal_Claim_SetsPrincipal()
        {
            BreakdanceTestBase.SetThreadPrincipal(new Claim(ClaimTypes.Role, "Administrator"));

            var principal = Thread.CurrentPrincipal.Should().BeOfType<ClaimsPrincipal>().Subject;
            principal.Identity.AuthenticationType.Should().Be("BreakdanceTests");
            principal.Identity.Name.Should().BeNull();
            principal.IsInRole("Administrator").Should().BeTrue();
            principal.Claims.Should().ContainSingle().Which.Type.Should().Be(ClaimTypes.Role);
        }

        [TestMethod]
        public void BreakdanceTestBase_SetThreadPrincipal_Claim_CustomTypes()
        {
            BreakdanceTestBase.SetThreadPrincipal(new Claim("name", "Robert"), "Custom", "name", "group");

            var principal = Thread.CurrentPrincipal.Should().BeOfType<ClaimsPrincipal>().Subject;
            principal.Identity.AuthenticationType.Should().Be("Custom");
            principal.Identity.Name.Should().Be("Robert");
        }

        #endregion

    }

}

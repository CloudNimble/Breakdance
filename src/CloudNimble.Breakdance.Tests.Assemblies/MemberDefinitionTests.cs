using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Pins what <see cref="MemberDefinition"/> holds for the arguments it is created with.
    /// </summary>
    [TestClass]
    public class MemberDefinitionTests
    {

        #region Public Methods

        [TestMethod]
        public void MemberDefinition_Constructor_KeepsTheDeclarationAndTheAttributeList()
        {
            var attributes = new List<string> { "[System.ObsoleteAttribute]" };

            var definition = new MemberDefinition("public int Count()", attributes);

            definition.MemberName.Should().Be("public int Count()");
            definition.Attributes.Should().BeSameAs(attributes);
        }

        [TestMethod]
        public void MemberDefinition_Constructor_NullAttributes_BecomeAnEmptyList()
        {
            var definition = new MemberDefinition("public int Count()", null);

            definition.MemberName.Should().Be("public int Count()");
            definition.Attributes.Should().NotBeNull().And.BeEmpty();
        }

        #endregion

    }

}

using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Pins what <see cref="TypeDefinition"/> holds for the arguments it is created with.
    /// </summary>
    [TestClass]
    public class TypeDefinitionTests
    {

        #region Public Methods

        [TestMethod]
        public void TypeDefinition_Constructor_KeepsTheDeclarationAndTheLists()
        {
            var attributes = new List<string> { "[System.ObsoleteAttribute]" };
            var members = new List<MemberDefinition> { new("public Widget()", null), new("public int Count()", null) };

            var definition = new TypeDefinition("public class MyLib.Widget", attributes, members);

            definition.TypeName.Should().Be("public class MyLib.Widget");
            definition.Attributes.Should().BeSameAs(attributes);
            definition.Members.Should().BeSameAs(members);
        }

        [TestMethod]
        public void TypeDefinition_Constructor_NullAttributesAndMembers_BecomeEmptyLists()
        {
            var definition = new TypeDefinition("public class MyLib.Widget", null, null);

            definition.TypeName.Should().Be("public class MyLib.Widget");
            definition.Attributes.Should().NotBeNull().And.BeEmpty();
            definition.Members.Should().NotBeNull().And.BeEmpty();
        }

        [TestMethod]
        public void TypeDefinition_DebuggerDisplay_ShowsTheDeclarationAndTheCounts()
        {
            var attributes = new List<string> { "[System.ObsoleteAttribute]" };
            var members = new List<MemberDefinition> { new("public Widget()", null), new("public int Count()", null) };

            new TypeDefinition("public class MyLib.Widget", attributes, members).DebuggerDisplay
                .Should().Be("TypeName: public class MyLib.Widget, AttributeCount: 1, MemberCount: 2");
            new TypeDefinition("public class MyLib.Widget", null, null).DebuggerDisplay
                .Should().Be("TypeName: public class MyLib.Widget, AttributeCount: 0, MemberCount: 0");
        }

        #endregion

    }

}

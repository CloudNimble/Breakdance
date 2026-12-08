using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.SampleApis;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    [TestClass]
    public class PublicApiHelpersTests
    {

        [TestMethod]
        public void PublicApiHelpers_GenerateMemberDefinitions_SomeStaticClass()
        {
            var type = typeof(SomeStaticClass);
            var classResult = PublicApiHelpers.GenerateMemberDefinitions(type);

            classResult.Should().NotBeNullOrEmpty();
        }

        [TestMethod]
        public void PublicApiHelpers_GenerateTypeDefinitionsForAssembly_Breakdance()
        {
            var definitions = PublicApiHelpers.GenerateTypeDefinitionsForAssembly("CloudNimble.Breakdance.Assemblies.dll");
            definitions.Should().NotBeNullOrEmpty();
            definitions.Should().HaveCount(30);
        }

        [TestMethod]
        public void PublicApiHelpers_GetPublicApiSurfaceReport_Breakdance()
        {
            var report = PublicApiHelpers.GetPublicApiSurfaceReport("CloudNimble.Breakdance.Assemblies.dll");
            report.Should().NotBeNullOrWhiteSpace();
        }

        [TestMethod]
        public void PublicApiHelpers_GetPublicApiSurfaceReport_FluentAssertions()
        {
            var report = PublicApiHelpers.GetPublicApiSurfaceReport("FluentAssertions.dll");
            report.Should().NotBeNullOrWhiteSpace();
        }

        [TestMethod]
        public void PublicApiHelpers_GetPublicApiSurfaceReport_UnknownAssembly()
        {
            var report = PublicApiHelpers.GetPublicApiSurfaceReport("Azkaban.dll");
            report.Should().BeNullOrWhiteSpace();
        }

        [TestMethod]
        public void PublicApiHelpers_Constructor_StartsWithNoAssemblies()
        {
            var helpers = new PublicApiHelpers();

            new PrivateObject(helpers).GetField("assemblies").Should().BeOfType<List<Assembly>>().Which.Should().BeEmpty();
        }

        [TestMethod]
        public void PublicApiHelpers_GenerateMemberDefinitions_SomeDesignerClass_ListsMembersByKindThenName()
        {
            var definitions = PublicApiHelpers.GenerateMemberDefinitions(typeof(SomeDesignerClass));

            definitions.Select(c => c.MemberName).Should().Equal(
                "public SomeDesignerClass()",
                "int Count { public get; public set; }",
                "private void ResetCount()",
                "private bool ShouldSerializeCount()");
            definitions.Should().OnlyContain(c => c.Attributes.Count == 0);
        }

        [TestMethod]
        public void PublicApiHelpers_GenerateMemberDefinitions_SomeIndexerClass_ListsIndexerOverloadsByParameters()
        {
            var definitions = PublicApiHelpers.GenerateMemberDefinitions(typeof(SomeIndexerClass));

            definitions.Select(c => c.MemberName).Should().Equal(
                "public SomeIndexerClass()",
                "int Item[int index] { public get; public set; }",
                "string Item[string key] { public get; }",
                "string Item[string key, int index] { public get; }");
        }

        [TestMethod]
        public void PublicApiHelpers_GenerateTypeDefinitionsForAssembly_TypeConverter_IsReportedLikeAnyOtherClass()
        {
            var definitions = PublicApiHelpers.GenerateTypeDefinitionsForAssembly(typeof(SomeTypeConverter).Assembly.Location, c => c == typeof(SomeTypeConverter));

            definitions.Should().ContainSingle();
            definitions[0].TypeName.Should().Be("public class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeTypeConverter : System.ComponentModel.TypeConverter");
            definitions[0].Attributes.Should().BeEmpty();
            definitions[0].Members.Select(c => c.MemberName).Should().Equal("public SomeTypeConverter()");
        }

        [TestMethod]
        public void PublicApiHelpers_GenerateTypeDefinitionsForAssembly_NestedTypes_AreReportedWhenADerivedTypeCanSeeThem()
        {
            var definitions = PublicApiHelpers.GenerateTypeDefinitionsForAssembly(typeof(SomeOuterClass).Assembly.Location, c => c == typeof(SomeOuterClass) || c.DeclaringType == typeof(SomeOuterClass));

            definitions.Select(c => c.TypeName).Should().Equal(
                "public class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeOuterClass",
                "private protected class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeOuterClass+PrivateProtectedInner",
                "protected class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeOuterClass+ProtectedInner",
                "protected internal class CloudNimble.Breakdance.Tests.Assemblies.SampleApis.SomeOuterClass+ProtectedInternalInner");
        }

        [TestMethod]
        public void PublicApiHelpers_GetPublicApiSurfaceReport_AssemblyList_MapsEachEntryToItsReport()
        {
            var reports = PublicApiHelpers.GetPublicApiSurfaceReport(["CloudNimble.Breakdance.Assemblies.dll", "Azkaban.dll"]);

            reports.Should().HaveCount(2);
            reports["CloudNimble.Breakdance.Assemblies.dll"].Should().Be(PublicApiHelpers.GetPublicApiSurfaceReport("CloudNimble.Breakdance.Assemblies.dll"));
            reports["Azkaban.dll"].Should().BeEmpty("an assembly that cannot be loaded has an empty report");
        }

        [TestMethod]
        public void PublicApiHelpers_GetPublicApiSurfaceReport_EmptyAssemblyList_IsEmpty()
        {
            PublicApiHelpers.GetPublicApiSurfaceReport([]).Should().BeEmpty();
        }

    }

}

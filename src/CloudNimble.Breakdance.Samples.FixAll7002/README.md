# BREAK7002 Fix All check

A solution for the Visual Studio question: when Fix All removes `[BreakdanceTestAssembly]`, does it also run
`RemoveTestAssemblyItemsOperation` and delete the `<AssemblyAttribute>` item from the project file?

Alpha and Beta each have that item and no C# `[assembly: BreakdanceTestAssembly]`. Both set
`UseBreakdanceBuildTransitive`, so they import `buildTransitive/Breakdance.Assemblies.props` and `.targets` from this
repository and reference `Breakdance.Analyzers` as an analyzer. This solution is not part of `Breakdance.slnx`. A
command-line build fails with BREAK7002 until the items are gone. That is the point.

Open [FixAll7002.slnx](FixAll7002.slnx).

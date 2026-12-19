# Breakdance (dotnet tool)

The `dotnet breakdance` command-line tool. It generates the baselines your Breakdance tests compare against, and upgrades a solution.

[![Breakdance on NuGet](https://img.shields.io/nuget/vpre/Breakdance?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance) [![Breakdance downloads](https://img.shields.io/nuget/dt/Breakdance?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance)

This package replaces Breakdance.Tools, which is deprecated on nuget.org.

## Install

```bash
dotnet tool install --global Breakdance
```

## Commands

### generate

```bash
dotnet breakdance generate
```

Runs `dotnet test` once on the solution, with `--breakdance-generate` on Microsoft.Testing.Platform or `-p:BreakdanceGenerate=true` on VSTest. Every method marked `[BreakdanceBaseline]`, and every generated Public API baseline writer, runs in its own test application on that target framework's runtime. The tool lists each application as `Generated:` or `FAILED:` and exits with `0` when every Breakdance test application succeeded.

| Option | Meaning | Default |
| --- | --- | --- |
| `-path <path>` | The solution file (`.sln`, `.slnx`, `.slnf`), or the folder that contains it | Current folder |
| `-config <configuration>` | The build configuration | `Debug` |

In VSTest mode, the tool adds a block labeled `Breakdance` to the `Directory.Build.targets` next to your solution, creating the file if needed, so that test projects without Breakdance don't run their tests during generation.

### upgrade

```bash
dotnet breakdance upgrade
```

Removes the obsolete `[BreakdanceTestAssembly]` items, restores the solution, and applies every Breakdance code fix, including `[BreakdanceManifestGenerator]`, a `TestContext` property on a Breakdance test class, and `LangVersion` when the project is below C# 14. A file compiled for more than one target framework is written once. It then replaces Breakdance.Extensions.MSTest2 with Breakdance.Assemblies at the same version. Takes the same `-path` option.

## Target frameworks

Runs on .NET 11 and .NET 10.

## Related packages

- [Breakdance.Assemblies](https://www.nuget.org/packages/Breakdance.Assemblies): `[BreakdanceBaseline]`, Public API baselines, and the test base classes.

## Links

- [Guide: baselines](https://easyaf.nimbleapps.cloud/breakdance/guides/baselines)
- [Guide: test context](https://easyaf.nimbleapps.cloud/breakdance/guides/test-context)
- [API reference: Tools](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/Tools)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

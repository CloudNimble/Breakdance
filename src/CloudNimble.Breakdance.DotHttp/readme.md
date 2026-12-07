# Breakdance.DotHttp

Write API tests in the `.http` file format that Visual Studio and VS Code use. A source generator turns each `.http` file into a test class, and reports errors in the file at build time.

[![Breakdance.DotHttp on NuGet](https://img.shields.io/nuget/vpre/Breakdance.DotHttp?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.DotHttp) [![Breakdance.DotHttp downloads](https://img.shields.io/nuget/dt/Breakdance.DotHttp?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.DotHttp)

## What it does

- Every `.http` file in the project becomes a partial test class deriving from `DotHttpTestBase`, with one test per request. MSTest is the default; set `BreakdanceDotHttp_TestFramework` to `XUnit` for xUnit.
- Variables (`@baseUrl = ...`), dynamic values such as `{{$guid}}`, environment files, and request chaining (`{{login.response.body.$.token}}`) are resolved at run time.
- Each generated test checks the status code, content type, and body for error patterns with `DotHttpAssertions`. MSBuild properties turn each check off.
- Each request gets `On<Name>Setup` and `On<Name>Assert` partial methods, so you can add setup and assertions in your own file.
- Errors in a `.http` file are reported as `BREAK4000`–`BREAK4200` diagnostics.

## Install

```bash
dotnet add package Breakdance.DotHttp
```

## Example

Add an `api.http` file to the test project:

```http
@baseUrl = https://localhost:5001

### Get all users
# @name GetAllUsers
GET {{baseUrl}}/users
Accept: application/json
```

On build, the generator adds a class `ApiTests` with a test method `GetAllUsers` that sends the request and checks the response. The class lives in the project's root namespace.

You can also build requests in code:

```csharp
using CloudNimble.Breakdance.DotHttp;
using CloudNimble.Breakdance.DotHttp.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;

[TestClass]
public class UsersTests : DotHttpTestBase
{
    [TestMethod]
    public async Task GetUsers_ReturnsSuccess()
    {
        SetVariable("baseUrl", "https://localhost:5001");

        var response = await SendRequestAsync(new DotHttpRequest
        {
            Method = "GET",
            Url = "{{baseUrl}}/users",
            Name = "getUsers"
        });

        await DotHttpAssertions.AssertStatusCodeAsync(response, 200);
    }
}
```

## Target frameworks

.NET 11, .NET 10, and .NET Standard 2.0.

## Related packages

- [Breakdance.Assemblies](https://www.nuget.org/packages/Breakdance.Assemblies): `ResponseSnapshotCaptureHandler` and `ResponseSnapshotReplayHandler` record and replay real responses.
- [Breakdance.AspNetCore](https://www.nuget.org/packages/Breakdance.AspNetCore): test an ASP.NET Core API in memory.

## Links

- [Guide: testing with .http files](https://easyaf.nimbleapps.cloud/breakdance/guides/web/snapshots/requests)
- [Breakdance diagnostics](https://easyaf.nimbleapps.cloud/breakdance/breakdance-diagnostics)
- [API reference: DotHttp](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/DotHttp)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

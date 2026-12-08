# Breakdance.WebApi

Test ASP.NET Web API 2 controllers on .NET Framework 4.8 through an in-memory `HttpServer`, with no port and no IIS.

[![Breakdance.WebApi on NuGet](https://img.shields.io/nuget/vpre/Breakdance.WebApi?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.WebApi) [![Breakdance.WebApi downloads](https://img.shields.io/nuget/dt/Breakdance.WebApi?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.WebApi)

## What it does

- `WebApiTestHelpers.GetTestableHttpClient` returns an `HttpClient` wired to an in-memory `HttpServer` whose `HttpConfiguration` maps attribute routes and always includes error details.
- `GetTestableHttpServer` and `GetTestableHttpClient` extension methods on `HttpConfiguration` do the same for a configuration you build yourself.
- `ExecuteTestRequest` on `HttpClient` builds the URL from a host (`http://localhost/` by default), a route prefix (`api/tests/` by default), and a resource, then sends the request.
- `HttpClientHelpers.GetTestableHttpRequestMessage` builds a request without sending it.

For ASP.NET Core, use Breakdance.AspNetCore.

## Install

```bash
dotnet add package Breakdance.WebApi
```

## Example

```csharp
using Microsoft.VisualStudio.TestTools.UnitTesting;
using CloudNimble.Breakdance.WebApi;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

[TestClass]
public class UsersApiTests
{
    [TestMethod]
    public async Task GetUsers_ReturnsOk()
    {
        var client = WebApiTestHelpers.GetTestableHttpClient();

        var response = await client.ExecuteTestRequest(HttpMethod.Get, resource: "users");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
```

The request goes to `http://localhost/api/tests/users`. Controllers are found in the assemblies the test project references.

## Target frameworks

.NET Framework 4.8. Depends on Microsoft.AspNet.WebApi.Core 5.2, Newtonsoft.Json, and Flurl.

## Related packages

- [Breakdance.AspNetCore](https://www.nuget.org/packages/Breakdance.AspNetCore): the ASP.NET Core equivalent.

## Links

- [Guide: ASP.NET Classic Web API testing](https://easyaf.nimbleapps.cloud/breakdance/guides/web/aspnet-classic-rest)
- [API reference: WebApi](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/WebApi)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

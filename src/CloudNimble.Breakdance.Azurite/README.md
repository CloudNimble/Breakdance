# Breakdance.Azurite

Run tests against Azure Blob, Queue, and Table storage in an Azurite instance that Breakdance starts, configures, and stops for you.

[![Breakdance.Azurite on NuGet](https://img.shields.io/nuget/vpre/Breakdance.Azurite?label=nuget&logo=nuget)](https://www.nuget.org/packages/Breakdance.Azurite) [![Breakdance.Azurite downloads](https://img.shields.io/nuget/dt/Breakdance.Azurite?label=downloads&logo=nuget)](https://www.nuget.org/packages/Breakdance.Azurite)

## What it does

- `AzuriteBreakdanceTestBase` exposes `ConnectionString`, `BlobEndpoint`, `QueueEndpoint`, `TableEndpoint`, and their ports from the instance your class owns.
- `CreateAndStartInstanceAsync` starts Azurite with an `AzuriteConfiguration`: in-memory persistence, silent mode, and automatic port assignment by default, so classes can run in parallel.
- `AzuriteServiceType` starts Blob, Queue, Table, or any combination.
- `AzuriteInstance` resets storage between tests: `ClearAllBlobContainersAsync`, `ClearAllQueuesAsync`, `ClearAllTablesAsync`, and per-item delete and list methods.

## Requirements

- Node.js with `npm` on the `PATH`.
- Azurite 3.38.0 or later. When the project builds, the package's build target runs `npm install -g azurite@latest` if Azurite is missing from the global npm packages or older than 3.38.0, and warns if `npm` isn't found.

## Install

```bash
dotnet add package Breakdance.Azurite
```

## Example

Each test class owns a static `AzuriteInstance`, because MSTest's class setup and cleanup methods are static and a static field on the base class would be shared by every derived class:

```csharp
using Azure.Storage.Blobs;
using CloudNimble.Breakdance.Azurite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading.Tasks;

[TestClass]
public class BlobTests : AzuriteBreakdanceTestBase
{
    private static AzuriteInstance _azurite;

    protected override AzuriteInstance Azurite => _azurite;

    [ClassInitialize]
    public static async Task ClassInit(TestContext context)
    {
        _azurite = await CreateAndStartInstanceAsync(new AzuriteConfiguration
        {
            Services = AzuriteServiceType.Blob
        });
    }

    [ClassCleanup]
    public static async Task ClassCleanup()
    {
        await StopAndDisposeAsync(_azurite);
        _azurite = null;
    }

    [TestMethod]
    public async Task UploadedBlob_Exists()
    {
        var container = new BlobServiceClient(ConnectionString).GetBlobContainerClient("test-container");
        await container.CreateIfNotExistsAsync();

        var blob = container.GetBlobClient("hello.txt");
        await blob.UploadAsync(BinaryData.FromString("Hello, Azurite!"));

        Assert.IsTrue((await blob.ExistsAsync()).Value);
    }
}
```

The example uses the Azure.Storage.Blobs package, which you add yourself.

## Target frameworks

.NET 11 and .NET 10.

## Related packages

- [Breakdance.Assemblies](https://www.nuget.org/packages/Breakdance.Assemblies): the core package this one builds on.

## Links

- [Guide: testing with Azure Storage (Azurite)](https://easyaf.nimbleapps.cloud/breakdance/guides/cloud/testing-azure-storage)
- [API reference: Azurite](https://easyaf.nimbleapps.cloud/breakdance/api-reference/CloudNimble/Breakdance/Azurite)
- [Breakdance on GitHub](https://github.com/CloudNimble/Breakdance): every package, the quickstart, and the contribution guidelines
- [Changelog](https://github.com/CloudNimble/Breakdance/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/CloudNimble/Breakdance/issues)

Released under the [MIT License](https://github.com/CloudNimble/Breakdance/blob/main/LICENSE). Copyright © 2017-2026 CloudNimble, Inc.

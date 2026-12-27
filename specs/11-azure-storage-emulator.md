# Spec: C# Azure Storage emulator

Status: Proposed. Nothing in this spec is built.

This is a full C# reimplementation of the Azure Storage data plane that Azurite 3.38.0 emulates: Blob, Queue, and Table. Azurite source is the reference for request shapes, response shapes, signing, and emulator quirks. The C# design does not follow Azurite's architecture.

The finished server is a real local emulator. With a workspace path, blob bytes, queue messages, and table entities survive a stop and start. In-memory storage is a mode of the same server, used by tests that want isolation. The standalone host is written so it can be published with Native AOT.

Azure Files is out of scope. Azurite does not implement it.

## 1. What it is

A local Azure Storage server that real Azure SDK clients talk to over HTTP. Consumers are Breakdance tests, and anyone who today points `BlobServiceClient`, `QueueServiceClient`, `TableServiceClient`, Storage Explorer, or `az storage` at Azurite.

Success means:

- The current Breakdance Azurite tests pass against this server with the same assertions.
- The Azure SDK versions Breakdance already uses succeed for the operations in section 8: Azure.Storage.Blobs 12.30.1, Azure.Storage.Queues 12.28.1, Azure.Data.Tables 12.13.0.
- A signed request that Azurite 3.38.0 accepts is accepted here, and a signed request Azurite rejects is rejected here, for the operations this spec includes.
- Starting the server does not require Node, npm, DNS changes, a trusted certificate, or Docker.
- With a workspace path, data written before a clean shutdown is present after the next start.
- A completed write is durable before the success response is sent.
- The standalone host publishes with `PublishAot` and zero Native AOT warnings, and that published binary passes the SDK tests in section 13.

The reference used while writing this spec is Azurite 3.38.0. Blob baseline API version is `2026-10-06`. Queue and Table baseline API version is `2026-06-06`.

## 2. What to take from Azurite, and what to leave

Take the wire contract:

- Path-style and host-style URLs, including the `-secondary` account suffix.
- The default account `devstoreaccount1` and the well-known key `Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==`.
- SharedKey, SharedKeyLite, account SAS, and service SAS string-to-sign rules, including the path-style canonicalized resource.
- Status codes, `x-ms-error-code`, and the error body shape the SDKs parse.
- XML for Blob and Queue. OData JSON and Atom for Table, selected by `Accept`.
- Conditional headers, leases, ETags, block lists, page ranges, queue visibility, and table entity keys.
- The operations Azurite 3.38.0 actually serves, listed in section 8.
- The idea of a workspace folder whose contents survive a restart. Azurite's default mode is durable. `--inMemoryPersistence` is the opt-out.

Leave the architecture:

- Three Node processes, or one Node process that still boots three Express apps.
- Express middleware order, generated AutoRest dispatch, request adapters, and swagger deserializers.
- LokiJS metadata, the extent store, extent GC, and the SQL metadata option.
- Azurite's workspace file names, including `__azurite_db_blob__.json` and `__blobstorage__`.
- Telemetry, Application Insights, and the VS Code server managers.
- Translating Azurite JavaScript into C# file by file.

Azurite is MIT. Use it as a behavioral oracle. Do not copy its generated protocol layer.

When Azurite and the Azure REST documentation disagree, the SDK-facing result wins. Record the disagreement in the test that pins it. Azurite's own README says error messages may differ while status codes align. This server follows the same rule: status code and error code match Azure; message text may differ.

## 3. Host

One process. One Kestrel host. Blob, Queue, and Table are route groups on that host, not separate servers.

Default listeners, matching Azurite and `UseDevelopmentStorage=true`:

| Service | Default port |
|---|---|
| Blob | 10000 |
| Queue | 10001 |
| Table | 10002 |

A port of `0` means the OS assigns one. The host reports the bound ports after `StartAsync` completes. Readiness is the listen succeeding, not a line of stdout.

The host can run inside the test process. A standalone executable is the same host with a command line. Breakdance does not need a child process for correctness. Whether the Breakdance package hosts in-process or as a child is a later packaging decision, recorded in section 12.

HTTP is the default. HTTPS is optional and uses a caller-supplied certificate. The server does not invent a certificate and does not require the machine trust store.

Default bind address is `127.0.0.1`.

The standalone executable is the Native AOT artifact. It uses the ASP.NET Core surface that Native AOT supports: Kestrel, and request handling written against `HttpContext`. MVC, controllers, and reflection-based JSON are outside that surface. `WebApplication.CreateSlimBuilder` is the AOT host builder. It does not enable HTTPS by default; a host that was given a certificate calls `UseKestrelHttpsConfiguration`.

The library sets `IsAotCompatible` and stays free of reflection, runtime code generation, and unbounded generic serialization. The JIT test host and the AOT executable run the same request pipeline and the same stores.

## 4. Request pipeline

Every request takes the same path. There is no generated middleware stack.

1. Assign a request id. Put it on `x-ms-request-id`.
2. Resolve the account and the resource path from the host and the URL. Section 5.
3. Check `x-ms-version`. Section 6.
4. Authenticate. Section 7. A failed signature is `403 AuthenticationFailed`. A missing credential on a private resource is `403` with the Azure error code for that service, matching Azurite.
5. Dispatch on method, resource, `restype`, and `comp`.
6. Run the operation against the store.
7. Write the success response, or the storage error.

CORS preflight (`OPTIONS`) is handled for Blob and Queue, which Azurite supports. Table CORS stays unimplemented, matching Azurite's table support matrix.

An unknown route is `404 ResourceNotFound` or the more specific Azure code when the resource kind is known, for example `ContainerNotFound` or `BlobNotFound`.

Request and response bodies stream. A blob upload is written to the content store as it arrives. A blob download is read from the content store into the response. The host does not buffer a whole blob in memory.

XML is written with `XmlWriter`. Table JSON is written with `Utf8JsonWriter` or a source-generated `JsonSerializerContext`. Neither path uses reflection serializers.

## 5. URLs and accounts

Path-style, the Breakdance default:

```
http://127.0.0.1:10000/devstoreaccount1/container/blob
http://127.0.0.1:10001/devstoreaccount1/queue
http://127.0.0.1:10002/devstoreaccount1/Tables
```

Host-style, which Azurite also accepts:

```
http://devstoreaccount1.blob.localhost:10000/container/blob
```

`127.0.0.1`, `localhost`, and `host.docker.internal` take the account from the first path segment. A host whose first label is the account name takes the account from the host. Blob names may contain slashes; the container is the first path segment after the account, and the rest is the blob name.

Secondary reads use the account suffix `-secondary`, for example `/devstoreaccount1-secondary/container`. Signing strips that suffix before building the canonicalized resource, and also accepts the SDK variant that leaves `-secondary` in the path. Azurite's blob and table SharedKey authenticators both do this. The secondary endpoint is readable. Unlike Azure, Azurite's secondary is not read-only; this server matches Azurite and documents that difference.

Accounts are configuration, not ARM resources. The default account is always present. Additional accounts come from configuration, the same role `AZURITE_ACCOUNTS` plays for Azurite. Each account has a name, key1, and optional key2. A request for an unknown account is `404`.

`UseDevelopmentStorage=true` must work with the default ports and the default account.

## 6. API versions

Each service has a baseline: Blob `2026-10-06`, Queue `2026-06-06`, Table `2026-06-06`.

Azurite accepts a version only when it is in that service's known list, and it rejects a newer version with `400 InvalidHeaderValue` unless `--skipApiVersionCheck` is set. Breakdance currently passes that skip because Azure.Storage.Queues 12.28.1 sends `x-ms-version: 2026-10-06` while Azurite's queue baseline is `2026-06-06`.

This server accepts any `x-ms-version` that is a known Azure Storage version on or after `2015-04-05`, including a version newer than the service baseline, and serves the behavior implemented here. A missing version header is accepted when the SDK omits it. An unknown version string is `400 InvalidHeaderValue`. Responses send the service baseline in `x-ms-version`.

This is a deliberate difference from Azurite. It removes the skip flag the current Queue SDK requires.

Older versions are served with the current implementation, which is Azurite's "try best to serve" rule. SAS signatures are accepted from version `2015-04-05` onward, with the string-to-sign variant for that SAS version.

## 7. Authentication and signing

Signing is a pure function of the request and the account key. It has its own tests, with the string-to-sign written out, separate from HTTP tests.

HMAC-SHA256, key bytes decoded from Base64, signature encoded as Base64. Compare against key1, then key2 when key2 is set. The comparison is ordinal. `HMACSHA256` is part of the Native AOT surface.

### 7.1 Blob and Queue SharedKey

Header: `Authorization: SharedKey {account}:{signature}`.

String-to-sign, from Azurite `BlobSharedKeyAuthenticator` and the Queue authenticator, which uses the same Blob/Queue form:

```
VERB
Content-Encoding
Content-Language
Content-Length
Content-MD5
Content-Type
Date
If-Modified-Since
If-Match
If-None-Match
If-Unmodified-Since
Range
CanonicalizedHeaders
CanonicalizedResource
```

Rules:

- If `x-ms-date` is present, the Date line is empty.
- If `Content-Length` is `0`, the Content-Length line is empty. Azurite does this for the versions it serves.
- Canonicalized headers are every header whose name starts with `x-ms-`, lowercased, sorted, values with linear whitespace folded to one space, one `name:value` line each.
- Canonicalized resource is `/{account}{path}`, then each query key lowercased, sorted, decoded, as `\n{key}:{value}`. For path-style URLs the path still contains the account, so the account appears twice: `/devstoreaccount1/devstoreaccount1/container`.

Blob SharedKey Lite is not implemented. Azurite does not implement it for Blob or Queue.

### 7.2 Table SharedKey and SharedKeyLite

Table SharedKey string-to-sign:

```
VERB
Content-MD5
Content-Type
Date
CanonicalizedResource
```

Date is `x-ms-date` when that header is present, otherwise `Date`. Canonicalized resource is `/{account}{path}`, plus `?comp={value}` when `comp` is present. Other query parameters are not appended. That is what Azurite's `TableSharedKeyAuthenticator` does.

SharedKeyLite string-to-sign is the Date line, then the same canonicalized resource. Header scheme is `SharedKeyLite`.

### 7.3 SAS

Account SAS and service SAS are query-string authentication. The signature covers the decoded parameter values. HMAC key is the account key, or the user delegation key for a user delegation SAS.

Account SAS string-to-sign follows Azurite `generateAccountSASSignature`. For `sv` >= `2020-12-06` the fields are account, permissions, services, resource types, start, expiry, IP range, protocol, version, encryption scope, and a trailing newline. Earlier versions omit encryption scope.

Blob service SAS for `sv` >= `2020-12-06` follows Azurite `generateBlobSASSignature20201206`: permissions, start, expiry, canonicalized resource, signed identifier, IP, protocol, version, signed resource, snapshot, encryption scope, and the five response-header override fields. Earlier blob SAS versions use the shorter Azurite forms for `2018-11-09` and `2015-04-05`.

Queue service SAS follows Azurite `generateQueueSASSignature`: permissions, start, expiry, canonicalized resource, identifier, IP, protocol, version.

Table service SAS follows Azurite `generateTableSASSignature`, with the `2018-11-09` and `2015-04-05` variants, including start partition key, start row key, end partition key, and end row key.

After the signature matches:

- The current time is inside the start and expiry window.
- The request IP is inside `sip` when `sip` is present.
- The request protocol is allowed by `spr` when `spr` is present.
- The permission letters allow the method and operation.
- A stored access policy named by `si` supplies permissions and times that the SAS omitted, and a revoked policy fails the request.

Blob service SAS response-header overrides are not required. Azurite does not support them.

User delegation SAS is in scope for Blob, because Azurite implements `Get User Delegation Key` and validates user delegation SAS. The delegation key is derived the way Azurite derives it, from the account key and the caller identity on the bearer token.

### 7.4 Other auth

Public blob containers allow anonymous reads, matching Azure and Azurite. Writes still require SharedKey, SAS, or bearer.

Bearer authentication is in scope as an optional mode, matching Azurite `--oauth`. The default test host leaves it off, which is Azurite's default. When it is on, the token validator is supplied by the host. This spec does not invent an Entra emulator.

Clock skew for SharedKey follows Azure: reject a request whose signed time is more than 15 minutes from server time.

## 8. Operations

The lists below are the operations Azurite 3.38.0 generates and, where the README support matrix is narrower, the operations that matrix marks supported. An operation in the generated enum that the support matrix marks unsupported returns the Azure error for an unsupported API, and a test records that choice. The unsupported set is section 9.

### 8.1 Blob

Service: Set Properties, Get Properties, Get Stats, List Containers, Get User Delegation Key, Get Account Information, Submit Batch, Filter Blobs.

Container: Create, Get Properties, Delete, Set Metadata, Get ACL, Set ACL, Restore, Lease, List Blobs flat and hierarchy, including `startFrom` and `include=versions`.

Blob: Download, Get Properties, Delete, Undelete, Set HTTP Headers, Set Metadata, Lease, Snapshot, Copy, Copy From URL, Abort Copy, Set Tier, Get Tags, Set Tags.

Block blob: Put Blob, Put Blob From URL, Put Block, Put Block From URL, Put Block List, Get Block List.

Append blob: Create, Append Block, Append Block From URL, Seal.

Page blob: Create, Put Page, Clear Page, Put Page From URL, Get Page Ranges, Resize, Set Sequence Number.

Copy, Copy From URL, Put Blob From URL, and Put Block From URL accept a source in the same server. A source outside the server is rejected. Put Blob From URL and Put Block From URL honor `x-ms-copy-source-authorization` when the source is in the same server.

Conditional headers `If-Match`, `If-None-Match`, `If-Modified-Since`, and `If-Unmodified-Since` are enforced on reads and writes.

Blob versioning is opt-in per account, matching Azurite 3.38.0. When it is on, supported writes keep the previous version, and a client can list, read, and delete a version. SAS URIs that target a specific version are out of scope, matching Azurite. `Put Page` and `Append Block` do not create versions.

CRC64 in `x-ms-content-crc64` is accepted and checked when the client sends it.

Blob batch (`Submit Batch`) is in scope because the generated Blob API includes it and current SDKs can send it.

### 8.2 Queue

Service: Set Properties, Get Properties, Get Stats, List Queues, Preflight.

Queue: Create, Delete, Get Metadata, Set Metadata, Get ACL, Set ACL.

Messages: Put, Get, Peek, Delete, Update, Clear.

Get Messages hides each returned message until the visibility timeout expires. Delete and Update require the pop receipt from the Get that hid the message. An expired receipt is the Azure error for that case. Message TTL removes the message. Dequeue count increments on each Get.

### 8.3 Table

Azurite marks Table as preview and lists gaps. This server implements the Table API the SDK uses, including the gaps that stop ordinary SDK calls:

- Query Tables, Create Table, Delete Table.
- Insert, Get, Query, Update, Merge, and Delete Entity.
- Batch, as one change set that commits or rolls back together. Azurite lists batch transactions as unsupported. The SDK sends `$batch`, so this server implements it.
- `$filter`, `$select`, `$top`, and continuation via `x-ms-continuation-NextPartitionKey` and `x-ms-continuation-NextRowKey`.
- Get and Set service properties, Get and Set table ACL, and Get Stats. Azurite lists these as unsupported. They are in scope so Table is a complete service rather than a preview.

`Accept` selects the payload: `application/json;odata=nometadata`, `minimalmetadata`, `fullmetadata`, or Atom XML. The default when `Accept` is absent matches what Azure.Data.Tables sends.

Entity keys are `PartitionKey` and `RowKey`. `ETag` is required for update, merge, and delete unless the client sends `If-Match: *`. A mismatched ETag is `412`.

Filter support covers the operators Azure.Data.Tables emits for the queries in the Breakdance tests and for ordinary SDK filters: `eq`, `ne`, `gt`, `ge`, `lt`, `le`, `and`, `or`, `not`, and the typed literals Edm.String, Edm.Int32, Edm.Int64, Edm.Boolean, Edm.DateTime, Edm.Guid, and Edm.Double. A filter outside that set returns `400` with an error code that says the query is invalid, rather than silently ignoring the clause.

Table filters are evaluated by this server over an ordered scan of the partition and row keys. The metadata store supplies the ordered scan. It does not need a SQL engine.

## 9. Out of scope

These stay out, matching Azurite's unsupported Blob list unless a later decision adds one:

- Azure Files
- Static website
- Soft delete and undelete of containers. Blob undelete stays in scope because Azurite's generated API includes `Blob_Undelete`; container restore stays in scope for the same reason. Soft-delete retention policy itself is out.
- Incremental copy
- Blob Query
- Blob last access time
- Concurrent append
- Blob expiry
- Object replication
- Version-level WORM, immutability policy, and legal hold
- Encryption scope enforcement. The SAS field is accepted in the signature and otherwise ignored, which is also what a local emulator can honestly do without a key service.
- Get Page Ranges continuation token
- SAS URIs for blob versions
- `include=deletedwithversions` may be accepted and ignored, matching Azurite

OAuth against a real Entra tenant is out of scope. Optional bearer validation with a caller-supplied validator is in scope, section 7.4.

## 10. Storage

The store is an in-process model with two modes. HTTP handlers use the same interfaces in both modes.

- Durable mode, the emulator default when a workspace path is set. Data survives process exit and a clean restart.
- Memory mode, the Breakdance test default. Data lives only for the life of the process.

Durable mode is part of the completed server. It is not a later add-on.

### 10.1 Split

Payloads and metadata are stored separately.

| Data | Durable home | Why |
|---|---|---|
| Blob content, staged blocks, append blocks, page ranges, snapshots, versions | Files under the workspace, read and written with `RandomAccess` and `PipeReader` / `PipeWriter` | Blob bodies are large and sequential. A database row or document is the wrong container for them. |
| Queue message bodies | Files under the workspace, same I/O path | Same reason. Message state stays in metadata. |
| Container, blob, queue, and table metadata; leases; ETags; block lists; message visibility; table entities | An ordered key-value store | These records are small, keyed, and listed in order. |

Content files are named by an internal id, not by the blob or queue name. Blob names can contain slashes and characters the file system rejects.

A mutating request writes content first, then commits metadata. The success response is sent only after that metadata commit is durable. A crash between the two leaves an unreferenced content file, which startup deletes. A crash never leaves metadata that points at missing content.

Deleting a blob deletes its metadata and its content file. Replacing a blob writes a new content file and then swaps the metadata. There is no extent log and no background extent garbage collector.

### 10.2 Recommended metadata store: ZoneTree

The durable metadata store is ZoneTree.

ZoneTree is a managed .NET ordered key-value engine with a write-ahead log, disk segments, forward and reverse iterators, and range scans. Those operations match List Containers, List Blobs, List Queues, and table queries by partition and row key. The package targets `net10.0` and `net11.0`. ZoneTree enabled Native AOT compilation in 1.7.1. The current package is 2.2.9, published 2026-12-26. License is MIT.

Use ZoneTree with explicit binary serializers written for this server. Do not use reflection-based `JsonSerializer` inside a ZoneTree serializer. Native AOT cannot walk type graphs at runtime, and a binary serializer writes once.

Durable writes use a synchronous WAL mode, so a success response means the commit is on disk. ZoneTree's default asynchronous WAL is the wrong durability for this server.

This recommendation is provisional until a Native AOT publish of the standalone host opens a ZoneTree workspace, writes, restarts, and reads the data back, on Windows, Linux, and macOS, with zero AOT warnings. That check has not been run for this spec.

### 10.3 Alternatives

| Store | Fit | Decision |
|---|---|---|
| ZoneTree | Managed, ordered, range scans, WAL, AOT work already in the library, no native database binary | Recommended metadata store |
| SQLite through `Microsoft.Data.Sqlite` | Proven durable store, transactions, easy inspection | Fallback if the ZoneTree AOT check fails. `Microsoft.Data.Sqlite` is not yet officially Native AOT compatible; [dotnet/efcore#36068](https://github.com/dotnet/efcore/issues/36068) was still open on 2026-11-28. It also needs the native `e_sqlite3` library beside the published binary. |
| RocksDb.Net | RocksDB engine, `LibraryImport`, CI publishes AOT samples | Second fallback. It adds a native RocksDB library per platform. The wrapper repository was created in April 2026. |
| ZoneTree.Sql | SQL over ZoneTree, described by its authors as AOT-compatible | Not used. Table filters are evaluated by this server. A SQL layer is extra surface. |
| Memory dictionaries | Fast, no disk, process lifetime only | Memory mode |

### 10.4 Stores left out

- Microsoft FASTER. The repository says it is no longer actively maintained and points at Garnet. Native AOT support is an open FASTER issue from 2024.
- Garnet server. Published Native AOT use has failed on reflection and dynamic command loading. Tsavorite, Garnet's storage engine, has no stable standalone package.
- LiteDB. Native AOT support is an unmerged pull request. The released library compiles expression trees and maps types with reflection.
- `rocksdb-sharp`, the `RocksDB` package. It builds bindings with `Reflection.Emit`, which Native AOT cannot run.
- Entity Framework Core. The server does not need an ORM.
- Loki-style JSON metadata files. That is Azurite's persistence model.

### 10.5 Workspace

A durable workspace is a directory chosen by the caller. The layout is this server's own:

```
{workspace}/
  content/blobs/
  content/queues/
  meta/blobs/
  meta/queues/
  meta/tables/
```

`meta` directories are ZoneTree data directories. Deleting the workspace and starting again yields an empty account, the same operational model Azurite documents for its own workspace files.

Memory mode creates no workspace.

### 10.6 Concurrency and leases

Leases are held in the metadata store with the Azure lease states: available, leased, expired, breaking, broken. Duration is 15 to 60 seconds, or infinite. Lease checks run inside the same store operation as the write they guard.

Operations on one blob, one queue, or one table entity are serialized. Operations on different resources run concurrently. A test host can run many servers, each with its own store.

List operations are ordinal by name, with the continuation marker Azure uses: `NextMarker` for Blob and Queue.

## 11. Errors and headers

Every response carries `x-ms-request-id` and `x-ms-version`.

Blob and Queue errors are XML:

```xml
<?xml version="1.0" encoding="utf-8"?>
<Error>
  <Code>BlobNotFound</Code>
  <Message>The specified blob does not exist.</Message>
</Error>
```

The response also sets `x-ms-error-code` to the same code. Content type is `application/xml`.

Table errors follow the request `Accept`: JSON `{ "odata.error": { "code": "...", "message": { "lang": "en-US", "value": "..." } } }` or the XML form. Azurite's table error writer switches on the payload format the same way.

Success headers the SDKs read are required, including `ETag`, `Last-Modified`, `x-ms-blob-type`, `x-ms-lease-status`, `x-ms-lease-state`, `Content-MD5` when computed, and the continuation headers. `HEAD` returns the same headers as `GET` and no body.

## 12. Packaging and Breakdance

Proposed shape, not yet chosen:

- A library, `CloudNimble.Breakdance.Storage`, target frameworks `net10.0` and `net11.0`, which starts the host and owns the store. The library is Native AOT compatible.
- A standalone executable that publishes with Native AOT.
- A test project that runs the Azure SDKs against the host.
- Breakdance.Azurite stays as it is until a separate decision replaces it.

Decisions this spec does not make:

- The package name, and whether the published `Breakdance.Azurite` package is replaced, wrapped, or left alone.
- Whether existing `AzuriteInstance.GetConnectionString()` keeps returning the current path-style string. The server in this spec accepts that string. Changing what the package returns is a compatibility decision.
- Whether the first Breakdance integration hosts the server in-process or as a child process.
- Whether the standalone executable ships in the first release. The library is written so that executable can be published with Native AOT either way.

## 13. Tests

Three layers, all using the real Azure SDKs or raw HTTP. No mocks.

1. Signing tests. Fixed requests, expected string-to-sign, expected signature. Cover path-style double account, `x-ms-date` suppressing `Date`, `Content-Length` of `0`, table `comp`, SharedKeyLite, and each SAS version branch in section 7.3.
2. Protocol tests. Raw HTTP for status, error code, and required headers, including the failures: bad signature, missing container, lease conflict, ETag mismatch, expired pop receipt.
3. SDK tests. The operations in section 8, using the SDK versions in section 1. The existing `AzureStorageApiTests` are the minimum Blob, Queue, and Table set. The rest of section 8 gets the same kind of test.

Durability tests use a workspace path. Upload a blob, enqueue a message, and insert a table entity. Stop the host. Start a new host on the same workspace. Read all three back.

Differential checks against Azurite 3.38.0 are the tie-breaker for a response this spec does not spell out. Run the same signed request at both servers and compare status, error code, and the headers and body fields the SDK reads. Ignore request id, timestamps, and message text.

The Native AOT check publishes the standalone host with `PublishAot`, fails on any AOT warning, starts that binary, and runs the SDK tests and the durability test against it.

Tests run on Windows, Linux, and macOS. Paths use `Path.Combine`. The in-memory host is the default for the Breakdance suite so those tests do not depend on a workspace directory. The durability tests use a workspace under the test output directory.

## 14. Build order

The spec is one system. The build order is the order in which the server becomes useful:

1. Host, path-style routing, default account, SharedKey, error writer.
2. Blob containers and block blobs, enough for the current Breakdance blob tests, in memory.
3. Queues and messages, enough for the current Breakdance queue tests, in memory.
4. Tables and entities, enough for the current Breakdance table tests, in memory.
5. Durable workspace: content files, ZoneTree metadata, and the restart test.
6. The rest of section 8, SAS, leases, copies, and versioning, in both modes.
7. Native AOT publish of the standalone host, and the SDK plus durability tests against that binary.

Each step is done when its tests pass on all three operating systems.

## 15. Source map

Use these Azurite 3.38.0 files as the behavioral reference. Do not use them as a class layout.

| Concern | Azurite file |
|---|---|
| Blob SharedKey | `dist/src/blob/authentication/BlobSharedKeyAuthenticator.js` |
| Table SharedKey | `dist/src/table/authentication/TableSharedKeyAuthenticator.js` |
| Table SharedKeyLite | `dist/src/table/authentication/TableSharedKeyLiteAuthenticator.js` |
| Account SAS | `dist/src/common/authentication/IAccountSASSignatureValues.js` |
| Blob SAS | `dist/src/blob/authentication/IBlobSASSignatureValues.js` |
| Queue SAS | `dist/src/queue/authentication/IQueueSASSignatureValues.js` |
| Table SAS | `dist/src/table/authentication/ITableSASSignatureValues.js` |
| Blob URL parsing | `dist/src/blob/middlewares/blobStorageContext.middleware.js` |
| Blob operations | `dist/src/blob/generated/artifacts/operation.js` |
| Queue operations | `dist/src/queue/generated/artifacts/operation.js` |
| Table operations | `dist/src/table/generated/artifacts/operation.js` |
| Blob errors | `dist/src/blob/errors/StorageError.js` |
| Table errors | `dist/src/table/errors/StorageError.js` |
| API version list | `dist/src/blob/utils/constants.js` |
| Support matrix | Azurite `README.md`, Support Matrix |
| Default account | `dist/src/common/utils/constants.js` |
| Durable workspace behavior | Azurite `README.md`, Workspace Structure and `--inMemoryPersistence` |

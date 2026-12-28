; Shipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 10.0.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BREAK4000 | Breakdance.Http | Error | RequestLineErrorDescriptor, replaces DOTHTTP001
BREAK4001 | Breakdance.Http | Warning | UnknownMethodWarningDescriptor, replaces DOTHTTP005
BREAK4100 | Breakdance.Http | Error | HeaderErrorDescriptor, replaces DOTHTTP002
BREAK4101 | Breakdance.Http | Warning | BodyWarningDescriptor, replaces DOTHTTP004
BREAK4200 | Breakdance.Http | Error | VariableErrorDescriptor, replaces DOTHTTP003

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
DOTHTTP001 | DotHttp | Error | Retired; continues as BREAK4000
DOTHTTP002 | DotHttp | Error | Retired; continues as BREAK4100
DOTHTTP003 | DotHttp | Error | Retired; continues as BREAK4200
DOTHTTP004 | DotHttp | Warning | Retired; continues as BREAK4101
DOTHTTP005 | DotHttp | Warning | Retired; continues as BREAK4001

## Release 8.0.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
DOTHTTP001 | DotHttp | Error | RequestLineErrorDescriptor, HTTP request line parsing errors
DOTHTTP002 | DotHttp | Error | HeaderErrorDescriptor, HTTP header parsing errors
DOTHTTP003 | DotHttp | Error | VariableErrorDescriptor, HTTP variable resolution errors
DOTHTTP004 | DotHttp | Warning | BodyWarningDescriptor, HTTP body parsing warnings
DOTHTTP005 | DotHttp | Warning | UnknownMethodWarningDescriptor, Unknown HTTP method warnings

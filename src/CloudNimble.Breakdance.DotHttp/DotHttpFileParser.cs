using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CloudNimble.Breakdance.DotHttp.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Parses the text of a .http file into a <see cref="DotHttpFile"/>. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// var parser = new DotHttpFileParser();
    /// var file = parser.Parse(httpFileContent, "api.http");
    ///
    /// // Check for parse diagnostics
    /// foreach (var diagnostic in file.Diagnostics)
    /// {
    ///     Console.WriteLine($"{diagnostic.Location}: {diagnostic.GetMessage()}");
    /// }
    ///
    /// // Process requests
    /// foreach (var request in file.Requests)
    /// {
    ///     Console.WriteLine($"{request.Method} {request.Url}");
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// The parser follows the <see href="https://learn.microsoft.com/aspnet/core/test/http-files">.http file specification</see>,
    /// including variables, request chaining, body file references, and multi-line headers.
    /// Malformed content does not throw; it is reported in <see cref="DotHttpFile.Diagnostics"/>.
    /// </remarks>
    public sealed partial class DotHttpFileParser
    {

        #region Fields

        /// <summary>
        /// Specifies the diagnostic category of the HTTP files band, <c>BREAK4000</c> to <c>BREAK4999</c> (<c>specs/03-diagnostic-ids.md</c>).
        /// </summary>
        internal const string Category = "Breakdance.Http";

        /// <summary>
        /// Represents BREAK4101, reported when more lines follow a body file reference and are ignored. The message is formatted with the file path.
        /// </summary>
        internal static readonly DiagnosticDescriptor BodyWarningDescriptor = new(
            "BREAK4101",
            "Content after a body file reference",
            "The request body is read from '{0}', so the lines after the file reference are ignored. Move them into '{0}'.",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// Represents BREAK4100, reported when a header line is not <c>Name: Value</c>. The message is formatted with the line and what is wrong with it.
        /// </summary>
        internal static readonly DiagnosticDescriptor HeaderErrorDescriptor = new(
            "BREAK4100",
            "Malformed header",
            "The header '{0}' is not valid: {1}. Write it as 'Name: Value'.",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>
        /// Represents BREAK4000, reported when a line that starts with an HTTP method is not a valid request line. The message is formatted with the line.
        /// </summary>
        internal static readonly DiagnosticDescriptor RequestLineErrorDescriptor = new(
            "BREAK4000",
            "Malformed request line",
            "The request line '{0}' is not valid. Write it as 'METHOD URL', optionally followed by the HTTP version.",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>
        /// Represents BREAK4001, reported when a request uses a method that is not a standard HTTP method. The message is formatted with the method.
        /// </summary>
        internal static readonly DiagnosticDescriptor UnknownMethodWarningDescriptor = new(
            "BREAK4001",
            "Unknown HTTP method",
            "The HTTP method '{0}' is not a standard method. Use one of OPTIONS, GET, HEAD, POST, PUT, PATCH, DELETE, TRACE, CONNECT.",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// Represents BREAK4200, reported when a variable definition is not <c>@name=value</c>. The message is formatted with the line and what is wrong with it.
        /// </summary>
        internal static readonly DiagnosticDescriptor VariableErrorDescriptor = new(
            "BREAK4200",
            "Malformed variable definition",
            "The variable definition '{0}' is not valid: {1}. Write it as '@name=value', with no spaces in the name.",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>
        /// Represents the standard HTTP methods that the specification allows, compared without regard to case.
        /// </summary>
        private static readonly HashSet<string> ValidHttpMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            "OPTIONS", "GET", "HEAD", "POST", "PUT", "PATCH", "DELETE", "TRACE", "CONNECT"
        };

        #endregion

        #region Public Methods

        /// <summary>
        /// Parses the text of a .http file.
        /// </summary>
        /// <param name="content">The text of the .http file. A <see langword="null"/> or whitespace text yields a file with no requests.</param>
        /// <param name="filePath">The path of the file, stored in the model and used in diagnostic locations.</param>
        /// <returns>
        /// The parsed file, with its requests, variables, and any diagnostics.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="filePath"/> is <see langword="null"/>.
        /// </exception>
        /// <example>
        /// <code>
        /// var parser = new DotHttpFileParser();
        /// var content = File.ReadAllText("api.http");
        /// var file = parser.Parse(content, "api.http");
        /// </code>
        /// </example>
        public DotHttpFile Parse(string content, string filePath)
        {
            if (filePath is null)
            {
                throw new ArgumentNullException(nameof(filePath));
            }

            var file = new DotHttpFile
            {
                FilePath = filePath
            };

            if (string.IsNullOrWhiteSpace(content))
            {
                return file;
            }

            var lines = SplitLines(content);
            var context = new ParseContext(file, lines);

            ParseContent(context);

            return file;
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Adds a diagnostic, located at the line being parsed, to the file model.
        /// </summary>
        /// <param name="context">The parse context.</param>
        /// <param name="descriptor">The descriptor of the diagnostic to report.</param>
        /// <param name="messageArgs">An array that contains the values that fill the descriptor's message format.</param>
        internal static void AddDiagnostic(ParseContext context, DiagnosticDescriptor descriptor, params object[] messageArgs)
        {
            var line = context.LineNumber - 1;
            var location = Location.Create(
                context.File.FilePath,
                new TextSpan(0, 0),
                new LinePositionSpan(new LinePosition(line, 0), new LinePosition(line, 1)));

            context.File.Diagnostics.Add(Diagnostic.Create(descriptor, location, messageArgs));
        }

        /// <summary>
        /// Records the response references in a piece of request text as dependencies of the request.
        /// </summary>
        /// <param name="request">The request to update.</param>
        /// <param name="text">The text to search for response references.</param>
        /// <remarks>
        /// A reference such as <c>{{login.response.body.$.token}}</c> sets <see cref="DotHttpRequest.HasResponseReferences"/>
        /// and adds <c>login</c> to <see cref="DotHttpRequest.DependsOn"/> once.
        /// </remarks>
        internal static void CheckForResponseReferences(DotHttpRequest request, ReadOnlySpan<char> text)
        {
            // Every reference starts with "{{", so text without it needs neither a copy nor a regex scan.
            if (text.IndexOf("{{".AsSpan()) < 0)
            {
                return;
            }

            foreach (Match match in ResponseReferenceRegex().Matches(text.ToString()))
            {
                request.HasResponseReferences = true;
                var referencedRequestName = match.Groups[1].Value;
                if (!request.DependsOn.Contains(referencedRequestName))
                {
                    request.DependsOn.Add(referencedRequestName);
                }
            }
        }

        /// <summary>
        /// Completes a request by setting its body, or its body file, from the collected body lines.
        /// </summary>
        /// <param name="context">The parse context.</param>
        /// <param name="request">The request to complete.</param>
        /// <param name="bodyLines">The body lines collected for the request. Trailing blank lines are removed from this list.</param>
        /// <remarks>
        /// A first line of the form <c>&lt; path</c> makes the request read its body from that file, and reports BREAK4101 when more lines follow.
        /// </remarks>
        internal static void FinishRequest(ParseContext context, DotHttpRequest request, List<string> bodyLines)
        {
            if (bodyLines.Count == 0)
            {
                return;
            }

            // Trim trailing empty lines
            while (bodyLines.Count > 0 && string.IsNullOrWhiteSpace(bodyLines[^1]))
            {
                bodyLines.RemoveAt(bodyLines.Count - 1);
            }

            if (bodyLines.Count == 0)
            {
                return;
            }

            // Check for file reference syntax: < path/to/file
            // Note: We check Length > 1 to ensure there's at least one character after '<'
            // Since outer Trim() removes trailing whitespace, if Length > 1, the path will be non-empty
            var firstLine = bodyLines[0].AsSpan().Trim();
            if (firstLine.Length > 1 && firstLine[0] == '<')
            {
                var filePath = firstLine[1..].Trim().ToString();
                request.BodyFilePath = filePath;
                CheckForResponseReferences(request, filePath.AsSpan());

                // Warn if there are additional lines after file reference
                if (bodyLines.Count > 1)
                {
                    AddDiagnostic(context, BodyWarningDescriptor, filePath);
                }
                return;
            }

            // Regular body content
            var body = string.Join("\n", bodyLines);
            request.Body = body;
            CheckForResponseReferences(request, body.AsSpan());
        }

        /// <summary>
        /// Parses every line in the context into requests and variables on the file model.
        /// </summary>
        /// <param name="context">The parse context, whose line index advances to the end.</param>
        internal static void ParseContent(ParseContext context)
        {
            DotHttpRequest currentRequest = null;
            var currentComments = new List<string>();
            string currentRequestName = null;
            string currentSeparatorTitle = null;
            Dictionary<string, string> currentRequestVariables = [with(StringComparer.Ordinal)];
            var state = ParserState.Start;
            var bodyLines = new List<string>();
            var isFirstRequest = true;

            while (context.LineIndex < context.Lines.Length)
            {
                var line = context.Lines[context.LineIndex];
                var lineSpan = line.AsSpan();
                var trimmedSpan = lineSpan.Trim();

                // Check for request separator
                if (trimmedSpan.StartsWith("###".AsSpan()))
                {
                    // Finish current request if any
                    if (currentRequest is not null)
                    {
                        FinishRequest(context, currentRequest, bodyLines);
                        context.File.Requests.Add(currentRequest);
                    }

                    // Capture any text after ### as the separator title for the next request
                    var separatorText = trimmedSpan.Slice(3).Trim();
                    currentSeparatorTitle = separatorText.Length > 0 ? separatorText.ToString() : null;

                    // Reset state for next request
                    currentRequest = null;
                    currentComments.Clear();
                    currentRequestName = null;
                    currentRequestVariables.Clear();
                    state = ParserState.Start;
                    bodyLines.Clear();
                    isFirstRequest = false;
                    context.LineIndex++;
                    continue;
                }

                // Handle each parser state
                if (state == ParserState.Start)
                {
                    ProcessStartState(
                        context,
                        lineSpan,
                        trimmedSpan,
                        ref currentRequest,
                        ref currentRequestName,
                        ref currentSeparatorTitle,
                        ref state,
                        currentComments,
                        currentRequestVariables,
                        isFirstRequest);
                }
                else if (state == ParserState.InHeaders)
                {
                    ProcessHeaderState(context, lineSpan, trimmedSpan, currentRequest, ref state);
                }
                else
                {
                    // ParserState.InBody
                    bodyLines.Add(line);
                }

                context.LineIndex++;
            }

            // Handle final request if exists
            if (currentRequest is not null)
            {
                FinishRequest(context, currentRequest, bodyLines);
                context.File.Requests.Add(currentRequest);
            }
        }

        /// <summary>
        /// Parses one line while the parser reads request headers.
        /// </summary>
        /// <param name="context">The parse context.</param>
        /// <param name="line">The line as written, with leading whitespace kept to detect header continuations.</param>
        /// <param name="trimmedLine">The line with surrounding whitespace removed.</param>
        /// <param name="currentRequest">The request being built.</param>
        /// <param name="state">The parser state, passed by reference. An empty line changes it to <see cref="ParserState.InBody"/>.</param>
        /// <remarks>
        /// A line that starts with whitespace continues the previous header. A line without a name before a colon reports BREAK4100.
        /// </remarks>
        internal static void ProcessHeaderState(
            ParseContext context,
            ReadOnlySpan<char> line,
            ReadOnlySpan<char> trimmedLine,
            DotHttpRequest currentRequest,
            ref ParserState state)
        {
            // Empty line transitions to body
            if (trimmedLine.IsEmpty)
            {
                state = ParserState.InBody;
                return;
            }

            // Check for multi-line header continuation (starts with whitespace)
            // Note: Headers.Count > 0 ensures the foreach will find at least one header
            if (!line.IsEmpty && char.IsWhiteSpace(line[0]) && currentRequest.Headers.Count > 0)
            {
                // This is a continuation of the previous header
                // Find the last header and append this value
                string lastHeaderName = null;
                foreach (var key in currentRequest.Headers.Keys)
                {
                    lastHeaderName = key;
                }

                // lastHeaderName is guaranteed non-null because Headers.Count > 0
                currentRequest.Headers[lastHeaderName] += " " + trimmedLine.ToString();
                CheckForResponseReferences(currentRequest, trimmedLine);
                return;
            }

            // Parse header: Name: Value
            var colonIndex = line.IndexOf(':');
            if (colonIndex > 0)
            {
                var headerName = line[..colonIndex].Trim().ToString();
                var headerValue = colonIndex < line.Length - 1
                    ? line[(colonIndex + 1)..].Trim().ToString()
                    : string.Empty;

                if (string.IsNullOrEmpty(headerName))
                {
                    AddDiagnostic(context, HeaderErrorDescriptor, trimmedLine.ToString(), "the name is empty");
                    return;
                }

                currentRequest.Headers[headerName] = headerValue;
                CheckForResponseReferences(currentRequest, headerValue.AsSpan());
            }
            else
            {
                AddDiagnostic(context, HeaderErrorDescriptor, trimmedLine.ToString(), "there is no name before a colon");
            }
        }

        /// <summary>
        /// Parses one line while the parser looks for the next request line.
        /// </summary>
        /// <param name="context">The parse context.</param>
        /// <param name="line">The line as written.</param>
        /// <param name="trimmedLine">The line with surrounding whitespace removed.</param>
        /// <param name="currentRequest">The request being built, passed by reference. A request line sets it to a new request.</param>
        /// <param name="currentRequestName">The name from the last <c>@name</c> directive, passed by reference. A request line consumes and clears it.</param>
        /// <param name="currentSeparatorTitle">The text after the last <c>###</c> separator, passed by reference. A request line consumes and clears it.</param>
        /// <param name="state">The parser state, passed by reference. A request line changes it to <see cref="ParserState.InHeaders"/>.</param>
        /// <param name="currentComments">The comments collected for the next request. A request line consumes and clears them.</param>
        /// <param name="currentRequestVariables">The request-level variables collected for the next request.</param>
        /// <param name="isFirstRequest"><see langword="true"/> if no <c>###</c> separator has been read yet, so variables are file-level; <see langword="false"/> if variables are request-level.</param>
        /// <remarks>
        /// The line can be a blank line, a variable definition, a comment or <c>@name</c> directive, or a request line.
        /// A malformed variable reports BREAK4200, an unknown method reports BREAK4001, and a line that starts with a known method
        /// but is not a valid request line reports BREAK4000.
        /// </remarks>
        internal static void ProcessStartState(
            ParseContext context,
            ReadOnlySpan<char> line,
            ReadOnlySpan<char> trimmedLine,
            ref DotHttpRequest currentRequest,
            ref string currentRequestName,
            ref string currentSeparatorTitle,
            ref ParserState state,
            List<string> currentComments,
            Dictionary<string, string> currentRequestVariables,
            bool isFirstRequest)
        {
            if (trimmedLine.IsEmpty)
            {
                return;
            }

            // Check for variable definition: @variableName=value
            if (trimmedLine[0] == '@')
            {
                var equalsIndex = trimmedLine.IndexOf('=');
                if (equalsIndex > 1)
                {
                    var variableName = trimmedLine[1..equalsIndex].Trim().ToString();
                    var variableValue = equalsIndex < trimmedLine.Length - 1
                        ? trimmedLine[(equalsIndex + 1)..].Trim().ToString()
                        : string.Empty;

                    if (string.IsNullOrEmpty(variableName))
                    {
                        AddDiagnostic(context, VariableErrorDescriptor, trimmedLine.ToString(), "the name is empty");
                        return;
                    }

                    // Check for spaces in variable name
                    if (variableName.IndexOf(' ') >= 0)
                    {
                        AddDiagnostic(context, VariableErrorDescriptor, trimmedLine.ToString(), $"the name '{variableName}' contains a space");
                        return;
                    }

                    // File-level variables go in File.Variables, request-level go in currentRequestVariables
                    if (isFirstRequest)
                    {
                        context.File.Variables[variableName] = variableValue;
                    }
                    else
                    {
                        currentRequestVariables[variableName] = variableValue;
                    }
                    return;
                }
                else
                {
                    AddDiagnostic(context, VariableErrorDescriptor, trimmedLine.ToString(), equalsIndex == 1 ? "the name is empty" : "there is no '=' after the name");
                    return;
                }
            }

            // Check for comment
            if (trimmedLine[0] == '#' || (trimmedLine.Length > 1 && trimmedLine[0] == '/' && trimmedLine[1] == '/'))
            {
                // Check for request name directive: # @name RequestName or // @name RequestName. Only a line that contains
                // "@name" can match, so other comments skip the copy and the regex.
                if (trimmedLine.IndexOf("@name".AsSpan(), StringComparison.OrdinalIgnoreCase) >= 0
                    && RequestNameRegex().Match(trimmedLine.ToString()) is { Success: true } nameMatch)
                {
                    currentRequestName = nameMatch.Groups[1].Value;
                    return;
                }

                // Regular comment - preserve the original text after the comment marker
                string commentText;
                if (trimmedLine[0] == '#')
                {
                    commentText = trimmedLine.Length > 1 ? trimmedLine[1..].TrimStart().ToString() : string.Empty;
                }
                else
                {
                    // "//" comment
                    commentText = trimmedLine.Length > 2 ? trimmedLine[2..].TrimStart().ToString() : string.Empty;
                }
                currentComments.Add(commentText);
                return;
            }

            // Try to parse as request line: METHOD URL [HTTP/VERSION]
            var trimmedString = trimmedLine.ToString();
            var requestMatch = RequestLineRegex().Match(trimmedString);
            if (requestMatch.Success)
            {
                var method = requestMatch.Groups[1].Value.ToUpperInvariant();

                if (!ValidHttpMethods.Contains(method))
                {
                    AddDiagnostic(context, UnknownMethodWarningDescriptor, method);
                }

                currentRequest = new DotHttpRequest
                {
                    Method = method,
                    Url = requestMatch.Groups[2].Value,
                    HttpVersion = requestMatch.Groups[3].Success ? requestMatch.Groups[3].Value : null,
                    Name = currentRequestName,
                    SeparatorTitle = currentSeparatorTitle,
                    LineNumber = context.LineNumber,
                    Comments = [.. currentComments]
                };

                // Copy request-level variables
                foreach (var kvp in currentRequestVariables)
                {
                    currentRequest.Variables[kvp.Key] = kvp.Value;
                }

                // Check for response references in URL
                CheckForResponseReferences(currentRequest, currentRequest.Url.AsSpan());

                currentComments.Clear();
                currentRequestName = null;
                currentSeparatorTitle = null;
                state = ParserState.InHeaders;
                return;
            }

            // Unknown line - could be a malformed request or other content
            // Only report as error if it looks like it might be a request
            if (char.IsLetter(trimmedLine[0]))
            {
                var firstWord = GetFirstWord(trimmedLine);
                if (ValidHttpMethods.Contains(firstWord.ToString()))
                {
                    AddDiagnostic(context, RequestLineErrorDescriptor, trimmedString);
                }
            }
        }

        /// <summary>
        /// Splits text into lines at CRLF, CR, or LF line endings.
        /// </summary>
        /// <param name="content">The text to split.</param>
        /// <returns>
        /// An array that contains the lines, or an empty array when <paramref name="content"/> is <see langword="null"/> or empty.
        /// </returns>
        internal static string[] SplitLines(string content)
        {
            if (string.IsNullOrEmpty(content))
            {
                return Array.Empty<string>();
            }

            return content.Split(LineSeparators, StringSplitOptions.None);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Gets the characters before the first space.
        /// </summary>
        /// <param name="span">The text to read.</param>
        /// <returns>
        /// The first word, or all of <paramref name="span"/> when it has no space after the first character.
        /// </returns>
        private static ReadOnlySpan<char> GetFirstWord(ReadOnlySpan<char> span)
        {
            var spaceIndex = span.IndexOf(' ');
            return spaceIndex > 0 ? span[..spaceIndex] : span;
        }

        #endregion

        #region Regex Patterns

        private static readonly string[] LineSeparators = ["\r\n", "\r", "\n"];

        // Pattern constants - single source of truth for both GeneratedRegex and compiled Regex
        private const string RequestLinePattern = @"^([A-Z]+)\s+(\S+)(?:\s+(HTTP/[\d.]+))?$";
        private const string RequestNamePattern = @"^(?:#|//)\s*@name\s+([\w-]+)";
        private const string ResponseReferencePattern = @"\{\{(\w+)\.(response|request)\.(body|headers)\.([^}]+)\}\}";

#if NET10_0_OR_GREATER
        /// <summary>
        /// Gets the regular expression that matches a request line, <c>METHOD URL [HTTP/VERSION]</c>.
        /// </summary>
        /// <returns>
        /// The source-generated regular expression.
        /// </returns>
        [GeneratedRegex(RequestLinePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        internal static partial Regex RequestLineRegex();

        /// <summary>
        /// Gets the regular expression that matches a request name directive, <c># @name RequestName</c> or <c>// @name RequestName</c>.
        /// </summary>
        /// <returns>
        /// The source-generated regular expression.
        /// </returns>
        [GeneratedRegex(RequestNamePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        internal static partial Regex RequestNameRegex();

        /// <summary>
        /// Gets the regular expression that matches a response reference, such as <c>{{name.response.body.$.path}}</c>.
        /// </summary>
        /// <returns>
        /// The source-generated regular expression.
        /// </returns>
        [GeneratedRegex(ResponseReferencePattern, RegexOptions.CultureInvariant)]
        internal static partial Regex ResponseReferenceRegex();
#else
        private static readonly Regex _requestLineRegex = new(RequestLinePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex _requestNameRegex = new(RequestNamePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex _responseReferenceRegex = new(ResponseReferencePattern, RegexOptions.CultureInvariant | RegexOptions.Compiled);

        internal static Regex RequestLineRegex() => _requestLineRegex;
        internal static Regex RequestNameRegex() => _requestNameRegex;
        internal static Regex ResponseReferenceRegex() => _responseReferenceRegex;
#endif

        #endregion

    }

}

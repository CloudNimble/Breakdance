using CloudNimble.EasyAF.Core;
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace Microsoft.VisualStudio.TestTools.UnitTesting
{

    /// <summary>
    /// Provides methods that extend <see cref="TestContext"/>. This class cannot be inherited.
    /// </summary>
    public static class Breakdance_MsTest2_TestContextExtensions
    {

        /// <summary>
        /// Asynchronously reads the <see cref="HttpResponseMessage.Content"/> of a response, when there is any, and writes it to
        /// the test context.
        /// </summary>
        /// <param name="testContext">The context of the current test, which receives the content.</param>
        /// <param name="message">The response whose content is logged.</param>
        /// <param name="nullIsExpected"><see langword="true"/> if the <see cref="HttpResponseMessage.Content"/> of <paramref name="message"/> is expected to be <see langword="null"/>; otherwise, <see langword="false"/>. The default is <see langword="false"/>.</param>
        /// <returns>
        /// A task object that, when awaited, produces the response content, or an empty string when the content is
        /// <see langword="null"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="testContext"/> or <paramref name="message"/> is <see langword="null"/>.</exception>
        /// <remarks>
        /// <para>
        /// This API is obsolete. Breakdance generates this method, with the same signature, in every test project. Remove the
        /// Breakdance.Extensions.MSTest2 package with <c>dotnet breakdance upgrade</c>; calls compile unchanged once it is gone.
        /// </para>
        /// <para>
        /// The method lets a test continue when the content is missing, so the test can log the response content before it
        /// fails for an incorrect <see cref="HttpResponseMessage.StatusCode"/>.
        /// </para>
        /// </remarks>
        [Obsolete("Breakdance generates this method in every test project. Remove the Breakdance.Extensions.MSTest2 package with 'dotnet breakdance upgrade'.")]
        public static async Task<string> LogAndReturnMessageContentAsync(this TestContext testContext, HttpResponseMessage message, bool nullIsExpected = false)
        {
            Ensure.ArgumentNotNull(testContext, nameof(testContext));
            Ensure.ArgumentNotNull(message, nameof(message));

            if (message.Content != null)
            {
#if NET10_0_OR_GREATER
                var content = await message.Content.ReadAsStringAsync(testContext.CancellationToken).ConfigureAwait(false);
#else
                var content = await message.Content.ReadAsStringAsync().ConfigureAwait(false);
#endif
                testContext.WriteLine(content);
                return content;
            }
            else
            {
                testContext.WriteLine($"HttpRequestMessage.Content was null. This {(nullIsExpected ? "is" : "is not")} expected.");
                return string.Empty;
            }
        }

    }

}
